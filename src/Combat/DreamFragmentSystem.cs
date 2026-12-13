using System.Collections.Generic;
using UnityEngine;
using SephiriaAcheronMod.Weapons;

namespace SephiriaAcheronMod.Combat
{
    public static class DreamFragmentSystem
    {
        public const int MaxFragments = 9;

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
                    "[AcheronMod][Dream] Weapon controller not found."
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
            private readonly PlayerAvatar player;
            private readonly WeaponControllerSimple controller;

            private WeaponSimple_Katana equippedWeapon;

            private int fragments;
            private int generation;
            private bool active;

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
                fragments = 0;
                generation++;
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

            private void OnBasicAttackCreated(
                int index, ProjectileBase projectile)
            {
                if (!active || equippedWeapon == null)
                    return;

                if (index != equippedWeapon.finalComboIdx)
                    return;

                if (!(projectile is MeleeCollision melee))
                    return;

                if (melee.owner != player)
                    return;

                // Each generated attack has its own
                // reward flag and generation number.
                bool rewarded = false;
                int attackGeneration = generation;

                melee.AddAttackEvent((target, damage, source) =>
                {
                    if (rewarded || !active)
                        return;

                    if (attackGeneration != generation)
                        return;

                    if (equippedWeapon == null ||
                        controller == null ||
                        controller.currentWeapon != equippedWeapon)
                        return;

                    if (!(target is UnitAvatar victim) ||
                        victim == null)
                        return;

                    if (damage == null)
                        return;

                    rewarded = true;

                    GainFragment();
                });
            }

            private void GainFragment()
            {
                if (fragments >= MaxFragments)
                    return;

                fragments++;

                Debug.Log(
                    $"[AcheronMod][Dream] " +
                    $"Fragment gained: {fragments}/{MaxFragments}"
                );

                if (fragments == MaxFragments)
                {
                    Debug.Log(
                        "[AcheronMod][Dream] Ultimate ready!"
                    );
                }
            }
        }
    }
}