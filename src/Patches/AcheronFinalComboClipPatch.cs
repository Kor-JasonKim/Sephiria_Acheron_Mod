using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Visuals;

namespace SephiriaAcheronMod.Patches
{
    // Changes only the equipped Acheron final-combo clip events.
    public static class AcheronFinalComboClipPatch
    {
        private const string HarmonyId = "kor-jasonkim.acheron-weapon.final-combo-clip";
        private const string LogPrefix = "[AcheronMod][FinalComboClip]";
        private const string SourceClipName = "Katana_Attack3";
        private const float HitTime = 0.235f;
        private static Harmony harmony;

        private sealed class ClipState
        {
            public Animator Animator;
            public RuntimeAnimatorController Original;
            public AnimatorOverrideController Override;
            public AnimationClip Clip;
            public AcheronFinalComboNeutralPose Pose;
        }

        private static readonly Dictionary<WeaponSimple, ClipState> states =
            new Dictionary<WeaponSimple, ClipState>();

        public static void Install()
        {
            if (harmony != null) return;
            var method = AccessTools.Method(typeof(WeaponSimple), "Initialize",
                new[] { typeof(WeaponControllerSimple), typeof(WeaponControllerSimple) });
            if (method == null)
            {
                Debug.LogWarning($"{LogPrefix} Initialize not found; original retained.");
                return;
            }
            try
            {
                harmony = new Harmony(HarmonyId);
                harmony.Patch(method,
                    prefix: new HarmonyMethod(typeof(AcheronFinalComboClipPatch), nameof(BeforeInitialize)),
                    postfix: new HarmonyMethod(typeof(AcheronFinalComboClipPatch), nameof(AfterInitialize)));
                Debug.Log($"{LogPrefix} Installed | HitTime: {HitTime:F3}");
            }
            catch (Exception ex)
            {
                harmony?.UnpatchAll(HarmonyId);
                harmony = null;
                Debug.LogWarning($"{LogPrefix} Install failed: {ex}");
            }
        }

        private static void BeforeInitialize(WeaponSimple __instance,
            WeaponControllerSimple __0, WeaponControllerSimple __1)
        {
            if (__1 == null || (__0 != null && __0 != __1))
                Restore(__instance);
        }

