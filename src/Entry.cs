using UnityEngine;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Diagnostics;
using SephiriaAcheronMod.Combat;
using SephiriaAcheronMod.Combat.Debuffs;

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
                AzusakaSystem.Initialize;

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

            HorayModAPI.OnGetDebuff +=
                AzusakaSystem.ConvertDebuff;

            HorayModAPI.OnUnitSpawnedServerside +=
                DebugTrainingTools.OnUnitSpawned;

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
                AzusakaSystem.Initialize;

            HorayModAPI.OnAllDatabasesReady -=
                WeaponRegistry.VerifyRegistration;

            HorayModAPI.OnAllDatabasesReady -=
                WeaponInspector.InspectKatanaWeapons;

            HorayModAPI.OnAllDatabasesReady -=
                WeaponInspector.InspectWeaponSettings;

            HorayModAPI.OnPlayerAvatarSpawnedServerside -=
                WeaponInspector.AttachDamageProbe;

            HorayModAPI.OnPlayerAvatarSpawnedServerside -=
                DreamFragmentSystem.Attach;

            HorayModAPI.OnUnitDespawnedServerside -=
                DreamFragmentSystem.Detach;

            HorayModAPI.OnStartSessionServerside -=
                DreamFragmentSystem.ResetSession;

            HorayModAPI.OnGetDebuff -=
                AzusakaSystem.ConvertDebuff;

            HorayModAPI.OnUnitSpawnedServerside -=
                DebugTrainingTools.OnUnitSpawned;

            DebugTrainingTools.Cleanup();

            WeaponInspector.DetachDamageProbe();

            DreamFragmentSystem.Cleanup();

            AzusakaSystem.Cleanup();

            AcheronPrefab.Cleanup();

            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}