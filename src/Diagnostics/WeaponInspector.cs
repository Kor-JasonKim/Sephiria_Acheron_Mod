using UnityEngine;

namespace SephiriaAcheronMod.Diagnostics
{
    public static class WeaponInspector
    {
        public static void DumpAllWeapons()
        {
            var weapons = WeaponDatabase.GetAll();

            Debug.Log("[AcheronMod] ===== Weapon Database =====");
            Debug.Log($"[AcheronMod] Total weapons: {weapons.Count}");

            foreach (var weapon in weapons)
            {
                if (weapon == null)
                    continue;

                Debug.Log(
                    $"[AcheronMod][Weapon] " +
                    $"ID: {weapon.id} | " +
                    $"Name: {weapon.name} | " +
                    $"Parent ID: {weapon.enhanceFromId}"
                );

                if (weapon.standardEnhancements == null)
                    continue;

                foreach (var enhancement in weapon.standardEnhancements)
                {
                    if (!enhancement.enabled ||
                        enhancement.enhanced == null)
                        continue;

                    Debug.Log(
                        $"[AcheronMod][Upgrade] " +
                        $"{weapon.id} -> " +
                        $"{enhancement.enhanced.id} | " +
                        $"{enhancement.enhanced.name}"
                    );
                }
            }

            Debug.Log("[AcheronMod] ===== Dump Complete =====");
        }

        public static void InspectKatanaWeapons()
        {
            int[] weaponIds =
            {
        400,      // Basic Katana
        404,      // Bronte
        405,      // Issen
        425,      // Arges
        984040    // Acheron
    };

            Debug.Log("[AcheronMod] ===== Katana Prefab Inspection =====");

            foreach (int id in weaponIds)
            {
                var weapon = WeaponDatabase.FindWeaponById(id);

                if (weapon == null)
                    continue;

                Debug.Log(
                    $"[AcheronMod][Inspect] ID: {weapon.id} | " +
                    $"Name: {weapon.Name} | " +
                    $"Internal: {weapon.name}"
                );

                InspectPrefab("Main", weapon.mainWeaponPrefab);
                InspectPrefab("Sub", weapon.subWeaponPrefab);
            }

            var original = WeaponDatabase.FindWeaponById(405);
            var acheron = WeaponDatabase.FindWeaponById(984040);

            if (original != null && acheron != null)
            {
                Debug.Log(
                    $"[AcheronMod] Shared main prefab: " +
                    $"{original.mainWeaponPrefab == acheron.mainWeaponPrefab}"
                );

                Debug.Log(
                    $"[AcheronMod] Shared sub prefab: " +
                    $"{original.subWeaponPrefab == acheron.subWeaponPrefab}"
                );
            }

            Debug.Log("[AcheronMod] ===== Inspection Complete =====");
        }

        private static void InspectPrefab(string label, GameObject prefab)
        {
            if (prefab == null)
            {
                Debug.Log($"[AcheronMod][Prefab] {label}: None");
                return;
            }

            Debug.Log(
                $"[AcheronMod][Prefab] {label}: {prefab.name}"
            );

            var components = prefab.GetComponentsInChildren<Component>(true);

            foreach (var component in components)
            {
                if (component == null)
                    continue;

                Debug.Log(
                    $"[AcheronMod][Component] " +
                    $"{component.gameObject.name} | " +
                    $"{component.GetType().FullName}"
                );
            }
        }

        public static void InspectWeaponSettings()
        {
            int[] weaponIds = { 400, 404, 405, 425, 984040 };

            Debug.Log("[AcheronMod] ===== Weapon Settings =====");

            foreach (int id in weaponIds)
            {
                var weapon = WeaponDatabase.FindWeaponById(id);

                if (weapon == null || weapon.mainWeaponPrefab == null)
                    continue;

                var katana = weapon.mainWeaponPrefab
                    .GetComponent<WeaponSimple_Katana>();

                if (katana == null)
                    continue;

                Debug.Log(
                    $"[AcheronMod][Settings] ID: {id} | " +
                    $"Name: {weapon.name}"
                );

                Debug.Log(
                    $"[AcheronMod][Katana] " +
                    $"SheathAction: {katana.sheathActionType} | " +
                    $"FinalComboIdx: {katana.finalComboIdx}"
                );

                foreach (var addon in katana.addons)
                {
                    if (addon == null)
                        continue;

                    Debug.Log(
                        $"[AcheronMod][Addon] " +
                        $"{addon.GetType().Name}"
                    );

                    if (addon is WeaponAddonCommon_StatusUnsafe statusAddon)
                    {
                        foreach (var stat in statusAddon.status)
                        {
                            Debug.Log(
                                $"[AcheronMod][Stat] " +
                                $"{stat.statId} = {stat.value}"
                            );
                        }
                    }
                }

                InspectFireData("Basic", katana.basicComboAttacks);
                InspectFireData("Dash", katana.dashAttacks);
                InspectFireData("Special", katana.specialAttacks);
            }

            Debug.Log("[AcheronMod] ===== Settings Complete =====");
        }

        private static void InspectFireData(
            string label, NewWeaponFireData[] attacks)
        {
            if (attacks == null)
                return;

            for (int i = 0; i < attacks.Length; i++)
            {
                var attack = attacks[i];

                if (attack == null)
                    continue;

                Debug.Log(
                    $"[AcheronMod][FireData] {label}[{i}] | " +
                    $"Name: {attack.name} | " +
                    $"Type: {attack.GetType().Name} | " +
                    $"Element: {attack.damageElementalType} | " +
                    $"Formula: {attack.relatedStatFormula} | " +
                    $"UseFormulaElement: " +
                    $"{attack.useElementalTypeFromRelatedStatFormula} | " +
                    $"Multiplier: {attack.damageMultiplier}"
                );
            }
        }

        private static PlayerAvatar damageProbePlayer;

        public static void AttachDamageProbe(PlayerAvatar player)
        {
            DetachDamageProbe();

            if (player == null)
                return;

            damageProbePlayer = player;
            damageProbePlayer.OnAttackUnit += InspectDamage;

            Debug.Log("[AcheronMod] Damage probe attached.");
        }

        public static void DetachDamageProbe()
        {
            if (damageProbePlayer != null)
            {
                damageProbePlayer.OnAttackUnit -= InspectDamage;
            }

            damageProbePlayer = null;
        }

        private static void InspectDamage(
            UnitAvatar target, DamageInstance damage)
        {
            if (target == null || damage == null)
                return;

            Debug.Log(
                $"[AcheronMod][Hit] " +
                $"ID: {damage.id} | " +
                $"Element: {damage.elementalType} | " +
                $"Type: {damage.damageType} | " +
                $"From: {damage.fromType} | " +
                $"Damage: {damage.damage} | " +
                $"Result: {damage.damageResult} | " +
                $"CustomColor: {damage.useCustomColor} | " +
                $"Color: {damage.color}"
            );
        }
    }
}

