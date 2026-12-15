using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using SephiriaAcheronMod.Weapons;

namespace SephiriaAcheronMod.Diagnostics
{
    public static class FinalComboInspector
    {
        private const string HarmonyId =
            "kor-jasonkim.acheron-weapon.final-combo-inspector";

        private const string LogPrefix =
            "[AcheronMod][FinalCombo]";

        private static Harmony harmony;

        private static readonly HashSet<int> inspectedClips =
            new HashSet<int>();

        public static void Install()
        {
            if (harmony != null)
                return;

            harmony = new Harmony(HarmonyId);

            Patch(
                "BeginAttackAnimation",
                new[] { typeof(int) },
                nameof(BeforeBegin));

            Patch(
                "CreateBasicAttackSwing",
                new[] { typeof(int) },
                nameof(BeforeSwing));

            Patch(
                "EndAttckAnimation",
                Type.EmptyTypes,
                nameof(BeforeEnd));

            Debug.Log($"{LogPrefix} Inspector installed.");
        }

        private static void Patch(
            string methodName,
            Type[] parameters,
            string prefixName)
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

            harmony.Patch(
                original,
                prefix: new HarmonyMethod(
                    typeof(FinalComboInspector),
                    prefixName));
        }

        private static bool IsAcheron(
            WeaponControllerSimple controller)
        {
            return controller != null
                && controller.isClient
                && controller.currentWeapon != null
                && controller.currentWeapon.entityId
                    == WeaponRegistry.AcheronId;
        }

        private static void BeforeBegin(
            WeaponControllerSimple __instance,
            int fireId)
        {
            if (!IsAcheron(__instance))
                return;

            try
            {
                Debug.Log(
                    $"{LogPrefix} Begin | " +
                    $"FireId: {fireId} | " +
                    $"FinalComboIdx: " +
                    $"{__instance.currentWeapon.finalComboIdx} | " +
                    $"Time: {Time.time:F3}");

                InspectAnimator(__instance);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{LogPrefix} {ex}");
            }
        }

        private static void BeforeSwing(
            WeaponControllerSimple __instance,
            int idx)
        {
            if (!IsAcheron(__instance))
                return;

            try
            {
                Debug.Log(
                    $"{LogPrefix} Swing | " +
                    $"Index: {idx} | " +
                    $"Time: {Time.time:F3}");

                InspectAnimator(__instance);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{LogPrefix} {ex}");
            }
        }

        private static void BeforeEnd(
            WeaponControllerSimple __instance)
        {
            if (!IsAcheron(__instance))
                return;

            Debug.Log(
                $"{LogPrefix} End | Time: {Time.time:F3}");
        }

        private static void InspectAnimator(
            WeaponControllerSimple controller)
        {
            Animator animator = controller.animator;

            if (animator == null)
                return;

            Debug.Log(
                $"{LogPrefix} Animator | " +
                $"Name: {animator.name} | " +
                $"Layers: {animator.layerCount} | " +
                $"Speed: {animator.speed:F3}");

            for (int layer = 0;
                layer < animator.layerCount;
                layer++)
            {
                var state =
                    animator.GetCurrentAnimatorStateInfo(layer);

                Debug.Log(
                    $"{LogPrefix} State | " +
                    $"Layer: {layer} | " +
                    $"Name: {animator.GetLayerName(layer)} | " +
                    $"Hash: {state.fullPathHash} | " +
                    $"NormalizedTime: {state.normalizedTime:F3} | " +
                    $"Length: {state.length:F3} | " +
                    $"Speed: {state.speed:F3} | " +
                    $"Multiplier: {state.speedMultiplier:F3}");

                InspectClips(
                    animator.GetCurrentAnimatorClipInfo(layer),
                    layer,
                    "Current");

                if (animator.IsInTransition(layer))
                {
                    InspectClips(
                        animator.GetNextAnimatorClipInfo(layer),
                        layer,
                        "Next");
                }
            }
        }

        private static void InspectClips(
            AnimatorClipInfo[] clips,
            int layer,
            string playback)
        {
            foreach (var info in clips)
            {
                AnimationClip clip = info.clip;

                if (clip == null)
                    continue;

                Debug.Log(
                    $"{LogPrefix} Clip | " +
                    $"Layer: {layer} | " +
                    $"Playback: {playback} | " +
                    $"Name: {clip.name} | " +
                    $"Length: {clip.length:F3} | " +
                    $"FPS: {clip.frameRate:F1} | " +
                    $"Weight: {info.weight:F3}");

                // 동일 클립의 이벤트 목록은 한 번만 기록.
                if (!inspectedClips.Add(clip.GetInstanceID()))
                    continue;

                foreach (AnimationEvent ev in clip.events)
                {
                    Debug.Log(
                        $"{LogPrefix} ClipEvent | " +
                        $"Clip: {clip.name} | " +
                        $"Time: {ev.time:F3} | " +
                        $"Function: {ev.functionName} | " +
                        $"Int: {ev.intParameter} | " +
                        $"Float: {ev.floatParameter:F3} | " +
                        $"String: {ev.stringParameter}");
                }
            }
        }

        public static void Cleanup()
        {
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
            inspectedClips.Clear();
        }
    }
}