using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Combat;

namespace SephiriaAcheronMod.Visuals
{
    public static class AcheronFinalComboVisualSystem
    {
        private const string HarmonyId =
            "kor-jasonkim.acheron-weapon.final-combo-visual";
        internal const string LogPrefix = "[AcheronMod][FinalComboVisual]";
        internal const int KatanaLayer = 6;
        internal const int FinalStateHash = 709296163;
        internal const float HideAt = 0.15f;
        internal const float HitAt = 0.5875f; // 0.235 / 0.400 clip seconds
        private static Harmony harmony;
        private static readonly HashSet<AcheronFinalComboVisualDriver> drivers =
            new HashSet<AcheronFinalComboVisualDriver>();

        public static void Install()
        {
            if (harmony != null) return;
            try
            {
                harmony = new Harmony(HarmonyId);
                Patch("BeginAttackAnimation", new[] { typeof(int) },
                    nameof(BeforeBegin), nameof(AfterBegin));
                Patch("CreateBasicAttackSwing", new[] { typeof(int) },
                    nameof(BeforeSwing));
                Patch("EndAttckAnimation", Type.EmptyTypes, nameof(BeforeEnd));
                Patch("CancelAction", Type.EmptyTypes, nameof(BeforeCancel));
                Patch("SetWeaponAnimationLayer", new[] { typeof(int) },
                    nameof(BeforeLayerChange));
                Patch("UserCode_RpcEndAttackAnimation", Type.EmptyTypes,
                    nameof(BeforeEnd));
                Debug.Log($"{LogPrefix} Installed | HideAt: {HideAt:F2}");
            }
            catch (Exception ex)
            {
                Cleanup();
                Debug.LogWarning($"{LogPrefix} Install failed: {ex}");
            }
        }

        private static void Patch(string name, Type[] args,
            string prefix, string postfix = null)
        {
            var method = AccessTools.Method(typeof(WeaponControllerSimple), name, args);
            if (method == null) throw new MissingMethodException(name);
            var type = typeof(AcheronFinalComboVisualSystem);
            harmony.Patch(method,
                prefix: prefix == null ? null : new HarmonyMethod(type, prefix),
                postfix: postfix == null ? null : new HarmonyMethod(type, postfix));
        }

        internal static bool TryGetProgress(Animator animator, out float progress)
        {
            progress = 0f;
            if (!animator || !animator.isActiveAndEnabled ||
                animator.layerCount <= KatanaLayer) return false;
            if (animator.IsInTransition(KatanaLayer))
            {
                var next = animator.GetNextAnimatorStateInfo(KatanaLayer);
                if (next.fullPathHash == FinalStateHash)
                {
                    progress = next.normalizedTime;
                    return true;
                }
                // Exiting the attack: do not keep the owner hidden.
                if (next.fullPathHash != 0) return false;
            }
            var current = animator.GetCurrentAnimatorStateInfo(KatanaLayer);
            if (current.fullPathHash != FinalStateHash) return false;
            progress = current.normalizedTime;
            return true;
        }

        private static void BeforeBegin(WeaponControllerSimple __instance)
            => Stop(__instance, "Next attack");

        private static void AfterBegin(WeaponControllerSimple __instance, int fireId)
        {
            try
            {
                if (!__instance || !__instance.isClient) return;
                var weapon = __instance.currentWeapon;
                if (!weapon || weapon.entityId != WeaponRegistry.AcheronId ||
                    fireId != weapon.finalComboIdx ||
                    !(__instance.unitAvatar is PlayerAvatar player) || player.IsDead ||
                    !TryGetProgress(__instance.animator, out _)) return;
                var driver = __instance.GetComponent<AcheronFinalComboVisualDriver>();
                if (!driver)
                    driver = __instance.gameObject.AddComponent<AcheronFinalComboVisualDriver>();
                drivers.Add(driver);
                driver.Begin(__instance, player, weapon);
            }
            catch (Exception ex)
            {
                Stop(__instance, "Begin exception");
                Debug.LogWarning($"{LogPrefix} Begin failed: {ex}");
            }
        }

        private static void BeforeSwing(WeaponControllerSimple __instance, int idx)
        {
            try
            {
                if (!__instance) return;
                var driver = __instance.GetComponent<AcheronFinalComboVisualDriver>();
                if (driver && driver.MatchesSwing(idx)) driver.OnHit();
            }
            catch (Exception ex)
            {
                Stop(__instance, "Hit exception");
                Debug.LogWarning($"{LogPrefix} Hit failed: {ex}");
            }
        }

        private static void BeforeEnd(WeaponControllerSimple __instance)
            => Stop(__instance, "Attack ended");
        private static void BeforeCancel(WeaponControllerSimple __instance)
            => Stop(__instance, "Attack cancelled");
        private static void BeforeLayerChange(WeaponControllerSimple __instance)
            => Stop(__instance, "Animation layer changed");

