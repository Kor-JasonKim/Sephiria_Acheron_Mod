using System.Linq;
using UnityEngine;

namespace SephiriaAcheronMod.Weapons
{
    public static class AcheronPrefab
    {
        private const string PrefabKey =
            "kor-jasonkim.acheron-weapon.main";

        private const string ElectricChargeStat =
            "KATANAELECTRICCHARGE";

        private static GameObject prefabHolder;
        private static GameObject isolatedPrefab;
        private static GameObject sourcePrefab;
        private static WeaponEntity acheronEntity;
        private static NewWeaponFireData finalAttackData;
        private const string FinalAttackFormula =
            "CHAOS_HIGHEST";

        public static void Initialize()
        {
            if (isolatedPrefab != null)
                return;

            Debug.Log("[AcheronMod] Preparing isolated prefab...");

            var acheron = WeaponDatabase.FindWeaponById(
                WeaponRegistry.AcheronId
            );

            if (acheron == null || acheron.mainWeaponPrefab == null)
            {
                Debug.LogError(
                    "[AcheronMod] Acheron prefab not found."
                );
                return;
            }

            // Keep the template inactive in the scene.
            prefabHolder = new GameObject("AcheronMod_PrefabHolder");
            prefabHolder.SetActive(false);

            Object.DontDestroyOnLoad(prefabHolder);

            var clone = Object.Instantiate(
                acheron.mainWeaponPrefab,
                prefabHolder.transform,
                false
            );

            clone.name = "Weapon_Katana_Acheron";
            clone.SetActive(true);

            var katana = clone.GetComponent<WeaponSimple_Katana>();

            if (katana == null)
            {
                Debug.LogError(
                    "[AcheronMod] Katana component not found."
                );

                Object.Destroy(prefabHolder);
                prefabHolder = null;
                return;
            }

            // Remove Issen's unique stat from the cloned prefab.
            int removed = RemoveElectricCharge(katana);

            if (removed == 0)
            {
                Debug.LogWarning(
                    "[AcheronMod] No ElectricCharge stat found."
                );

                Object.Destroy(prefabHolder);
                prefabHolder = null;
                return;
            }

            // Register the clone with a unique network asset ID.
            if (!HorayModAPI.RegisterNetworkPrefab(clone, PrefabKey))
            {
                Debug.LogError(
                    "[AcheronMod] Network prefab registration failed."
                );

                Object.Destroy(prefabHolder);
                prefabHolder = null;
                return;
            }

            // Replace Acheron's prefab only after registration succeeds.
            acheronEntity = acheron;
            sourcePrefab = acheron.mainWeaponPrefab;
            isolatedPrefab = clone;

            acheron.mainWeaponPrefab = isolatedPrefab;
            ConfigureFinalAttack(katana);

            Debug.Log(
                $"[AcheronMod] Removed ElectricCharge stats: {removed}"
            );

            Debug.Log(
                "[AcheronMod] Isolated prefab registered successfully."
            );

            Debug.Log(
                $"[AcheronMod] New prefab: {isolatedPrefab.name}"
            );
        }

        private static int RemoveElectricCharge(
            WeaponSimple_Katana katana)
        {
            int removed = 0;

            foreach (var addon in katana.addons)
            {
                if (!(addon is WeaponAddonCommon_StatusUnsafe statusAddon))
                    continue;

                if (statusAddon.status == null)
                    continue;

                var original = statusAddon.status;

                var filtered = original
                    .Where(stat =>
                        stat == null ||
                        stat.statId != ElectricChargeStat)
                    .ToArray();

                if (original.Length == filtered.Length)
                    continue;

                removed += original.Length - filtered.Length;

                statusAddon.status = filtered;
            }

            return removed;
        }

        public static void Cleanup()
        {
            if (acheronEntity != null &&
                acheronEntity.mainWeaponPrefab == isolatedPrefab)
            {
                acheronEntity.mainWeaponPrefab = sourcePrefab;
            }

            if (isolatedPrefab != null)
            {
                HorayModAPI.UnregisterNetworkPrefab(isolatedPrefab);
            }

            if (prefabHolder != null)
            {
                Object.Destroy(prefabHolder);
            }

            if (finalAttackData != null)
            {
                Object.Destroy(finalAttackData);
                finalAttackData = null;
            }

            prefabHolder = null;
            isolatedPrefab = null;
            sourcePrefab = null;
            acheronEntity = null;

            Debug.Log("[AcheronMod] Prefab resources cleaned up.");
        }

        private static void ConfigureFinalAttack(WeaponSimple_Katana katana)
        {
            var attacks = katana.basicComboAttacks;
            int index = katana.finalComboIdx;

            if (attacks == null ||
                index < 0 ||
                index >= attacks.Length ||
                attacks[index] == null)
            {
                Debug.LogError(
                    "[AcheronMod] Invalid final attack data."
                );
                return;
            }

            var original = attacks[index];

            // Clone the attack array and its final attack data.
            var clonedAttacks =
                (NewWeaponFireData[])attacks.Clone();

            finalAttackData = Object.Instantiate(original);

            finalAttackData.name =
                "Weapon_Katana_Acheron_FinalAttack";

            finalAttackData.damageElementalType =
                EDamageElementalType.Chaos;

            finalAttackData.relatedStatFormula =
                FinalAttackFormula;

            finalAttackData.useElementalTypeFromRelatedStatFormula =
                true;

            finalAttackData.chaosDamageColor =
                new Color(0.85f, 0.12f, 0.25f, 1f);

            clonedAttacks[index] = finalAttackData;
            katana.basicComboAttacks = clonedAttacks;

            Debug.Log(
                $"[AcheronMod][FinalAttack] Index: {index} | " +
                $"Element: {finalAttackData.damageElementalType} | " +
                $"Formula: {finalAttackData.relatedStatFormula} | " +
                $"Multiplier: {finalAttackData.damageMultiplier}"
            );

            Debug.Log(
                $"[AcheronMod][FinalAttack] Shared data: " +
                $"{original == finalAttackData}"
            );
        }
    }
}