using System.Collections.Generic;
using UnityEngine;

namespace SephiriaAcheronMod.Weapons
{
    public static class WeaponRegistry
    {
        // Weapon IDs
        public const int AcheronId = 984040;
        public const int BronteId = 404;
        public const int TemplateId = 405;

        // Internal resource name
        public const string InternalName =
            "984040_Katana_Acheron";

        // Localization
        public const string NameKey =
            "AcheronMod_Weapon_Name";

        public const string KoreanName =
            "망각의 강-아케론";

        public const string EnglishName =
            "River of Oblivion-Acheron";


        // Register weapon localization
        public static void RegisterLocalization(
            HorayModLocalizationContext context)
        {
            context.AddText(
                "ko-KR",
                NameKey,
                KoreanName
            );

            context.AddText(
                "en-US",
                NameKey,
                EnglishName
            );
        }


        // Register custom weapon
        public static void RegisterWeapon()
        {
            // Check for duplicate ID
            if (WeaponDatabase.FindWeaponById(AcheronId) != null)
            {
                Debug.LogError(
                    $"[AcheronMod] Weapon ID conflict: {AcheronId}");
                return;
            }

            // Find parent weapon
            var parent = WeaponDatabase.FindWeaponById(BronteId);

            if (parent == null)
            {
                Debug.LogError(
                    "[AcheronMod] Bronte not found.");
                return;
            }

            // Find template weapon
            var template =
                WeaponDatabase.FindWeaponById(TemplateId);

            if (template == null)
            {
                Debug.LogError(
                    "[AcheronMod] Template weapon not found.");
                return;
            }

            // Clone template weapon
            var weapon = Object.Instantiate(template);

            // Configure weapon data
            weapon.id = AcheronId;
            weapon.name = InternalName;
            weapon.enabled = true;
            weapon.enhanceFromId = BronteId;
            weapon.isDefaultWeapon = false;

            // Set localized weapon name
            weapon.aName = new LocalizedString(NameKey);

            // Remove inherited enhancement paths
            weapon.standardEnhancements =
                new List<EnhancementMetadata>();

            // Register weapon
            WeaponDatabase.Register(weapon);

            Debug.Log(
                $"[AcheronMod] Registered weapon: " +
                $"{EnglishName} (ID: {weapon.id})");
        }


        // Verify weapon registration
        public static void VerifyRegistration()
        {
            var weapon =
                WeaponDatabase.FindWeaponById(AcheronId);

            if (weapon == null)
            {
                Debug.LogError(
                    "[AcheronMod] Registration verification failed.");
                return;
            }

            Debug.Log(
                $"[AcheronMod] Verified weapon ID: {weapon.id}");

            Debug.Log(
                $"[AcheronMod] Parent weapon ID: {weapon.enhanceFromId}");

            var enhancements =
                WeaponDatabase.GetWeaponEnhancements(BronteId);

            if (enhancements == null)
            {
                Debug.LogWarning(
                    "[AcheronMod] No available Bronte upgrades.");
                return;
            }

            bool found = false;

            foreach (var enhancement in enhancements)
            {
                Debug.Log(
                    $"[AcheronMod][Bronte Upgrade] " +
                    $"ID: {enhancement.enhanced.id} | " +
                    $"Name: {enhancement.enhanced.name}");

                if (enhancement.enhanced.id == AcheronId)
                {
                    found = true;
                }
            }

            if (found)
            {
                Debug.Log(
                    "[AcheronMod] Acheron upgrade verified successfully!");
            }
            else
            {
                Debug.LogWarning(
                    "[AcheronMod] Acheron is not in available upgrades.");
            }
        }
    }
}