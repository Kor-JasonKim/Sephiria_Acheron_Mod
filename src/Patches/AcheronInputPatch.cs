using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Mirror;
using SephiriaAcheronMod.Combat;
using SephiriaAcheronMod.Weapons;

namespace SephiriaAcheronMod.Patches
{
    public static class AcheronInputPatch
    {
        private const string HarmonyId =
            "kor-jasonkim.acheron-weapon";

        private static Harmony harmony;
        private static MethodInfo originalMethod;

        public static void Install()
        {
            if (harmony != null)
                return;

            var original = AccessTools.Method(
                typeof(WeaponSimple_Katana),
                nameof(WeaponSimple_Katana.SubAttackButtonDown),
                Type.EmptyTypes
            );

            var prefix = AccessTools.Method(
                typeof(AcheronInputPatch),
                nameof(Prefix)
            );

            if (original == null || prefix == null)
            {
                Debug.LogError(
                    "[AcheronMod][Input] " +
                    "Patch target not found."
                );

                return;
            }

            var instance = new Harmony(HarmonyId);

            instance.Patch(
                original,
                prefix: new HarmonyMethod(prefix)
            );

            harmony = instance;
            originalMethod = original;

            Debug.Log(
                "[AcheronMod][Input] " +
                "Katana input patch installed."
            );
        }

        public static void Cleanup()
        {
            if (harmony == null)
                return;

            if (originalMethod != null)
            {
                harmony.Unpatch(
                    originalMethod,
                    HarmonyPatchType.Prefix,
                    HarmonyId
                );
            }

            harmony = null;
            originalMethod = null;

            Debug.Log(
                "[AcheronMod][Input] " +
                "Katana input patch removed."
            );
        }

        public static bool Prefix(
            WeaponSimple_Katana __instance,
            bool ___isAttackInputLocked)
        {
            // Preserve the original behavior of other weapons.
            if (__instance == null ||
                __instance.entityId != WeaponRegistry.AcheronId)
                return true;

            // Acheron does not use the original sheath action.
            if (!NetworkServer.active || !__instance.isServer)
                return false;

            var controller = __instance.Networkowner;

            if (controller == null ||
                controller.currentWeapon != __instance)
                return false;

            if (!(controller.unitAvatar is PlayerAvatar player) ||
                player == null ||
                player.IsDead)
                return false;

            // Preserve basic restrictions on attack input.
            if (___isAttackInputLocked ||
                __instance.attackMoveSet == 1 ||
                controller.IsCastAnimationRunning ||
                controller.currentWeaponSwing != -1 ||
                !player.CanMove ||
                player.blockMoveByInput > 0)
            {
                Debug.Log(
                    "[AcheronMod][Input] " +
                    "Ultimate input blocked by combat state."
                );

                return false;
            }

            Debug.Log(
                "[AcheronMod][Input] Ultimate requested."
            );

            DreamFragmentSystem.TryActivateUltimate(player);

            // Skip the original katana sub-attack.
            return false;
        }
    }
}