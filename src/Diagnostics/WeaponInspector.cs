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
    }
}

