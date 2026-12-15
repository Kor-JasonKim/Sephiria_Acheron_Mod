using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using SephiriaAcheronMod.Weapons;

namespace SephiriaAcheronMod.Patches
{
    public static class AcheronFinalComboTimingPatch
    {
        private const string HarmonyId =
            "kor-jasonkim.acheron-weapon.final-combo-timing";

        private const string LogPrefix =
            "[AcheronMod][FinalComboTiming]";

        private const float SpeedMultiplier = 0.5f;

        private const int KatanaLayer = 6;
        private const int FinalComboStateHash = 709296163;

        private static Harmony harmony;

        private sealed class TimingState
        {
            public WeaponSimple Weapon;
            public Animator Animator;
            public int ParameterHash;
            public float OriginalSpeed;
            public float AppliedSpeed;
            public float StartTime;
        }

        private static readonly Dictionary
            <WeaponControllerSimple, TimingState> activeStates =
                new Dictionary
                    <WeaponControllerSimple, TimingState>();

        public static void Install()
        {
            if (harmony != null)
                return;

            harmony = new Harmony(HarmonyId);

            Patch(
                "BeginAttackAnimation",
                new[] { typeof(int) },
                nameof(BeforeBegin),
                nameof(AfterBegin));

            Patch(
                "EndAttckAnimation",
                Type.EmptyTypes,
                nameof(BeforeEnd));

            Patch(
                "CancelAction",
                Type.EmptyTypes,
                nameof(BeforeCancel));

            Patch(
                "SetWeaponAnimationLayer",
                new[] { typeof(int) },
                nameof(BeforeLayerChange));

            Patch(
                "Update",
                Type.EmptyTypes,
                null,
                nameof(AfterUpdate));

            Debug.Log(
                $"{LogPrefix} Installed | " +
                $"Speed multiplier: {SpeedMultiplier:F2}");
        }

        private static void Patch(
            string methodName,
            Type[] parameters,
            string prefixName = null,
            string postfixName = null)
        {
            var original = AccessTools.Method(
                typeof(WeaponControllerSimple),
                methodName,
                parameters);

            if (original == null)
            {
                Debug.LogWarning(
                    $"{LogPrefix} Method not found: {methodName}");
                return;
            }

            HarmonyMethod prefix = prefixName == null
                ? null
                : new HarmonyMethod(
                    typeof(AcheronFinalComboTimingPatch),
                    prefixName);

            HarmonyMethod postfix = postfixName == null
                ? null
                : new HarmonyMethod(
                    typeof(AcheronFinalComboTimingPatch),
                    postfixName);

            harmony.Patch(
                original,
                prefix: prefix,
                postfix: postfix);
        }

        private static bool IsAcheron(
            WeaponControllerSimple controller)
        {
            return controller != null
                && controller.currentWeapon != null
                && controller.currentWeapon.entityId
                    == WeaponRegistry.AcheronId;
        }

        private static bool IsFinalComboState(
            Animator animator)
        {
            if (animator == null
                || !animator.enabled
                || animator.layerCount <= KatanaLayer)
            {
                return false;
            }

            var state =
                animator.GetCurrentAnimatorStateInfo(KatanaLayer);

            if (state.fullPathHash == FinalComboStateHash)
                return true;

            if (animator.IsInTransition(KatanaLayer))
            {
                var next =
                    animator.GetNextAnimatorStateInfo(KatanaLayer);

                return next.fullPathHash == FinalComboStateHash;
            }

            return false;
        }

        private static void BeforeBegin(
            WeaponControllerSimple __instance)
        {
            Restore(__instance, "Next attack");
        }

