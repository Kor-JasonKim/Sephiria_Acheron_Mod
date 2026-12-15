using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using SephiriaAcheronMod.Weapons;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Combat
{
    public static class AcheronFinalComboRangeSystem
    {
        private const string HarmonyId = "kor-jasonkim.acheron-weapon.final-combo-range";
        private const string PrefabKey = "kor-jasonkim.acheron-weapon.final-combo-rectangle";
        private const string PrefabName = "Acheron_FinalCombo_Rectangle";
        private const string LogPrefix = "[AcheronMod][FinalComboRange]";
        internal const float CenterDistance = 2f;
        internal const float Length = 2.8f;
        internal const float Width = 2.8f;

        internal readonly struct Geometry
        {
            internal readonly Vector3 Origin;
            internal readonly Vector2 Forward;
            internal readonly float Scale;
            internal Geometry(Vector3 origin, Vector2 forward, float scale)
            { Origin = origin; Forward = forward; Scale = scale; }
            internal Vector3 Center => Origin + (Vector3)(Forward * (CenterDistance * Scale));
        }

        private static readonly Dictionary<UnitAvatar, Geometry> snapshots =
            new Dictionary<UnitAvatar, Geometry>();
        private static Harmony harmony;
        private static GameObject holder;
        private static GameObject prefab;
        private static NewWeaponFireData_MeleeAttack finalData;
        private static GameObject originalProjectile;
        private static GameObject originalSwingFx;
        private static bool originalShowSwing;
        private static float originalDashSpeed;
        private static bool assigned;
        private static bool registered;

        public static void Initialize()
        {
            if (assigned) return;
            try
            {
                var entity = WeaponDatabase.FindWeaponById(WeaponRegistry.AcheronId);
                var template = WeaponDatabase.FindWeaponById(405);
                if (entity == null || template == null || !entity.mainWeaponPrefab ||
                    !template.mainWeaponPrefab || entity.mainWeaponPrefab == template.mainWeaponPrefab)
                    throw new InvalidOperationException("Independent Acheron prefab missing.");
                var weapon = entity.mainWeaponPrefab.GetComponent<WeaponSimple>();
                var originalWeapon = template.mainWeaponPrefab.GetComponent<WeaponSimple>();
                if (!weapon || !originalWeapon || weapon.finalComboIdx != 2 ||
                    weapon.basicComboAttacks == null || weapon.basicComboAttacks.Length <= 2 ||
                    originalWeapon.basicComboAttacks == null || originalWeapon.basicComboAttacks.Length <= 2 ||
                    weapon.dashAttacks == null || weapon.dashAttacks.Length == 0)
                    throw new InvalidOperationException("Expected katana attack layout missing.");
                finalData = weapon.basicComboAttacks[2] as NewWeaponFireData_MeleeAttack;
                var dashData = weapon.dashAttacks[0] as NewWeaponFireData_MeleeAttack;
                if (!finalData || finalData == originalWeapon.basicComboAttacks[2] || !dashData ||
                    !finalData.projectilePrefab || !dashData.projectilePrefab)
                    throw new InvalidOperationException("Independent final FireData or dash prefab missing.");
                var source = finalData.projectilePrefab.GetComponent<MeleeCollision>();
                if (!source || !dashData.projectilePrefab.GetComponent<MeleeCollision_Rectangle>())
                    throw new InvalidOperationException("Expected melee collision components missing.");

                originalProjectile = finalData.projectilePrefab;
                originalSwingFx = finalData.swingFxPrefab;
                originalShowSwing = finalData.showSwingFxOnMeleeCollision;
                originalDashSpeed = finalData.attackDashSpeed;
                holder = new GameObject("Acheron_FinalComboCollisionPrefabs");
                holder.SetActive(false);
                Object.DontDestroyOnLoad(holder);
                prefab = Object.Instantiate(dashData.projectilePrefab, holder.transform);
                prefab.name = PrefabName;
                prefab.SetActive(true);
                var rect = prefab.GetComponent<MeleeCollision_Rectangle>();
                rect.size = new Vector2(Length, Width);
                rect.offset = new Vector2(CenterDistance, 0f);
                rect.baseAngle = 0f;
                rect.scaleOffsetPivot = true;
                rect.attachOwnerPosition = false;
                rect.setParentToOwner = false;
                rect.swingFxPrefab = null;
                rect.showSwingFx = false;
                // Retain original final hit behaviour, not the dash's configuration.
                rect.fireShape = source.fireShape;
                rect.additionalDamage = source.additionalDamage;
                rect.attackSucceededFxPrefab = source.attackSucceededFxPrefab;
                rect.attackSucceededFxAngleOffset = source.attackSucceededFxAngleOffset;
                rect.attackSucceededFxAngleError = source.attackSucceededFxAngleError;
                rect.isIgnoreOwnerDirection = source.isIgnoreOwnerDirection;
                rect.multiHit = 1;
                rect.durationTimer = new Timer(source.durationTimer.time,
                    source.durationTimer.resetOnTime, source.durationTimer.activeOnce);
                // Avoid a compile-time dependency on FMODUnity's EventReference.
                var hitSound = AccessTools.Field(typeof(MeleeCollision), "attackSucceededSoundEvent");
                if (hitSound != null) hitSound.SetValue(rect, hitSound.GetValue(source));

                harmony = new Harmony(HarmonyId);
                Patch(typeof(WeaponControllerSimple), "BeginAttackAnimation", new[] { typeof(int) }, null, nameof(AfterBegin));
                Patch(typeof(WeaponControllerSimple), "EndAttckAnimation", Type.EmptyTypes, nameof(ClearAttack));
                Patch(typeof(WeaponControllerSimple), "CancelAction", Type.EmptyTypes, nameof(ClearAttack));
                Patch(typeof(WeaponControllerSimple), "SetWeaponAnimationLayer", new[] { typeof(int) }, nameof(ClearAttack));
                Patch(typeof(WeaponControllerSimple), "UserCode_RpcEndAttackAnimation", Type.EmptyTypes, nameof(ClearAttack));
                Patch(typeof(NewWeaponFireData_MeleeAttack), "InstantiateProjectile", null, nameof(BeforeInstantiate));
                Patch(typeof(MeleeCollision), "Initialize", null, null, nameof(AfterCollisionInitialize));

                if (!HorayModAPI.RegisterNetworkPrefab(prefab, PrefabKey))
                    throw new InvalidOperationException("Rectangle network prefab registration failed.");
                registered = true;
                finalData.projectilePrefab = prefab;
                finalData.swingFxPrefab = null;
                finalData.showSwingFxOnMeleeCollision = false;
                finalData.attackDashSpeed = 0f;
                assigned = true;
                Debug.Log($"{LogPrefix} Initialized | Size: {Length:F2} x {Width:F2} | Offset: {CenterDistance:F2} | Original swing FX disabled | Duration: {rect.durationTimer.time:F3}");
            }
            catch (Exception ex)
            {
                Cleanup();
                Debug.LogWarning($"{LogPrefix} Initialize failed: {ex}");
            }
        }

        private static void Patch(Type target, string methodName, Type[] args, string prefix, string postfix = null)
        {
            var method = AccessTools.Method(target, methodName, args);
            if (method == null) throw new MissingMethodException(target.Name, methodName);
            var type = typeof(AcheronFinalComboRangeSystem);
            harmony.Patch(method,
                prefix: prefix == null ? null : new HarmonyMethod(type, prefix),
                postfix: postfix == null ? null : new HarmonyMethod(type, postfix));
        }

        private static Geometry Capture(WeaponControllerSimple controller)
        {
            var owner = controller.unitAvatar;
            Vector2 forward = controller.attackDirection;
            if (forward.sqrMagnitude < 0.0001f)
                forward = (Vector2)(controller.aimedPositionClientside - owner.transform.position);
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector2.right * (owner.transform.localScale.x < 0f ? -1f : 1f);
            float scale = Mathf.Max(0.01f, 1f + owner.GetCustomStat(ECustomStat.WeaponRange) / 100f);
            return new Geometry(owner.transform.position, forward.normalized, scale);
        }

        internal static Geometry GetGeometry(WeaponControllerSimple controller)
        {
            if (controller && controller.unitAvatar && snapshots.TryGetValue(controller.unitAvatar, out var value))
                return value;
            return Capture(controller);
        }

        private static void AfterBegin(WeaponControllerSimple __instance, int fireId)
        {
            try
            {
                if (!__instance || !__instance.unitAvatar) return;
                ClearAttack(__instance);
                // Prune destroyed avatars from prior sessions.
                foreach (var key in new List<UnitAvatar>(snapshots.Keys))
                    if (!key) snapshots.Remove(key);
                var weapon = __instance.currentWeapon;
                if (!assigned || !weapon || weapon.entityId != WeaponRegistry.AcheronId || fireId != weapon.finalComboIdx) return;
                var geometry = Capture(__instance);
                snapshots[__instance.unitAvatar] = geometry;
                if (__instance.isServer)
                    Debug.Log($"{LogPrefix} Begin | Scale: {geometry.Scale:F2} | Origin: {geometry.Origin} | Direction: {geometry.Forward} | Center: {geometry.Center}");
            }
            catch (Exception ex) { Debug.LogWarning($"{LogPrefix} Capture failed: {ex}"); }
        }

        private static void ClearAttack(WeaponControllerSimple __instance)
        {
            if (__instance && __instance.unitAvatar) snapshots.Remove(__instance.unitAvatar);
        }

        private static void BeforeInstantiate(NewWeaponFireData_MeleeAttack __instance,
            UnitAvatar owner, ref Vector2 motionFrom, ref Vector2 motionTo, ref float rangeBonus)
        {
            if (!assigned || __instance != finalData || !owner) return;
            // The original FireData still calculates damage and invokes its usual callbacks.
            // Replace only geometry, using the same snapshot as the clone visuals.
            if (!snapshots.TryGetValue(owner, out var g))
            {
                Vector2 dir = motionTo - motionFrom;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right * (owner.transform.localScale.x < 0f ? -1f : 1f);
                g = new Geometry(owner.transform.position, dir.normalized, Mathf.Max(0.01f, 1f + rangeBonus));
            }
            motionFrom = g.Origin;
            motionTo = motionFrom + g.Forward;
            rangeBonus = g.Scale - 1f;
        }

        private static void AfterCollisionInitialize(MeleeCollision __instance)
        {
            // Called before NetworkServer.Spawn. Explicit rotation avoids relying on
            // the game's angle convention; local +X is the forward axis of our box.
            if (!assigned || !(__instance is MeleeCollision_Rectangle rect) ||
                rect.gameObject.name != PrefabName + "(Clone)") return;
            Vector2 forward = rect.motionDataEnd - rect.motionDataBegin;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector2.right;
            forward.Normalize();
            rect.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg);
            float scale = 1f + rect.rangeBonus;
            Vector3 center = rect.transform.position + (Vector3)(forward * (CenterDistance * scale));
            Debug.Log($"{LogPrefix} Spawn | Type: {rect.GetType().Name} | Scale: {scale:F2} | Size: {Length * scale:F2} x {Width * scale:F2} | Center: {center} | Direction: {forward}");
        }

        public static void Cleanup()
        {
            if (assigned && finalData)
            {
                if (finalData.projectilePrefab == prefab) finalData.projectilePrefab = originalProjectile;
                if (!finalData.swingFxPrefab) finalData.swingFxPrefab = originalSwingFx;
                finalData.showSwingFxOnMeleeCollision = originalShowSwing;
                finalData.attackDashSpeed = originalDashSpeed;
            }
            assigned = false;
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
            snapshots.Clear();
            if (registered && prefab) HorayModAPI.UnregisterNetworkPrefab(prefab);
            registered = false;
            if (holder) Object.Destroy(holder);
            holder = null; prefab = null; finalData = null;
            originalProjectile = null; originalSwingFx = null;
        }
    }
}
