using System.Collections.Generic;
using UnityEngine;
using Mirror;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Combat.Debuffs;

namespace SephiriaAcheronMod.Combat
{
    public static class DreamFragmentSystem
    {
        public const int MaxFragments = 9;

        public const float DebuffFragmentCooldown = 1f;

        private static readonly Dictionary<PlayerAvatar, PlayerState>
            states = new Dictionary<PlayerAvatar, PlayerState>();

        public static void Attach(PlayerAvatar player)
        {
            if (player == null || states.ContainsKey(player))
                return;

            var controller =
                player.GetComponent<WeaponControllerSimple>();

            if (controller == null)
            {
                Debug.LogWarning(
                    "[AcheronMod][Dream] " +
                    "Weapon controller not found."
                );

                return;
            }

            var state = new PlayerState(player, controller);

            states.Add(player, state);

            state.Attach();
        }

        public static void Detach(UnitAvatar unit)
        {
            if (!(unit is PlayerAvatar player))
                return;

            if (states.TryGetValue(player, out var state))
            {
                state.Detach();
                states.Remove(player);
            }
        }

        public static void ResetSession(bool isSavedSession)
        {
            foreach (var state in states.Values)
            {
                state.ResetFragments();
            }
        }

        public static void RecordDebuffConversion(
            UnitAvatar caster, string originalId)
        {
            if (!(caster is PlayerAvatar player) ||
                player == null)
                return;

            if (states.TryGetValue(player, out var state))
            {
                state.RecordDebuffConversion(originalId);
            }
        }

        public static bool TryActivateUltimate(
            PlayerAvatar player)
        {
            if (!NetworkServer.active || player == null)
                return false;

            if (!states.TryGetValue(player, out var state))
            {
                Debug.LogWarning(
                    "[AcheronMod][Ultimate] " +
                    "Player state not found."
                );

                return false;
            }

            return state.TryActivateUltimate();
        }

        public static bool IsUltimateActive(PlayerAvatar player)
        {
            return player != null &&
                states.TryGetValue(player, out var state) &&
                state.IsUltimateActive;
        }

        public static void Cleanup()
        {
            foreach (var state in states.Values)
            {
                state.Detach();
            }

            states.Clear();
        }

        private sealed class PlayerState
        {
            private const string HudEntityId =
                "ACHERON_DREAMFRAGMENT";

            private const string HudInstanceId =
                "AcheronDreamFragment";

            private readonly PlayerAvatar player;
            private readonly WeaponControllerSimple controller;

            private WeaponSimple_Katana equippedWeapon;

            private int fragments;
            private int generation;
            private bool active;
            private bool hudCreated;

            private float nextDebuffFragmentTime;

            private bool ultimateActive;

            private string pendingDebuffId;
            private int pendingDebuffFrame = -1;

            public bool IsUltimateActive =>
                ultimateActive ||
                AcheronUltimateSequenceSystem.IsActive(player);

            public PlayerState(
                PlayerAvatar player,
                WeaponControllerSimple controller)
            {
                this.player = player;
                this.controller = controller;
            }

            public void Attach()
            {
                active = true;

                controller.OnWeaponEquippeedServerside +=
                    OnWeaponEquipped;

                player.OnAddedDebuffOnTarget +=
                    OnDebuffApplied;

                OnWeaponEquipped(controller.currentWeapon);
            }

            public void Detach()
            {
                active = false;

                if (controller != null)
                {
                    controller.OnWeaponEquippeedServerside -=
                        OnWeaponEquipped;
                }

                if (player != null)
                {
                    player.OnAddedDebuffOnTarget -=
                        OnDebuffApplied;
                }

                if (equippedWeapon != null)
                {
                    equippedWeapon.onBasicAttackCreated -=
                        OnBasicAttackCreated;
                }

                equippedWeapon = null;

                ResetFragments();
            }

            public void ResetFragments()
            {
                if (AcheronUltimateSequenceSystem.IsActive(player))
                {
                    AcheronUltimateSequenceSystem.Cancel(
                        "Dream fragment state reset");
                }

                fragments = 0;
                generation++;

                nextDebuffFragmentTime = 0f;

                ultimateActive = false;

                ClearPendingDebuff();
                RemoveFragmentHUD();
            }

            private bool IsAcheronEquipped()
            {
                return active &&
                    player != null &&
                    !player.IsDead &&
                    equippedWeapon != null &&
                    controller != null &&
                    controller.currentWeapon == equippedWeapon;
            }

            private void OnWeaponEquipped(WeaponSimple weapon)
            {
                if (equippedWeapon != null)
                {
                    equippedWeapon.onBasicAttackCreated -=
                        OnBasicAttackCreated;
                }

                equippedWeapon = null;

                ResetFragments();

                if (!(weapon is WeaponSimple_Katana katana))
                    return;

                if (katana.entityId != WeaponRegistry.AcheronId)
                    return;

                equippedWeapon = katana;

                equippedWeapon.onBasicAttackCreated +=
                    OnBasicAttackCreated;

                Debug.Log(
                    $"[AcheronMod][Dream] System activated. " +
                    $"{fragments}/{MaxFragments}"
                );
            }

            // ========================================
            // Basic attack fragment generation
            // ========================================

            private void OnBasicAttackCreated(
                int index, ProjectileBase projectile)
            {
                if (!IsAcheronEquipped() || IsUltimateActive)
                    return;

                if (index != equippedWeapon.finalComboIdx)
                    return;

                if (!(projectile is MeleeCollision melee))
                    return;

                if (melee.owner != player)
                    return;

                bool rewarded = false;

                int attackGeneration = generation;

                melee.AddAttackEvent((target, damage, source) =>
                {
                    if (rewarded || !active)
                        return;

                    if (attackGeneration != generation)
                        return;

                    if (!IsAcheronEquipped() || IsUltimateActive)
                        return;

                    if (!(target is UnitAvatar victim) ||
                        victim == null)
                        return;

                    if (damage == null)
                        return;

                    rewarded = true;

                    GainFragment("FinalAttack");
                });
            }

