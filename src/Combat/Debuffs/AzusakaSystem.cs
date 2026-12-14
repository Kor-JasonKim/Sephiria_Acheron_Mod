using UnityEngine;
using Mirror;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Combat;
using SephiriaAcheronMod.Patches;
using SephiriaAcheronMod.Visuals;

namespace SephiriaAcheronMod.Combat.Debuffs
{
    public static class AzusakaSystem
    {
        private const string PrefabKey =
            "kor-jasonkim.acheron-weapon.azusaka";

        private static GameObject azusakaPrefab;
        private static AzusakaDebuff azusakaDebuff;

        public static void Initialize()
        {
            if (azusakaPrefab != null)
                return;

            Debug.Log(
                "[AcheronMod][Azusaka] Preparing debuff prefab..."
            );

            var prefab = HorayModAPI.CreateNetworkPrefab(
                "Debuff_Acheron_Azusaka"
            );

            if (prefab == null)
            {
                Debug.LogError(
                    "[AcheronMod][Azusaka] Prefab creation failed."
                );
                return;
            }

            var debuff = prefab.AddComponent<AzusakaDebuff>();

            debuff.defaultDuration =
                AzusakaDebuff.InternalDuration;

            debuff.renewDurationOnStacked = false;

            // Assign custom Azusaka stack UI.
            AzusakaVisualSystem.AssignTo(debuff);

            if (!HorayModAPI.RegisterNetworkPrefab(
                prefab, PrefabKey))
            {
                Debug.LogError(
                    "[AcheronMod][Azusaka] Registration failed."
                );

                Object.Destroy(prefab);
                return;
            }

            azusakaPrefab = prefab;
            azusakaDebuff = debuff;

            Debug.Log(
                "[AcheronMod][Azusaka] Debuff prefab registered."
            );
        }

        public static CharacterDebuff ConvertDebuff(
            CharacterDebuff original, UnitAvatar caster)
        {
            if (!NetworkServer.active)
                return original;

            // Clear any previous conversion information.
            DreamFragmentSystem.RecordDebuffConversion(
                caster, null
            );

            if (original == null ||
                caster == null ||
                azusakaDebuff == null)
                return original;

            if (!IsAcheronEquipped(caster))
                return original;

            if (original.ID == AzusakaDebuff.DebuffId)
                return original;

            switch (original.ID)
            {
                case "BURN":
                case "ELECTRIC":
                case "FROSTBITE":
                case "PLASMA":
                    break;

                default:
                    return original;
            }

            string rewardSourceId =
                DebuffSourcePatch.GetRewardSourceId(
                    caster, original.ID
                );

            DreamFragmentSystem.RecordDebuffConversion(
                caster, rewardSourceId
            );

            Debug.Log(
                $"[AcheronMod][Azusaka] " +
                $"Converted: {original.ID} -> AZUSAKA"
            );

            return azusakaDebuff;
        }

        private static bool IsAcheronEquipped(UnitAvatar caster)
        {
            if (!(caster is PlayerAvatar player))
                return false;

            var controller =
                player.GetComponent<WeaponControllerSimple>();

            if (controller == null ||
                controller.currentWeapon == null)
                return false;

            return controller.currentWeapon.entityId ==
                WeaponRegistry.AcheronId;
        }

        public static void Cleanup()
        {
            AzusakaDebuff.RemoveAll();

            if (azusakaPrefab != null)
            {
                HorayModAPI.UnregisterNetworkPrefab(
                    azusakaPrefab
                );

                Object.Destroy(azusakaPrefab);
            }

            azusakaPrefab = null;
            azusakaDebuff = null;

            Debug.Log(
                "[AcheronMod][Azusaka] Resources cleaned up."
            );
        }
    }
}