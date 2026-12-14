using System.Collections.Generic;
using UnityEngine;
using Mirror;
using SephiriaAcheronMod.Combat.Debuffs;

namespace SephiriaAcheronMod.Combat
{
    public static class UltimateSystem
    {
        public const string DamageId =
            "Acheron_Ultimate";

        public const float AttackRadius = 5f;

        public const float DamageMultiplier = 3f;

        public const float AzusakaDamageBonusPerStack = 0.1f;

        private static readonly Color UltimateDamageColor =
            new Color(0.85f, 0.12f, 0.25f, 1f);

        public static void Execute(PlayerAvatar caster)
        {
            if (!NetworkServer.active ||
                caster == null ||
                caster.IsDead ||
                CombatManager.Instance == null)
                return;

            Vector2 center = caster.transform.position;

            long hostileLayers = caster.GetHostileFactionLayers(
                EDamageFromType.DirectAttack
            );

            float baseDamage = CalculateBaseDamage(caster);

            var targets = new List<UnitAvatar>(
                CombatManager.Instance.AllCreatures
            );

            var processedTargets = new HashSet<UnitAvatar>();

            var targetSnapshots =
                new List<(UnitAvatar Target, int Stacks)>();

            // Store successfully hit targets.
            var hitTargets = new List<UnitAvatar>();

            // ========================================
            // Snapshot targets and Azusaka stacks
            // ========================================

            foreach (var target in targets)
            {
                if (!IsValidTarget(
                    caster, target, center, hostileLayers))
                    continue;

                if (!processedTargets.Add(target))
                    continue;

                int stacks = GetAzusakaStacks(caster, target);

                targetSnapshots.Add((target, stacks));
            }

            Debug.Log(
                $"[AcheronMod][Ultimate] Attack started | " +
                $"Radius: {AttackRadius:F2} | " +
                $"Base damage: {baseDamage:F2} | " +
                $"Targets: {targetSnapshots.Count}"
            );

            // ========================================
            // Apply ultimate damage
            // ========================================

            foreach (var snapshot in targetSnapshots)
            {
                if (caster == null || caster.IsDead)
                    break;

                var target = snapshot.Target;

                if (!IsValidTarget(
                    caster, target, center, hostileLayers))
                    continue;

                int azusakaStacks = snapshot.Stacks;

                float azusakaMultiplier =
                    1f + azusakaStacks *
                    AzusakaDamageBonusPerStack;

                float targetDamage =
                    baseDamage * azusakaMultiplier;

                Vector2 direction =
                    (Vector2)target.transform.position - center;

                var damage = DamageInstance.GetDamage(
                    caster,
                    DamageId,
                    target.transform.position,
                    hostileLayers,
                    targetDamage,
                    EDamageType.Slice,
                    EDamageFromType.DirectAttack,
                    direction.normalized,
                    1,
                    0f
                );

                damage.elementalType =
                    EDamageElementalType.Chaos;

                damage.SetCustomColor(
                    true,
                    UltimateDamageColor
                );

                string targetName = target.name;
                uint targetId = target.netId;

                var result = target.ApplyDamage(damage);

                if (result == EApplyDamageResult.Success)
                {
                    hitTargets.Add(target);

                    Debug.Log(
                        $"[AcheronMod][Ultimate] Hit | " +
                        $"Target: {targetName} | " +
                        $"NetID: {targetId} | " +
                        $"Element: Chaos | " +
                        $"Azusaka: {azusakaStacks}/" +
                        $"{AzusakaDebuff.MaxStacks} | " +
                        $"Multiplier: x{azusakaMultiplier:F2} | " +
                        $"Base damage: {baseDamage:F2} | " +
                        $"Amplified damage: {targetDamage:F2}"
                    );
                }
                else
                {
                    Debug.Log(
                        $"[AcheronMod][Ultimate] Hit failed | " +
                        $"Target: {targetName} | " +
                        $"Result: {result}"
                    );
                }
            }

            // ========================================
            // Consume Azusaka after all damage
            // ========================================

            int consumedStacks = 0;

            foreach (var target in hitTargets)
            {
                if (target == null)
                    continue;

                consumedStacks += ConsumeAzusaka(
                    caster, target
                );
            }

            Debug.Log(
                $"[AcheronMod][Ultimate] Attack finished | " +
                $"Targets hit: {hitTargets.Count} | " +
                $"Total Azusaka consumed: {consumedStacks}"
            );
        }

