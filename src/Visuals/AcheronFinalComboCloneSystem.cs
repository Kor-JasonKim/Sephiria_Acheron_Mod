using System;
using UnityEngine;
using SephiriaAcheronMod.Combat;

namespace SephiriaAcheronMod.Visuals
{
    // Visual-only copies around a provisional forward strike center.
    internal sealed class AcheronFinalComboCloneSystem
    {
        private const string LogPrefix = "[AcheronMod][FinalComboClones]";
        private const float ForwardRadius = 0.85f;
        private const float SideRadius = 0.95f;
        private const float CloneOpacity = 0.72f;
        private const float FadeEnd = 0.94f;
        private const float SwingAngle = 55f;
        private static readonly float[] SpawnAt = { 0.19f, 0.29f, 0.39f, 0.49f };
        private static readonly Vector2[] Corners = {
            new Vector2(-1f, 1f), new Vector2(1f, -1f),
            new Vector2(-1f, -1f), new Vector2(1f, 1f)
        };
        private readonly AcheronAfterimageSystem.Snapshot[] copies =
            new AcheronAfterimageSystem.Snapshot[4];
        private readonly Vector3 center;
        private Vector3 previousPosition;
        private readonly float rangeScale;
        private readonly Vector2 forward;
        private readonly Vector2 side;
        private int nextIndex;
        private bool hit;
        private float hitTime;
        private readonly float startTime;

        internal AcheronFinalComboCloneSystem(AcheronFinalComboRangeSystem.Geometry geometry)
        {
            forward = geometry.Forward;
            side = new Vector2(-forward.y, forward.x);
            center = geometry.Center;
            previousPosition = geometry.Origin;
            rangeScale = geometry.Scale;
            startTime = Time.time;
            Debug.Log($"{LogPrefix} Begin | Center: {center} | Direction: {forward} | Scale: {rangeScale:F2}");
        }

        internal void UpdateBeforeHit(AcheronAfterimageSystem.Snapshot source, float progress)
        {
            if (hit || source == null) return;
            while (nextIndex < copies.Length && progress >= SpawnAt[nextIndex])
            {
                int i = nextIndex++;
                Vector2 offset = forward * (Corners[i].x * ForwardRadius) +
                    side * (Corners[i].y * SideRadius);
                Vector3 position = center + (Vector3)(offset * rangeScale);
                Vector2 facing = -offset.normalized;
                copies[i] = source.Duplicate(position, forward, facing, CloneOpacity);
                if (copies[i] != null)
                {
                    AcheronFinalComboFxSystem.PlayTrail(previousPosition, position, rangeScale);
                    previousPosition = position;
                    Debug.Log($"{LogPrefix} Spawn | Index: {i + 1}/4 | Progress: {progress:F3} | Position: {position} | Facing: {facing}");
                }
            }
        }

        internal void OnHit()
        {
            hit = true;
            hitTime = Time.time;
            for (int i = 0; i < copies.Length; i++)
                copies[i]?.SetWeaponSwing((i % 2 == 0 ? 1f : -1f) * SwingAngle);
            Debug.Log($"{LogPrefix} Hit | Spawned: {Count}/4 | Elapsed: {Time.time - startTime:F3}s");
        }

        internal bool UpdateAfterHit(float progress)
        {
            if (!hit || Time.time - hitTime > 2f) return false;
            float fade = Mathf.InverseLerp(AcheronFinalComboVisualSystem.HitAt, FadeEnd, progress);
            foreach (var copy in copies) copy?.SetOpacity(CloneOpacity * (1f - fade));
            return progress < FadeEnd;
        }

        private int Count
        {
            get
            {
                int count = 0;
                foreach (var copy in copies) if (copy != null) count++;
                return count;
            }
        }

        internal void Dispose(string reason)
        {
            int count = Count;
            for (int i = 0; i < copies.Length; i++)
            {
                var copy = copies[i];
                copies[i] = null;
                if (copy == null) continue;
                try { copy.Dispose(); }
                catch (Exception ex) { Debug.LogWarning($"{LogPrefix} Dispose failed: {ex}"); }
            }
            Debug.Log($"{LogPrefix} Removed | Reason: {reason} | Count: {count} | Lifetime: {Time.time - startTime:F3}s");
        }
    }
}
