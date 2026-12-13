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
    }
}