        private static void AfterBegin(
            WeaponControllerSimple __instance,
            int fireId)
        {
            if (!IsAcheron(__instance)
                || !__instance.isClient)
            {
                return;
            }

            WeaponSimple weapon = __instance.currentWeapon;

            if (fireId != weapon.finalComboIdx)
                return;

            Animator animator = __instance.animator;

            if (!IsFinalComboState(animator))
                return;

            try
            {
                int hash =
                    AnimHashContainer.Instance.AttachSpeedHash;

                float originalSpeed = animator.GetFloat(hash);

                if (originalSpeed <= 0f
                    || float.IsNaN(originalSpeed)
                    || float.IsInfinity(originalSpeed))
                {
                    return;
                }

                float appliedSpeed =
                    originalSpeed * SpeedMultiplier;

                var timing = new TimingState
                {
                    Weapon = weapon,
                    Animator = animator,
                    ParameterHash = hash,
                    OriginalSpeed = originalSpeed,
                    AppliedSpeed = appliedSpeed,
                    StartTime = Time.time
                };

                activeStates[__instance] = timing;

                __instance.SetAnimationFloat(
                    hash,
                    appliedSpeed);

                Debug.Log(
                    $"{LogPrefix} Begin | " +
                    $"Original: {originalSpeed:F3} | " +
                    $"Applied: {appliedSpeed:F3} | " +
                    $"Time: {Time.time:F3}");
            }
            catch (Exception ex)
            {
                Restore(__instance, "Exception");

                Debug.LogWarning(
                    $"{LogPrefix} Begin failed: {ex}");
            }
        }

        private static void BeforeEnd(
            WeaponControllerSimple __instance)
        {
            Restore(__instance, "Attack ended");
        }

        private static void BeforeCancel(
            WeaponControllerSimple __instance)
        {
            Restore(__instance, "Attack cancelled");
        }

        private static void BeforeLayerChange(
            WeaponControllerSimple __instance)
        {
            Restore(__instance, "Animation layer changed");
        }

        private static void AfterUpdate(
            WeaponControllerSimple __instance)
        {
            if (!activeStates.TryGetValue(
                __instance,
                out var timing))
            {
                return;
            }

            try
            {
                if (!IsAcheron(__instance)
                    || __instance.currentWeapon != timing.Weapon)
                {
                    Restore(__instance, "Weapon changed");
                    return;
                }

                if (__instance.unitAvatar == null
                    || __instance.unitAvatar.IsDead)
                {
                    Restore(__instance, "Owner unavailable");
                    return;
                }

                if (!IsFinalComboState(timing.Animator))
                {
                    Restore(__instance, "State exited");
                }
            }
            catch (Exception ex)
            {
                Restore(__instance, "Update exception");

                Debug.LogWarning(
                    $"{LogPrefix} Update failed: {ex}");
            }
        }

        private static void Restore(
            WeaponControllerSimple controller,
            string reason)
        {
            if (!activeStates.TryGetValue(
                controller,
                out var timing))
            {
                return;
            }

            activeStates.Remove(controller);

            try
            {
                bool restored = false;

                if (timing.Animator != null)
                {
                    float currentSpeed =
                        timing.Animator.GetFloat(
                            timing.ParameterHash);

                    // 다른 시스템이 이미 변경한 값은 덮어쓰지 않음.
                    if (Mathf.Approximately(
                        currentSpeed,
                        timing.AppliedSpeed))
                    {
                        timing.Animator.SetFloat(
                            timing.ParameterHash,
                            timing.OriginalSpeed);

                        restored = true;
                    }
                }

                Debug.Log(
                    $"{LogPrefix} End | " +
                    $"Reason: {reason} | " +
                    $"Restored: {restored} | " +
                    $"Elapsed: " +
                    $"{Time.time - timing.StartTime:F3}s");
            }
            catch (Exception ex)
            {
                Debug.LogWarning(
                    $"{LogPrefix} Restore failed: {ex}");
            }
        }

        public static void Cleanup()
        {
            var controllers =
                new List<WeaponControllerSimple>(
                    activeStates.Keys);

            foreach (var controller in controllers)
            {
                Restore(controller, "Mod cleanup");
            }

            activeStates.Clear();

            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
        }
    }
}