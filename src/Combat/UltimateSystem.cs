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

        // Damage is calculated once, before the sequence freezes the world.
        // Never retain DamageInstance objects: the game reuses them from a pool.
        internal static AttackPlan Prepare(PlayerAvatar caster)
        {
            if (!NetworkServer.active || caster == null || caster.IsDead ||
                CombatManager.Instance == null)
                throw new System.InvalidOperationException("Ultimate caster/session unavailable.");

            var plan = new AttackPlan(caster);
            Camera camera = Camera.main;
            // Camera.main is a candidate, not a verified game-specific camera.
            // Use the old radius if there is no usable world camera.
            if (camera != null && camera.enabled && camera.orthographic)
            {
                Vector3 view = camera.WorldToViewportPoint(caster.transform.position);
                if (!IsInsideViewport(view, camera)) camera = null;
            }
            else camera = null;

            var seen = new HashSet<UnitAvatar>();
            foreach (var target in new List<UnitAvatar>(CombatManager.Instance.AllCreatures))
            {
                if (!IsValidTarget(caster, target, plan.HostileLayers) || !seen.Add(target))
                    continue;

                if (camera != null)
                {
                    if (!IsInsideViewport(camera.WorldToViewportPoint(target.transform.position), camera))
                        continue;
                }
                else if (((Vector2)target.transform.position - plan.Center).sqrMagnitude > AttackRadius * AttackRadius)
                    continue;

                int stacks = GetAzusakaStacks(caster, target);
                float total = plan.BaseDamage * (1f + stacks * AzusakaDamageBonusPerStack);
                plan.Targets.Add(new TargetSnapshot(target, stacks, total));
                Debug.Log($"[AcheronMod][Ultimate] Snapshot | Target: {target.name} | NetID: {target.netId} | Azusaka: {stacks}/{AzusakaDebuff.MaxStacks} | Total: {total:F2}");
            }

            Debug.Log($"[AcheronMod][Ultimate] Prepared | Mode: {(camera != null ? "Viewport" : "RadiusFallback")} | Camera: {(camera != null ? camera.name : "None")} | RadiusFallback: {AttackRadius:F2} | Base damage: {plan.BaseDamage:F2} | Targets: {plan.Targets.Count}");
            return plan;
        }

        private static bool IsInsideViewport(Vector3 view, Camera camera)
        {
            return view.z >= camera.nearClipPlane && view.z <= camera.farClipPlane &&
                view.x >= 0f && view.x <= 1f && view.y >= 0f && view.y <= 1f;
        }

        internal sealed class TargetSnapshot
        {
            internal readonly UnitAvatar Target;
            internal readonly int Stacks;
            internal readonly float Total;
            internal bool Hit;
            internal bool OwnHitInvincibility;

            internal TargetSnapshot(UnitAvatar target, int stacks, float total)
            {
                Target = target;
                Stacks = stacks;
                Total = total;
            }
        }

        internal sealed class AttackPlan
        {
            private readonly PlayerAvatar caster;
            internal readonly Vector2 Center;
            internal readonly long HostileLayers;
            internal readonly float BaseDamage;
            internal readonly List<TargetSnapshot> Targets = new List<TargetSnapshot>();
            private int nextHit;
            private bool closed;
            private bool applying;
            private bool closeRequested;
            private string closeReason;

            // UnitAvatar's ordinary post-hit i-frame timer uses scaled time.
            // Only bypass a flag created by a previous successful hit of THIS sequence.
            // Never bypass pre-existing immunity, guard, dodge, or absolute invulnerability.
            private static readonly System.Reflection.FieldInfo HitInvincibleField =
                HarmonyLib.AccessTools.Field(typeof(UnitAvatar), "isHitInvincibleEnabled");

            internal AttackPlan(PlayerAvatar owner)
            {
                caster = owner;
                Center = owner.transform.position;
                HostileLayers = owner.GetHostileFactionLayers(EDamageFromType.DirectAttack);
                BaseDamage = CalculateBaseDamage(owner);
                if (HitInvincibleField == null || HitInvincibleField.FieldType != typeof(bool))
                    Debug.LogWarning("[AcheronMod][Ultimate] Post-hit immunity field unavailable; native protection retained.");
            }

            internal void ApplyHit(int index, int weight, System.Action<Vector3> onSuccessfulHit = null)
            {
                if (closed || closeRequested || index != nextHit) return;
                if (index < 0 || index > 3 || weight != (index == 3 ? 40 : 20))
                    throw new System.ArgumentOutOfRangeException(nameof(index), "Unexpected ultimate hit phase.");
                nextHit++;
                applying = true;
                int successful = 0;
                try
                {
                    foreach (var snapshot in Targets)
                    {
                        if (closeRequested || caster == null || caster.IsDead || !NetworkServer.active)
                            break;
                        UnitAvatar target = snapshot.Target;
                        if (!IsValidTarget(caster, target, HostileLayers)) continue;

                        float amount = snapshot.Total * (weight / 100f);
                        Vector2 direction = (Vector2)target.transform.position - Center;
                        string targetName = target.name;
                        uint targetId = target.netId;
                        Vector3 hitPosition = target.transform.position;
                        var damage = DamageInstance.GetDamage(caster, DamageId,
                            target.transform.position, HostileLayers, amount,
                            EDamageType.Slice, EDamageFromType.DirectAttack,
                            direction.normalized, 1, 0f);
                        damage.elementalType = EDamageElementalType.Chaos;
                        damage.SetCustomColor(true, AcheronUltimateDamageParticlePatch.DamageColor);

                        bool hasField = HitInvincibleField != null && HitInvincibleField.FieldType == typeof(bool);
                        bool before = hasField && (bool)HitInvincibleField.GetValue(target);
                        bool bypass = before && snapshot.OwnHitInvincibility;
                        if (bypass) HitInvincibleField.SetValue(target, false);
                        EApplyDamageResult result;
                        try
                        {
                            result = target.ApplyDamage(damage);
                            if (result == EApplyDamageResult.Success)
                            {
                                snapshot.Hit = true;
                                successful++;
                                // A successful hit may itself create the ordinary i-frame.
                                if (hasField && target != null && !before &&
                                    (bool)HitInvincibleField.GetValue(target))
                                    snapshot.OwnHitInvincibility = true;
                            }
                        }
                        finally
                        {
                            // Restore the original flag even on failure/exception.
                            // A successful ApplyDamage is allowed to reset its native timer.
                            if (bypass && target != null) HitInvincibleField.SetValue(target, true);
                        }
                        if (result == EApplyDamageResult.Success && onSuccessfulHit != null)
                        {
                            try { onSuccessfulHit(hitPosition); }
                            catch (System.Exception ex)
                            { Debug.LogWarning($"[AcheronMod][UltimateSlashFx] Bloom callback failed: {ex}"); }
                        }
                        Debug.Log($"[AcheronMod][Ultimate] Hit | Phase: {index + 1}/4 | Target: {targetName} | NetID: {targetId} | AzusakaSnapshot: {snapshot.Stacks}/{AzusakaDebuff.MaxStacks} | Weight: {weight}% | Total: {snapshot.Total:F2} | Requested: {amount:F2} | Result: {result} | OwnIFrameBypass: {bypass}");
                    }
                    Debug.Log($"[AcheronMod][Ultimate] Phase finished | Hit: {index + 1}/4 | Successful: {successful}");
                }
                finally
                {
                    applying = false;
                    if (closeRequested) Close(closeReason);
                }
                if (index == 3) Close("Final hit completed");
            }

            // Consume only marks of targets successfully hit, once, including on interruption.
            internal void Close(string reason)
            {
                if (closed) return;
                if (applying)
                {
                    closeRequested = true;
                    closeReason = reason;
                    return;
                }
                closed = true;
                int consumed = 0, hitCount = 0;
                foreach (var snapshot in Targets)
                {
                    if (!snapshot.Hit) continue;
                    hitCount++;
                    if (snapshot.Target == null || caster == null || !NetworkServer.active) continue;
                    try { consumed += ConsumeAzusaka(caster, snapshot.Target); }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"[AcheronMod][Ultimate] Azusaka cleanup failed: {ex}");
                    }
                }
                Debug.Log($"[AcheronMod][Ultimate] Attack finished | Reason: {reason} | Phases: {nextHit}/4 | Targets hit: {hitCount} | Total Azusaka consumed: {consumed}");
                Targets.Clear();
            }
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
            PlayerAvatar caster, UnitAvatar target, long hostileLayers)
        {
            if (target == null || target == caster || target.IsDead ||
                target.canBeTarget <= 0 || !target.gameObject.activeInHierarchy)
                return false;

            return target.monsterType == EMonsterType.Dummy ||
                CombatManager.ContainsAttackableFaction(hostileLayers, target.faction);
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