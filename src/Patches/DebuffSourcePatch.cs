using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Mirror;

namespace SephiriaAcheronMod.Patches
{
    public static class DebuffSourcePatch
    {
        private const string HarmonyId =
            "kor-jasonkim.acheron-weapon.debuff-source";

        private static Harmony harmony;

        private static MethodInfo originalMethod;

        [ThreadStatic]
        private static ApplyContext currentContext;

        public sealed class ApplyContext
        {
            public UnitAvatar Caster;

            public string OriginalId;

            public bool PlasmaConversion;

            public ApplyContext Previous;
        }

        public static void Install()
        {
            if (harmony != null)
                return;

            var original = AccessTools.Method(
                typeof(UnitAvatar),
                nameof(UnitAvatar.ApplyDebuff),
                new Type[]
                {
                    typeof(CharacterDebuff),
                    typeof(UnitAvatar)
                }
            );

            var prefix = AccessTools.Method(
                typeof(DebuffSourcePatch),
                nameof(Prefix)
            );

            var finalizer = AccessTools.Method(
                typeof(DebuffSourcePatch),
                nameof(Finalizer)
            );

            if (original == null ||
                prefix == null ||
                finalizer == null)
            {
                Debug.LogError(
                    "[AcheronMod][DebuffSource] " +
                    "Patch target not found."
                );

                return;
            }

            var instance = new Harmony(HarmonyId);

            try
            {
                instance.Patch(
                    original,
                    prefix: new HarmonyMethod(prefix),
                    finalizer: new HarmonyMethod(finalizer)
                );

                harmony = instance;

                originalMethod = original;

                Debug.Log(
                    "[AcheronMod][DebuffSource] " +
                    "Debuff source patch installed."
                );
            }
            catch (Exception exception)
            {
                instance.Unpatch(
                    original,
                    HarmonyPatchType.All,
                    HarmonyId
                );

                Debug.LogError(
                    $"[AcheronMod][DebuffSource] " +
                    $"Patch installation failed: {exception}"
                );
            }
        }

        public static void Cleanup()
        {
            if (harmony != null && originalMethod != null)
            {
                harmony.Unpatch(
                    originalMethod,
                    HarmonyPatchType.All,
                    HarmonyId
                );
            }

            harmony = null;

            originalMethod = null;

            currentContext = null;
        }

        public static void Prefix(
            CharacterDebuff debuffPrefab,
            UnitAvatar caster,
            out ApplyContext __state)
        {
            __state = null;

            if (!NetworkServer.active)
                return;

            string originalId =
                debuffPrefab != null
                ? debuffPrefab.ID
                : null;

            bool plasmaConversion =
                caster != null &&
                (originalId == "BURN" ||
                 originalId == "ELECTRIC") &&
                caster.GetCustomStatUnsafe("PLASMAACTIVE") > 0;

            __state = new ApplyContext
            {
                Caster = caster,

                OriginalId = originalId,

                PlasmaConversion = plasmaConversion,

                Previous = currentContext
            };

            currentContext = __state;
        }

        public static Exception Finalizer(
            ApplyContext __state,
            Exception __exception)
        {
            if (__state != null &&
                ReferenceEquals(currentContext, __state))
            {
                currentContext = __state.Previous;
            }

            // Preserve original exception behavior.
            return __exception;
        }

        public static string GetRewardSourceId(
            UnitAvatar caster,
            string convertedId)
        {
            if (convertedId != "PLASMA")
                return convertedId;

            var context = currentContext;

            if (context == null ||
                context.Caster != caster ||
                !context.PlasmaConversion)
                return convertedId;

            if (context.OriginalId != "BURN" &&
                context.OriginalId != "ELECTRIC")
                return convertedId;

            Debug.Log(
                $"[AcheronMod][DebuffSource] " +
                $"Original: {context.OriginalId} | " +
                $"Converted: {convertedId}"
            );

            return context.OriginalId;
        }
    }
}