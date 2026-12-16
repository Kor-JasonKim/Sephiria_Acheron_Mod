using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace SephiriaAcheronMod.Combat
{
    // Preserve the game's actual damage feedback (including critical icons).
    // Mirror's queued RPC carries color bytes, not the original damage ID.
    // Reserve one RGB triplet for ultimate damage and restore the visible color
    // at SetDamage. This works even when the host receives the RPC a frame later.
    internal static class AcheronUltimateDamageParticlePatch
    {
        private const string HarmonyId = "kor-jasonkim.acheron-weapon.ultimate-damage-particle";
        private const string Log = "[AcheronMod][UltimateDamageParticle]";
        private const int MarkerR = 219, MarkerG = 34, MarkerB = 67;
        private static readonly Color DisplayColor = new Color(0.85f, 0.12f, 0.25f, 1f);
        // A quarter of a byte avoids float truncation at exact byte boundaries;
        // both truncating and rounding conversion produce the reserved bytes.
        private static readonly Color MarkerColor = new Color(
            (MarkerR + 0.25f) / 255f, (MarkerG + 0.25f) / 255f,
            (MarkerB + 0.25f) / 255f, 1f);
        private static readonly HashSet<UI_DamageParticle> tracked = new HashSet<UI_DamageParticle>();
        private static Harmony harmony;

        internal static Color DamageColor => harmony != null ? MarkerColor : DisplayColor;

        internal static void Install()
        {
            if (harmony != null) return;
            var instance = new Harmony(HarmonyId);
            try
            {
                Patch(instance, "Update", null, nameof(UseUnscaledUpdate));
                Patch(instance, "Move", null, nameof(UseUnscaledMove));
                Patch(instance, "SetDamage", nameof(BeforeSetDamage), null);
                Patch(instance, "OnSpawn", nameof(ClearParticle), null);
                Patch(instance, "OnDespawn", nameof(ClearParticle), null);
                harmony = instance;
                Debug.Log($"{Log} Installed | Ultimate-only unscaled damage feedback");
            }
            catch (Exception ex)
            {
                instance.UnpatchAll(HarmonyId);
                tracked.Clear();
                Debug.LogError($"{Log} Install failed; native damage feedback retained: {ex}");
            }
        }

        private static void Patch(Harmony instance, string method, string prefix, string transpiler)
        {
            var original = AccessTools.DeclaredMethod(typeof(UI_DamageParticle), method);
            if (original == null) throw new MissingMethodException(typeof(UI_DamageParticle).Name, method);
            instance.Patch(original,
                prefix: prefix == null ? null : new HarmonyMethod(typeof(AcheronUltimateDamageParticlePatch), prefix),
                transpiler: transpiler == null ? null : new HarmonyMethod(typeof(AcheronUltimateDamageParticlePatch), transpiler));
        }

        private static void BeforeSetDamage(UI_DamageParticle __instance, string __0, ref Color __1)
        {
            // SetDamage may be called again on a pooled object. Always reset first.
            tracked.Remove(__instance);
            if (Mathf.RoundToInt(__1.r * 255f) != MarkerR ||
                Mathf.RoundToInt(__1.g * 255f) != MarkerG ||
                Mathf.RoundToInt(__1.b * 255f) != MarkerB)
                return;

            // Do not retain destroyed objects if a scene unload bypasses OnDespawn.
            tracked.RemoveWhere(p => p == null);
            tracked.Add(__instance);
            __1 = DisplayColor;
            Debug.Log($"{Log} Spawn | Text: {__0} | TimeScale: {Time.timeScale:F3} | Unscaled: True");
        }

        private static void ClearParticle(UI_DamageParticle __instance) => tracked.Remove(__instance);

        private static float DeltaTime(UI_DamageParticle particle) =>
            tracked.Contains(particle) ? Time.unscaledDeltaTime : Time.deltaTime;

        private static IEnumerable<CodeInstruction> UseUnscaledUpdate(IEnumerable<CodeInstruction> instructions) =>
            ReplaceDeltaTime(instructions, 2, "Update");

        private static IEnumerable<CodeInstruction> UseUnscaledMove(IEnumerable<CodeInstruction> instructions) =>
            ReplaceDeltaTime(instructions, 3, "Move");

        private static IEnumerable<CodeInstruction> ReplaceDeltaTime(
            IEnumerable<CodeInstruction> instructions, int expected, string method)
        {
            var getter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime));
            var replacement = AccessTools.DeclaredMethod(typeof(AcheronUltimateDamageParticlePatch), nameof(DeltaTime));
            if (getter == null || replacement == null)
                throw new MissingMethodException("Damage particle time getter unavailable.");

            var result = new List<CodeInstruction>();
            int count = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, getter))
                {
                    // Keep original branch labels on the first inserted instruction.
                    instruction.opcode = OpCodes.Ldarg_0;
                    instruction.operand = null;
                    result.Add(instruction);
                    result.Add(new CodeInstruction(OpCodes.Call, replacement));
                    count++;
                }
                else result.Add(instruction);
            }
            // Refuse partial rewrites if the base game's implementation changes.
            if (count != expected)
                throw new InvalidOperationException($"{method}: expected {expected} deltaTime calls, found {count}.");
            Debug.Log($"{Log} Patched | {method} | Time reads: {count}");
            return result;
        }

        internal static void Cleanup()
        {
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
            tracked.Clear();
        }
    }
}
