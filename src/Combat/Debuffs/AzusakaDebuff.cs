using System.Collections.Generic;
using UnityEngine;
using Mirror;

namespace SephiriaAcheronMod.Combat.Debuffs
{
    public class AzusakaDebuff : CharacterDebuff
    {
        public const string DebuffId =
            "kor-jasonkim.acheron-weapon:AZUSAKA";

        public const int MaxStacks = 9;

        public const float InternalDuration = 600f;

        private static readonly HashSet<AzusakaDebuff>
            activeInstances = new HashSet<AzusakaDebuff>();

        public override string ID => DebuffId;

        public override int MaxStackCount => MaxStacks;
        public override bool CompareID(string id)
        {
            return base.CompareID(id)
                || id == "BURN"
                || id == "ELECTRIC"
                || id == "FROSTBITE";
        }

        protected override float GetBonusPercent(UnitAvatar attacker)
        {
            // Ignore ordinary debuff duration modifiers.
            return 0f;
        }

        protected override void OnSpawnFinalized()
        {
            base.OnSpawnFinalized();

            activeInstances.Add(this);

            LogStacks("Applied");
        }

        public override void AddStack()
        {
            if (IsEndBuff || NetworkTarget == null)
                return;

            int previousStack = CurrentStack;

            base.AddStack();

            if (CurrentStack != previousStack)
            {
                LogStacks("Stack increased");
            }
            else if (CurrentStack >= MaxStacks)
            {
                LogStacks("Maximum stacks reached");
            }
        }

        protected override void OnUpdate_Server()
        {
            if (IsEndBuff)
                return;

            if (NetworkTarget == null)
            {
                Destroy();
                return;
            }

            // Refresh the internal timer before expiration.
            float ratio = BuffTimerRatio;

            if (ratio >= 0.5f && ratio < 1f)
            {
                RefreshDurationTimer(InternalDuration, 0f);
            }
        }

        protected override void DestroyInner()
        {
            activeInstances.Remove(this);

            LogStacks("Removed");

            base.DestroyInner();
        }

        public override void OnStopServer()
        {
            activeInstances.Remove(this);

            base.OnStopServer();
        }

        private void LogStacks(string action)
        {
            string targetName = NetworkTarget != null
                ? NetworkTarget.name
                : "Unknown";

            Debug.Log(
                $"[AcheronMod][Azusaka] {action} | " +
                $"Target: {targetName} | " +
                $"Stacks: {CurrentStack}/{MaxStacks}"
            );
        }

        public static void RemoveAll()
        {
            var snapshot =
                new List<AzusakaDebuff>(activeInstances);

            if (NetworkServer.active)
            {
                foreach (var debuff in snapshot)
                {
                    if (debuff != null && !debuff.IsEndBuff)
                    {
                        debuff.Destroy();
                    }
                }
            }

            activeInstances.Clear();
        }
    }
}