        private static void Stop(WeaponControllerSimple controller, string reason)
        {
            try
            {
                if (!controller) return;
                var driver = controller.GetComponent<AcheronFinalComboVisualDriver>();
                if (driver) driver.Stop(reason);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{LogPrefix} Stop failed: {ex}");
            }
        }

        internal static void Forget(AcheronFinalComboVisualDriver driver)
            => drivers.Remove(driver);

        public static void Cleanup()
        {
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
            foreach (var driver in new List<AcheronFinalComboVisualDriver>(drivers))
            {
                if (!driver) continue;
                driver.Stop("Mod cleanup");
                UnityEngine.Object.Destroy(driver);
            }
            drivers.Clear();
        }
    }

    // Local rendering only. No network objects, colliders or weapon transforms.
    public sealed class AcheronFinalComboVisualDriver : MonoBehaviour
    {
        private WeaponControllerSimple controller;
        private PlayerAvatar player;
        private WeaponSimple weapon;
        private Animator animator;
        private SpriteRenderer body;
        private int finalIndex;
        private bool active;
        private bool hidden;
        private float startedAt;
        private float hiddenAt;
        private float hiddenProgress;
        private AcheronAfterimageSystem.Snapshot afterimage;
        private AcheronFinalComboCloneSystem clones;
        private AcheronFinalComboNeutralPose pose;
        private bool hitTail;
        private readonly HashSet<SpriteRenderer> candidates = new HashSet<SpriteRenderer>();
        private readonly List<SpriteRenderer> changed = new List<SpriteRenderer>();

        internal void Begin(WeaponControllerSimple owner, PlayerAvatar avatar,
            WeaponSimple source)
        {
            Stop("Restart");
            if (!avatar.TopdownActor || !avatar.TopdownActor.bodyRenderer) return;
            controller = owner;
            player = avatar;
            weapon = source;
            animator = owner.animator;
            body = avatar.TopdownActor.bodyRenderer;
            finalIndex = source.finalComboIdx;
            startedAt = Time.time;
            active = true;
            foreach (var candidate in owner.GetComponents<AcheronFinalComboNeutralPose>())
            {
                if (!candidate || !candidate.Matches(source)) continue;
                if (candidate.BeginHold()) pose = candidate;
                break;
            }
            Debug.Log($"{AcheronFinalComboVisualSystem.LogPrefix} Begin | Time: {startedAt:F3}");
        }

        internal bool MatchesSwing(int idx)
            => active && idx == finalIndex && controller && controller.currentWeapon == weapon;

