using UnityEngine;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Diagnostics;

namespace SephiriaAcheronMod
{
    public class Entry : WorkshopModBase
    {
        protected override void OnModLoaded()
        {
            HorayModAPI.OnLocalizationReady +=
                WeaponRegistry.RegisterLocalization;

            HorayModAPI.OnLoadWeaponDatabase +=
                WeaponRegistry.RegisterWeapon;

            HorayModAPI.OnAllDatabasesReady +=
                AcheronPrefab.Initialize;

            HorayModAPI.OnAllDatabasesReady +=
                WeaponRegistry.VerifyRegistration;

            HorayModAPI.OnAllDatabasesReady +=
                WeaponInspector.InspectKatanaWeapons;

            HorayModAPI.OnAllDatabasesReady +=
                WeaponInspector.InspectWeaponSettings;

            HorayModAPI.OnPlayerAvatarSpawnedServerside +=
                WeaponInspector.AttachDamageProbe;

            Debug.Log("[AcheronMod] Mod loaded.");
        }

        protected override void OnModUnloaded()
        {
            HorayModAPI.OnLocalizationReady -=
                WeaponRegistry.RegisterLocalization;

            HorayModAPI.OnLoadWeaponDatabase -=
                WeaponRegistry.RegisterWeapon;

            HorayModAPI.OnAllDatabasesReady -=
                AcheronPrefab.Initialize;

            HorayModAPI.OnAllDatabasesReady -=
                WeaponRegistry.VerifyRegistration;

            HorayModAPI.OnAllDatabasesReady -=
                WeaponInspector.InspectKatanaWeapons;

            HorayModAPI.OnAllDatabasesReady -=
                WeaponInspector.InspectWeaponSettings;

            HorayModAPI.OnPlayerAvatarSpawnedServerside -=
                WeaponInspector.AttachDamageProbe;

            WeaponInspector.DetachDamageProbe();

            AcheronPrefab.Cleanup();

            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}