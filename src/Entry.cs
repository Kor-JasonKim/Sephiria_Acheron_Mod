using UnityEngine;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Diagnostics;
using SephiriaAcheronMod.Combat;
using SephiriaAcheronMod.Combat.Debuffs;
using SephiriaAcheronMod.Patches;
using SephiriaAcheronMod.Visuals;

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

            AcheronSpriteSystem.Configure(Context.PackageRoot);

            HorayModAPI.OnAllDatabasesReady +=
                AcheronSpriteSystem.Initialize;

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

            HorayModAPI.OnAllDatabasesReady +=
                SpriteInspector.InspectKatanaSprites;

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
                AcheronSpriteSystem.Initialize;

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

            AcheronSpriteSystem.Cleanup();

            AcheronInputPatch.Cleanup();

            DebuffSourcePatch.Cleanup();

            HorayModAPI.OnAllDatabasesReady -=
                SpriteInspector.InspectKatanaSprites;

            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}