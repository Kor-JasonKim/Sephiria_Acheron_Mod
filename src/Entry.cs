using UnityEngine;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Diagnostics;
using SephiriaAcheronMod.Combat;
using SephiriaAcheronMod.Combat.Debuffs;
using SephiriaAcheronMod.Patches;

namespace SephiriaAcheronMod
{
    public class Entry : WorkshopModBase
    {
        protected override void OnModLoaded()
        {
            AcheronInputPatch.Install();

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

            HorayModAPI.OnUnitSpawnedServerside +=
                DebugTrainingTools.OnUnitSpawned;

            HorayModAPI.OnUnitDespawnedServerside +=
                DreamFragmentSystem.Detach;

            HorayModAPI.OnStartSessionServerside +=
                DreamFragmentSystem.ResetSession;

            HorayModAPI.OnGetDebuff +=
                AzusakaSystem.ConvertDebuff;

            AcheronInputPatch.Install();

            DebuffSourcePatch.Install();

            Debug.Log("[AcheronMod] Mod loaded.");
        }

        protected override void OnModUnloaded()
        {
            AcheronInputPatch.Cleanup();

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

            HorayModAPI.OnUnitSpawnedServerside -=
                DebugTrainingTools.OnUnitSpawned;

            HorayModAPI.OnUnitDespawnedServerside -=
                DreamFragmentSystem.Detach;

            HorayModAPI.OnStartSessionServerside -=
                DreamFragmentSystem.ResetSession;

            HorayModAPI.OnGetDebuff -=
                AzusakaSystem.ConvertDebuff;

            WeaponInspector.DetachDamageProbe();

            DreamFragmentSystem.Cleanup();

            AzusakaSystem.Cleanup();

            DebugTrainingTools.Cleanup();

            AcheronPrefab.Cleanup();

            AcheronInputPatch.Cleanup();

            DebuffSourcePatch.Cleanup();

            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}