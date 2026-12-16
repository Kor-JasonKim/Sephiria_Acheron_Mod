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
            // Harmony patches
            AcheronUltimateSequenceSystem.Install();
            AcheronInputPatch.Install();
            DebuffSourcePatch.Install();
            FinalComboInspector.Install();
            AcheronFinalComboTimingPatch.Install();
            AcheronFinalComboClipPatch.Install();
            AcheronFinalComboVisualSystem.Install();

            // Asset paths
            AcheronSpriteSystem.Configure(Context.PackageRoot);
            AcheronHUDSystem.Configure(Context.PackageRoot);
            AzusakaVisualSystem.Configure(Context.PackageRoot);
            AcheronAttackFxSystem.Configure(Context.PackageRoot);
            AcheronFinalComboFxSystem.Configure(Context.PackageRoot);
            AcheronUltimateColorSystem.Configure(Context.PackageRoot);
            AcheronUltimateDomainFx.Configure(Context.PackageRoot);
            AcheronUltimateSlashFx.Configure(Context.PackageRoot);
            AcheronUltimateFinalFx.Configure(Context.PackageRoot);

            // Localization
            HorayModAPI.OnLocalizationReady +=
                WeaponRegistry.RegisterLocalization;
            HorayModAPI.OnLocalizationReady +=
                AcheronHUDSystem.RegisterLocalization;

            // Weapon registration
            HorayModAPI.OnLoadWeaponDatabase +=
                WeaponRegistry.RegisterWeapon;

            // System initialization
            HorayModAPI.OnAllDatabasesReady +=
                AcheronPrefab.Initialize;
            HorayModAPI.OnAllDatabasesReady +=
                AcheronSpriteSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady +=
                AcheronAttackFxSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady +=
                AcheronFinalComboRangeSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady +=
                AcheronFinalComboFxSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady +=
                AcheronHUDSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady +=
                AzusakaVisualSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady +=
                AzusakaSystem.Initialize;

            // Diagnostics
            HorayModAPI.OnAllDatabasesReady +=
                WeaponRegistry.VerifyRegistration;
            HorayModAPI.OnAllDatabasesReady +=
                WeaponInspector.InspectKatanaWeapons;
            HorayModAPI.OnAllDatabasesReady +=
                WeaponInspector.InspectWeaponSettings;
            HorayModAPI.OnAllDatabasesReady +=
                SpriteInspector.InspectKatanaSprites;
            HorayModAPI.OnAllDatabasesReady +=
                BuffStackInspector.Inspect;
            HorayModAPI.OnAllDatabasesReady +=
                AttackFxInspector.Inspect;

            // Player events
            HorayModAPI.OnPlayerAvatarSpawnedServerside +=
                WeaponInspector.AttachDamageProbe;
            HorayModAPI.OnPlayerAvatarSpawnedServerside +=
                DreamFragmentSystem.Attach;

            // Unit events
            HorayModAPI.OnUnitSpawnedServerside +=
                DebugTrainingTools.OnUnitSpawned;
            HorayModAPI.OnUnitDespawnedServerside +=
                DreamFragmentSystem.Detach;

            // Session events
            HorayModAPI.OnStartSessionServerside +=
                DreamFragmentSystem.ResetSession;

            // Debuff conversion
            HorayModAPI.OnGetDebuff +=
                AzusakaSystem.ConvertDebuff;

            Debug.Log("[AcheronMod] Mod loaded.");
        }

        protected override void OnModUnloaded()
        {
            // Harmony patches
            AcheronUltimateSequenceSystem.Cleanup();
            AcheronFinalComboVisualSystem.Cleanup();
            AcheronFinalComboTimingPatch.Cleanup();
            AcheronFinalComboClipPatch.Cleanup();
            FinalComboInspector.Cleanup();
            AcheronInputPatch.Cleanup();
            DebuffSourcePatch.Cleanup();

            // Localization
            HorayModAPI.OnLocalizationReady -=
                WeaponRegistry.RegisterLocalization;
            HorayModAPI.OnLocalizationReady -=
                AcheronHUDSystem.RegisterLocalization;

            // Weapon registration
            HorayModAPI.OnLoadWeaponDatabase -=
                WeaponRegistry.RegisterWeapon;

            // System initialization
            HorayModAPI.OnAllDatabasesReady -=
                AcheronPrefab.Initialize;
            HorayModAPI.OnAllDatabasesReady -=
                AcheronSpriteSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady -=
                AcheronAttackFxSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady -=
                AcheronFinalComboRangeSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady -=
                AcheronFinalComboFxSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady -=
                AcheronHUDSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady -=
                AzusakaVisualSystem.Initialize;
            HorayModAPI.OnAllDatabasesReady -=
                AzusakaSystem.Initialize;

            // Diagnostics
            HorayModAPI.OnAllDatabasesReady -=
                WeaponRegistry.VerifyRegistration;
            HorayModAPI.OnAllDatabasesReady -=
                WeaponInspector.InspectKatanaWeapons;
            HorayModAPI.OnAllDatabasesReady -=
                WeaponInspector.InspectWeaponSettings;
            HorayModAPI.OnAllDatabasesReady -=
                SpriteInspector.InspectKatanaSprites;
            HorayModAPI.OnAllDatabasesReady -=
                BuffStackInspector.Inspect;
            HorayModAPI.OnAllDatabasesReady -=
                AttackFxInspector.Inspect;

            // Player events
            HorayModAPI.OnPlayerAvatarSpawnedServerside -=
                WeaponInspector.AttachDamageProbe;
            HorayModAPI.OnPlayerAvatarSpawnedServerside -=
                DreamFragmentSystem.Attach;

            // Unit events
            HorayModAPI.OnUnitSpawnedServerside -=
                DebugTrainingTools.OnUnitSpawned;
            HorayModAPI.OnUnitDespawnedServerside -=
                DreamFragmentSystem.Detach;

            // Session events
            HorayModAPI.OnStartSessionServerside -=
                DreamFragmentSystem.ResetSession;

            // Debuff conversion
            HorayModAPI.OnGetDebuff -=
                AzusakaSystem.ConvertDebuff;

            // Cleanup
            WeaponInspector.DetachDamageProbe();

            DreamFragmentSystem.Cleanup();
            AcheronHUDSystem.Cleanup();
            AzusakaSystem.Cleanup();
            AzusakaVisualSystem.Cleanup();
            DebugTrainingTools.Cleanup();
            AcheronFinalComboFxSystem.Cleanup();
            AcheronFinalComboRangeSystem.Cleanup();
            AcheronAttackFxSystem.Cleanup();
            AcheronSpriteSystem.Cleanup();
            AcheronPrefab.Cleanup();

            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}
