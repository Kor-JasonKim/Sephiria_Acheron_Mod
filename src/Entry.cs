using UnityEngine;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Diagnostics;

namespace SephiriaAcheronMod
{
    public class Entry : WorkshopModBase
    {
        protected override void OnModLoaded()
        {
            Debug.Log("[AcheronMod] Mod loaded.");

            HorayModAPI.OnLocalizationReady
                += WeaponRegistry.RegisterLocalization;

            HorayModAPI.OnLoadWeaponDatabase
                += WeaponRegistry.RegisterWeapon;

            HorayModAPI.OnAllDatabasesReady
                += WeaponRegistry.VerifyRegistration;

            HorayModAPI.OnAllDatabasesReady
                += WeaponInspector.InspectKatanaWeapons;
        }

        protected override void OnModUnloaded()
        {
            HorayModAPI.OnLocalizationReady
                -= WeaponRegistry.RegisterLocalization;

            HorayModAPI.OnLoadWeaponDatabase
                -= WeaponRegistry.RegisterWeapon;

            HorayModAPI.OnAllDatabasesReady
                -= WeaponRegistry.VerifyRegistration;

            HorayModAPI.OnAllDatabasesReady
                -= WeaponInspector.InspectKatanaWeapons;

            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}