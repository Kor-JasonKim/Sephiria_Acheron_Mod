using UnityEngine;
using SephiriaAcheronMod.Weapons;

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
        }

        protected override void OnModUnloaded()
        {
            HorayModAPI.OnLocalizationReady
                -= WeaponRegistry.RegisterLocalization;

            HorayModAPI.OnLoadWeaponDatabase
                -= WeaponRegistry.RegisterWeapon;

            HorayModAPI.OnAllDatabasesReady
                -= WeaponRegistry.VerifyRegistration;

            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}