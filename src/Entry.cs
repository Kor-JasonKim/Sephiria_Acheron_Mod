using UnityEngine;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Diagnostics;
using SephiriaAcheronMod.Combat;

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

            HorayModAPI.OnPlayerAvatarSpawnedServerside +=
                DreamFragmentSystem.Attach;

            HorayModAPI.OnUnitDespawnedServerside +=
                DreamFragmentSystem.Detach;

            HorayModAPI.OnStartSessionServerside +=
                DreamFragmentSystem.ResetSession;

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

            HorayModAPI.OnPlayerAvatarSpawnedServerside -=
                DreamFragmentSystem.Attach;

            HorayModAPI.OnUnitDespawnedServerside -=
                DreamFragmentSystem.Detach;

            HorayModAPI.OnStartSessionServerside -=
                DreamFragmentSystem.ResetSession;

            DreamFragmentSystem.Cleanup();

            AcheronPrefab.Cleanup();

            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}