        private void LateUpdate()
        {
            if (!active)
            {
                if (!hitTail) return;
                try
                {
                    if (!controller || !player || player.IsDead || !weapon ||
                        controller.currentWeapon != weapon || controller.animator != animator ||
                        !AcheronFinalComboVisualSystem.TryGetProgress(animator, out float tailProgress) ||
                        tailProgress >= 1f)
                    {
                        Stop("Attack tail ended");
                        return;
                    }
                    if (pose) pose.Refresh();
                    if (clones != null && !clones.UpdateAfterHit(tailProgress))
                        RemoveClones("Clone tail ended");
                }
                catch (Exception ex)
                {
                    Stop("Attack tail exception");
                    Debug.LogWarning($"[AcheronMod][FinalComboClones] Tail failed: {ex}");
                }
                return;
            }
            try
            {
                if (!controller || !player || player.IsDead || !weapon ||
                    controller.currentWeapon != weapon || controller.animator != animator ||
                    !player.TopdownActor || player.TopdownActor.bodyRenderer != body || !body)
                {
                    Stop("Owner or weapon changed");
                    return;
                }
                if (!AcheronFinalComboVisualSystem.TryGetProgress(animator, out float progress))
                {
                    Stop("State exited");
                    return;
                }
                // If the hit event was missed, never keep the actor hidden indefinitely.
                if (progress >= 1f)
                {
                    Stop("State completed");
                    return;
                }
                if (pose) pose.Refresh();
                if (!hidden && progress >= AcheronFinalComboVisualSystem.HideAt)
                    Hide(progress);
                if (hidden && afterimage != null)
                {
                    float fade = Mathf.InverseLerp(hiddenProgress,
                        AcheronFinalComboVisualSystem.HitAt, progress);
                    afterimage.SetOpacity(AcheronAfterimageSystem.InitialOpacity * (1f - fade));
                    if (clones != null)
                    {
                        try { clones.UpdateBeforeHit(afterimage, progress); }
                        catch (Exception ex)
                        {
                            RemoveClones("Spawn exception");
                            Debug.LogWarning($"[AcheronMod][FinalComboClones] Spawn failed: {ex}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Stop("Visual exception");
                Debug.LogWarning($"{AcheronFinalComboVisualSystem.LogPrefix} Update failed: {ex}");
            }
        }

        private void AddTree(Transform root)
        {
            if (!root) return;
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer) candidates.Add(renderer);
        }

        private void AddWeaponBody(NewWeaponBody source)
        {
            if (!source) return;
            if (source.weaponSpriteRenderer) candidates.Add(source.weaponSpriteRenderer);
            if (source.weaponStencilRenderer) candidates.Add(source.weaponStencilRenderer);
            if (source.bladeAddOnRenderer) candidates.Add(source.bladeAddOnRenderer);
        }

        private void Hide(float progress)
        {
            candidates.Clear();
            candidates.Add(body);
            AddTree(weapon.mainWeapon);
            AddTree(weapon.subWeapon);
            AddWeaponBody(weapon.mainWeaponBody);
            AddWeaponBody(weapon.subWeaponBody);
            if (pose) pose.AddCopies(candidates);

            // Capture BEFORE hiding the original renderers. Failure to create a
            // snapshot must not prevent the previously tested hide/restore path.
            hiddenProgress = progress;
            var mainStencil = weapon.mainWeaponBody ? weapon.mainWeaponBody.weaponStencilRenderer : null;
            var subStencil = weapon.subWeaponBody ? weapon.subWeaponBody.weaponStencilRenderer : null;
            afterimage = AcheronAfterimageSystem.Create(candidates, body,
                player.TopdownActor.bodyWrapper,
                pose ? pose.GetStencil(mainStencil) : mainStencil,
                pose ? pose.GetStencil(subStencil) : subStencil,
                player.transform.position);

            if (afterimage != null)
            {
                try
                {
                    clones = new AcheronFinalComboCloneSystem(
                        AcheronFinalComboRangeSystem.GetGeometry(controller));
                    clones.UpdateBeforeHit(afterimage, progress);
                }
                catch (Exception ex)
                {
                    RemoveClones("Setup failed");
                    Debug.LogWarning($"[AcheronMod][FinalComboClones] Setup failed: {ex}");
                }
            }

            foreach (var renderer in candidates)
            {
                if (!renderer || renderer.forceRenderingOff) continue;
                // Track before changing so partial failures can be rolled back.
                changed.Add(renderer);
                renderer.forceRenderingOff = true;
            }
            hidden = true;
            hiddenAt = Time.time;
            Debug.Log($"{AcheronFinalComboVisualSystem.LogPrefix} Hidden | " +
                $"Progress: {progress:F3} | Renderers: {changed.Count} | " +
                $"Elapsed: {hiddenAt - startedAt:F3}s");
        }

        internal void OnHit()
        {
            try
            {
                AcheronFinalComboFxSystem.PlayRupture(
                    AcheronFinalComboRangeSystem.GetGeometry(controller));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AcheronMod][FinalComboFx] Hit geometry failed: {ex}");
            }
            if (clones != null)
            {
                try
                {
                    // Catch up a spawn crossed between rendered frames.
                    clones.UpdateBeforeHit(afterimage, AcheronFinalComboVisualSystem.HitAt);
                    clones.OnHit();
                }
                catch (Exception ex)
                {
                    RemoveClones("Hit exception");
                    Debug.LogWarning($"[AcheronMod][FinalComboClones] Hit failed: {ex}");
                }
            }
            Stop("Hit event", true);
        }

        private void RemoveClones(string reason)
        {
            var current = clones;
            clones = null;
            if (current == null) return;
            try { current.Dispose(reason); }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AcheronMod][FinalComboClones] Cleanup failed: {ex}");
            }
        }

        internal void Stop(string reason, bool keepClones = false)
        {
            if (!active && !hitTail && !pose && changed.Count == 0 && afterimage == null && clones == null) return;
            bool hadVisual = active || changed.Count > 0 || afterimage != null;
            active = false;
            if (!keepClones) RemoveClones(reason);
            int restored = 0;
            foreach (var renderer in changed)
            {
                try
                {
                    if (!renderer) continue;
                    renderer.forceRenderingOff = false;
                    restored++;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"{AcheronFinalComboVisualSystem.LogPrefix} Restore failed: {ex}");
                }
            }
            changed.Clear();
            candidates.Clear();
            if (afterimage != null)
            {
                try
                {
                    int count = afterimage.Count;
                    afterimage.Dispose();
                    Debug.Log($"[AcheronMod][Afterimage] Removed | Reason: {reason} | Parts: {count} | " +
                        $"Lifetime: {Time.time - hiddenAt:F3}s");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[AcheronMod][Afterimage] Cleanup failed: {ex}");
                }
                finally { afterimage = null; }
            }
            if (hadVisual) Debug.Log($"{AcheronFinalComboVisualSystem.LogPrefix} Restored | " +
                $"Reason: {reason} | Renderers: {restored} | " +
                $"Elapsed: {Time.time - startedAt:F3}s | " +
                $"HiddenFor: {(hidden ? Time.time - hiddenAt : 0f):F3}s");
            hidden = false;
            if (keepClones)
            {
                hitTail = true;
                return;
            }
            hitTail = false;
            if (pose) pose.Release();
            pose = null;
            controller = null;
            player = null;
            weapon = null;
            animator = null;
            body = null;
        }

        private void OnDisable() => Stop("Driver disabled");
        private void OnDestroy()
        {
            Stop("Driver destroyed");
            AcheronFinalComboVisualSystem.Forget(this);
        }
    }
}