        // ========================================
        // Read Azusaka stacks
        // ========================================

        private static int GetAzusakaStacks(
            PlayerAvatar caster, UnitAvatar target)
        {
            if (caster == null || target == null)
                return 0;

            foreach (var debuff in target.Debuffs)
            {
                if (!(debuff is AzusakaDebuff azusaka) ||
                    azusaka == null)
                    continue;

                if (azusaka.IsEndBuff)
                    continue;

                if (azusaka.NetworkAttacker != caster)
                    continue;

                if (azusaka.CurrentStack <= 0 ||
                    azusaka.BuffTimerRatio >= 1f)
                    continue;

                return Mathf.Clamp(
                    (int)azusaka.CurrentStack,
                    0,
                    AzusakaDebuff.MaxStacks
                );
            }

            return 0;
        }

        // ========================================
        // Consume Azusaka
        // ========================================

        private static int ConsumeAzusaka(
            PlayerAvatar caster, UnitAvatar target)
        {
            if (!NetworkServer.active ||
                caster == null ||
                target == null)
                return 0;

            var debuffsToRemove =
                new List<AzusakaDebuff>();

            // Collect first because Destroy() modifies
            // the target's debuff collection.
            foreach (var debuff in target.Debuffs)
            {
                if (!(debuff is AzusakaDebuff azusaka) ||
                    azusaka == null)
                    continue;

                if (azusaka.IsEndBuff)
                    continue;

                if (azusaka.NetworkAttacker != caster)
                    continue;

                debuffsToRemove.Add(azusaka);
            }

            int consumedStacks = 0;

            string targetName = target.name;
            uint targetId = target.netId;

            foreach (var azusaka in debuffsToRemove)
            {
                if (azusaka == null || azusaka.IsEndBuff)
                    continue;

                int stacks = Mathf.Clamp(
                    (int)azusaka.CurrentStack,
                    0,
                    AzusakaDebuff.MaxStacks
                );

                azusaka.Destroy();

                consumedStacks += stacks;
            }

            int remainingStacks =
                GetAzusakaStacks(caster, target);

            Debug.Log(
                $"[AcheronMod][Ultimate] Azusaka consumed | " +
                $"Target: {targetName} | " +
                $"NetID: {targetId} | " +
                $"Consumed: {consumedStacks} | " +
                $"Remaining: {remainingStacks}/" +
                $"{AzusakaDebuff.MaxStacks}"
            );

            return consumedStacks;
        }

        // ========================================
        // Target validation
        // ========================================

        private static bool IsValidTarget(
            PlayerAvatar caster,
            UnitAvatar target,
            Vector2 center,
            long hostileLayers)
        {
            if (target == null ||
                target == caster ||
                target.IsDead ||
                target.canBeTarget <= 0)
                return false;

            if (target.monsterType != EMonsterType.Dummy &&
                !CombatManager.ContainsAttackableFaction(
                    hostileLayers, target.faction))
                return false;

            Vector2 offset =
                (Vector2)target.transform.position - center;

            return offset.sqrMagnitude <=
                AttackRadius * AttackRadius;
        }

        // ========================================
        // Base damage calculation
        // ========================================

        private static float CalculateBaseDamage(
            PlayerAvatar caster)
        {
            float fire =
                caster.GetCustomStatUnsafe("FIREDAMAGE");

            float ice =
                caster.GetCustomStatUnsafe("ICEDAMAGE");

            float lightning =
                caster.GetCustomStatUnsafe("LIGHTNINGDAMAGE");

            float physical =
                caster.GetCustomStatUnsafe("PHYSICALDAMAGE");

            float damage = Mathf.Max(
                Mathf.Max(fire, ice),
                Mathf.Max(lightning, physical)
            );

            damage *= 1f +
                caster.GetCustomStat(
                    ECustomStat.WeaponDamageBonus
                ) / 100f;

            damage *= 1f +
                caster.GetCustomStat(
                    ECustomStat.SpecialAttackDamageBonus
                ) / 100f;

            damage *= 1f +
                caster.GetCustomStat(
                    ECustomStat.FinalWeaponDamage
                ) / 100f;

            damage *= DamageMultiplier;

            return Mathf.Max(0f, damage);
        }
    }
}