            // ========================================
            // Debuff fragment generation
            // ========================================

            public void RecordDebuffConversion(string originalId)
            {
                ClearPendingDebuff();

                if (!IsAcheronEquipped() || IsUltimateActive)
                    return;

                // Electric and Plasma are excluded.
                if (originalId != "BURN" &&
                    originalId != "FROSTBITE")
                    return;

                pendingDebuffId = originalId;
                pendingDebuffFrame = Time.frameCount;
            }

            private void ClearPendingDebuff()
            {
                pendingDebuffId = null;
                pendingDebuffFrame = -1;
            }

            private void OnDebuffApplied(
                CharacterDebuff debuff, string id)
            {
                string originalId = pendingDebuffId;

                int conversionFrame = pendingDebuffFrame;

                ClearPendingDebuff();

                if (originalId == null ||
                    conversionFrame != Time.frameCount)
                    return;

                if (!NetworkServer.active ||
                    !IsAcheronEquipped() ||
                    IsUltimateActive)
                    return;

                if (!(debuff is AzusakaDebuff azusaka) ||
                    azusaka == null)
                    return;

                if (id != AzusakaDebuff.DebuffId)
                    return;

                if (azusaka.NetworkAttacker != player ||
                    azusaka.NetworkTarget == null ||
                    azusaka.IsEndBuff ||
                    azusaka.CurrentStack <= 0 ||
                    azusaka.BuffTimerRatio >= 1f)
                    return;

                if (fragments >= MaxFragments)
                    return;

                if (Time.time < nextDebuffFragmentTime)
                {
                    Debug.Log(
                        $"[AcheronMod][Dream] " +
                        $"Debuff reward on cooldown: {originalId}"
                    );

                    return;
                }

                nextDebuffFragmentTime =
                    Time.time + DebuffFragmentCooldown;

                GainFragment($"Debuff:{originalId}");
            }

            // ========================================
            // Independent ultimate activation
            // ========================================

            public bool TryActivateUltimate()
            {
                if (!NetworkServer.active ||
                    !IsAcheronEquipped() ||
                    CombatManager.Instance == null)
                    return false;

                if (IsUltimateActive)
                    return false;

                if (fragments < MaxFragments)
                {
                    Debug.Log(
                        $"[AcheronMod][Ultimate] Not ready. " +
                        $"Dream fragments: {fragments}/{MaxFragments}"
                    );

                    return false;
                }

                ultimateActive = true;

                try
                {
                    // Start the sequence before spending dream fragments.
                    if (!AcheronUltimateSequenceSystem.TryBegin(player))
                        return false;

                    int consumedFragments = fragments;

                    fragments = 0;

                    // Invalidate previous attack callbacks.
                    generation++;

                    ClearPendingDebuff();

                    RemoveFragmentHUD();

                    Debug.Log(
                        "[AcheronMod][Ultimate] Activated!"
                    );

                    Debug.Log(
                        $"[AcheronMod][Ultimate] " +
                        $"Fragments consumed: {consumedFragments}"
                    );

                    Debug.Log(
                        $"[AcheronMod][Dream] " +
                        $"Current fragments: {fragments}/{MaxFragments}"
                    );

                    return true;
                }
                catch (System.Exception exception)
                {
                    if (AcheronUltimateSequenceSystem.IsActive(player))
                    {
                        AcheronUltimateSequenceSystem.Cancel(
                            "Ultimate execution failed");
                    }

                    Debug.LogError(
                        $"[AcheronMod][Ultimate] " +
                        $"Execution failed: {exception}"
                    );

                    return false;
                }
                finally
                {
                    ClearPendingDebuff();

                    ultimateActive = false;

                    if (AcheronUltimateSequenceSystem.IsActive(player))
                    {
                        Debug.Log(
                            "[AcheronMod][Ultimate] " +
                            "Target snapshot prepared. Awaiting timed hits."
                        );
                    }
                }
            }

            // ========================================
            // Fragment management
            // ========================================

            private void GainFragment(string source)
            {
                if (!IsAcheronEquipped() || IsUltimateActive)
                    return;

                if (fragments >= MaxFragments)
                    return;

                fragments++;

                UpdateFragmentHUD();

                Debug.Log(
                    $"[AcheronMod][Dream] " +
                    $"Fragment gained: {fragments}/{MaxFragments} | " +
                    $"Source: {source}"
                );

                if (fragments == MaxFragments)
                {
                    Debug.Log(
                        "[AcheronMod][Dream] Ultimate ready!"
                    );
                }
            }

            // ========================================
            // HUD management
            // ========================================

            private void UpdateFragmentHUD()
            {
                if (player == null ||
                    !NetworkServer.active)
                    return;

                if (!hudCreated)
                {
                    player.CreateEffectHUD(
                        HudEntityId,
                        HudInstanceId
                    );

                    hudCreated = true;
                }

                player.SetEffectHUDValueReliable(
                    HudInstanceId,
                    fragments.ToString()
                );
            }

            private void RemoveFragmentHUD()
            {
                if (!hudCreated)
                    return;

                if (player != null &&
                    NetworkServer.active)
                {
                    player.DestroyEffectHUD(HudInstanceId);
                }

                hudCreated = false;
            }
        }
    }
}