        private static void AfterInitialize(WeaponSimple __instance,
            WeaponControllerSimple __1)
        {
            if (!__instance || !__1 || __1.currentWeapon != __instance ||
                __instance.entityId != WeaponRegistry.AcheronId ||
                __instance.overrideAnimatorControllerType != 0 ||
                states.ContainsKey(__instance)) return;

            Animator animator = __1.animator;
            if (!animator || !animator.runtimeAnimatorController) return;
            var original = animator.runtimeAnimatorController;
            // Do not overwrite an existing override from another system/mod.
            if (original is AnimatorOverrideController)
            {
                Debug.LogWarning($"{LogPrefix} Existing override controller; original retained.");
                return;
            }

            AcheronFinalComboNeutralPose pose = null;
            AnimatorOverrideController replacement = null;
            AnimationClip clone = null;
            try
            {
                replacement = new AnimatorOverrideController(original);
                replacement.name = "Acheron_FinalCombo_Controller";
                var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(replacement.overridesCount);
                replacement.GetOverrides(overrides);
                int clipIndex = -1;
                for (int i = 0; i < overrides.Count; i++)
                {
                    if (!overrides[i].Key || overrides[i].Key.name != SourceClipName) continue;
                    if (clipIndex != -1) throw new InvalidOperationException("Ambiguous final combo clip.");
                    clipIndex = i;
                }
                if (clipIndex < 0) throw new InvalidOperationException("Final combo clip not found.");
                AnimationClip source = overrides[clipIndex].Key;
                if (HitTime <= 0f || HitTime >= source.length)
                    throw new InvalidOperationException("HitTime outside clip.");

                clone = UnityEngine.Object.Instantiate(source);
                clone.name = SourceClipName + "_Acheron";
                var keptEvents = new List<AnimationEvent>();
                int removed = 0;
                foreach (var ev in clone.events)
                {
                    if (ev.functionName == "CustomAnimationRequest" && ev.stringParameter == "Attack_Start")
                    {
                        removed++;
                        continue;
                    }
                    keptEvents.Add(ev);
                }
                AnimationEvent[] events = keptEvents.ToArray();
                int changed = 0;
                float oldTime = 0f;
                foreach (AnimationEvent ev in events)
                {
                    if (ev.functionName != "CreateBasicAttackProjectile" ||
                        ev.intParameter != __instance.finalComboIdx) continue;
                    oldTime = ev.time;
                    ev.time = HitTime;
                    changed++;
                }
                if (changed != 1) throw new InvalidOperationException($"Expected one projectile event; got {changed}.");
                // Stable ordering (no additional library dependencies).
                for (int i = 1; i < events.Length; i++)
                {
                    AnimationEvent item = events[i];
                    int j = i - 1;
                    while (j >= 0 && events[j].time > item.time)
                    {
                        events[j + 1] = events[j];
                        j--;
                    }
                    events[j + 1] = item;
                }
                clone.events = events;
                int verified = 0;
                foreach (AnimationEvent ev in clone.events)
                    if (ev.functionName == "CreateBasicAttackProjectile" && ev.intParameter == __instance.finalComboIdx && Mathf.Abs(ev.time - HitTime) < 0.001f)
                        verified++;
                if (verified != 1) throw new InvalidOperationException("Cloned event validation failed.");

                overrides[clipIndex] = new KeyValuePair<AnimationClip, AnimationClip>(source, clone);
                replacement.ApplyOverrides(overrides);
                animator.runtimeAnimatorController = replacement;
                // Capture an ordinary idle pose independently of the attack rig.
                if (__1.isClient && __1.unitAvatar is PlayerAvatar player)
                {
                    try
                    {
                        pose = __1.gameObject.AddComponent<AcheronFinalComboNeutralPose>();
                        pose.Bind(__1, player, __instance);
                    }
                    catch (Exception poseError)
                    {
                        if (pose) { pose.Release(); UnityEngine.Object.Destroy(pose); }
                        pose = null;
                        Debug.LogWarning($"{LogPrefix} Neutral pose setup failed; event timing retained: {poseError}");
                    }
                }
                states.Add(__instance, new ClipState
                {
                    Animator = animator, Original = original, Override = replacement, Clip = clone, Pose = pose
                });
                Debug.Log($"{LogPrefix} Applied | {source.name} -> {clone.name} | Hit: {oldTime:F3} -> {HitTime:F3} | Length: {clone.length:F3} | Attack_Start removed: {removed}");
            }
            catch (Exception ex)
            {
                if (pose) { pose.Release(); UnityEngine.Object.Destroy(pose); }
                if (animator && replacement && animator.runtimeAnimatorController == replacement)
                    animator.runtimeAnimatorController = original;
                if (replacement) UnityEngine.Object.Destroy(replacement);
                if (clone) UnityEngine.Object.Destroy(clone);
                Debug.LogWarning($"{LogPrefix} Apply failed; original retained: {ex}");
            }
        }

        private static void Restore(WeaponSimple weapon)
        {
            if (ReferenceEquals(weapon, null) || !states.TryGetValue(weapon, out var state)) return;
            try
            {
                if (state.Pose) { state.Pose.Release(); UnityEngine.Object.Destroy(state.Pose); }
                if (state.Animator && state.Animator.runtimeAnimatorController == state.Override)
                    state.Animator.runtimeAnimatorController = state.Original;
                states.Remove(weapon);
                if (state.Override) UnityEngine.Object.Destroy(state.Override);
                if (state.Clip) UnityEngine.Object.Destroy(state.Clip);
                Debug.Log($"{LogPrefix} Restored original controller.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{LogPrefix} Restore failed: {ex}");
            }
        }

        public static void Cleanup()
        {
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
            foreach (WeaponSimple weapon in new List<WeaponSimple>(states.Keys))
                Restore(weapon);
        }
    }
}
