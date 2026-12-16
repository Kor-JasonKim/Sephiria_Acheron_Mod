using System.Collections.Generic;
using UnityEngine;

namespace SephiriaAcheronMod.Visuals
{
    // Visual coordinates only. Damage targets and real actor position are unchanged.
    internal sealed class AcheronUltimateMovement
    {
        internal const float CenterArrival = 0.22f;
        internal const float HorizontalHalfSpan = 0.32f; // viewport fraction
        internal const float DiagonalHalfHeight = 0.24f;
        internal const float FinalTravelFraction = 0.28f;
        // Each slash uses a different vertical lane; fractions of DiagonalHalfHeight.
        internal const float FirstStartHeightFactor = -0.42f;
        internal const float FirstEndHeightFactor = 0.04f;
        internal const float SecondEndHeightFactor = 0.75f;
        private const float ScreenMargin = 0.12f;
        // World-space fallback only when the camera cannot project onto the actor plane.
        private const float FallbackHalfSpan = 3.25f;
        private const float FallbackDiagonalHeight = 1.9f;
        private const float FallbackCenterOffset = 1.25f;
        private readonly Vector3 origin, center, near, far, secondEnd, diagonalNear, diagonalFar, final;
        private readonly float initialFacing;
        internal Vector3 WaveOrigin => center;
        private int lastStage = -1;
        private const string Log = "[AcheronMod][UltimateMovement]";

        internal AcheronUltimateMovement(Vector3 origin, Vector2 aim, float facing,
            IReadOnlyList<Vector3> targetPositions)
        {
            this.origin = origin;
            initialFacing = facing;
            float direction = Mathf.Abs(aim.x) > 0.15f ? Mathf.Sign(aim.x) : facing;
            if (direction == 0f) direction = 1f;
            float half = Mathf.Clamp(HorizontalHalfSpan, 0.05f, 0.5f - ScreenMargin);
            float height = Mathf.Clamp(DiagonalHalfHeight, 0.05f, 0.5f - ScreenMargin);
            float nearX = 0.5f - direction * half;
            float farX = 0.5f + direction * half;
            float finalX = Mathf.Clamp(farX - direction * FinalTravelFraction,
                ScreenMargin, 1f - ScreenMargin);
            var camera = Camera.main;
            string mode;
            // Project all waypoints on the world XY plane at the actor's original Z.
            // Use a single snapshot, so later camera movement cannot redirect the visual rig.
            if (camera && camera.isActiveAndEnabled &&
                TryProject(camera, 0.5f, 0.5f, origin.z, out var c) &&
                TryProject(camera, nearX, 0.5f + height * FirstStartHeightFactor, origin.z, out var n) &&
                TryProject(camera, farX, 0.5f + height * FirstEndHeightFactor, origin.z, out var f) &&
                TryProject(camera, nearX, 0.5f + height * SecondEndHeightFactor, origin.z, out var s2) &&
                TryProject(camera, nearX, 0.5f + height, origin.z, out var dn) &&
                TryProject(camera, farX, 0.5f - height, origin.z, out var df) &&
                TryProject(camera, finalX, 0.5f - height * 0.35f, origin.z, out var end))
            {
                center = c; near = n; far = f; secondEnd = s2;
                diagonalNear = dn; diagonalFar = df; final = end;
                mode = "Viewport";
            }
            else
            {
                Vector2 c2 = origin;
                if (targetPositions != null && targetPositions.Count > 0)
                {
                    Vector2 sum = Vector2.zero;
                    foreach (var p in targetPositions) sum += (Vector2)p - (Vector2)origin;
                    c2 += Vector2.ClampMagnitude(sum / targetPositions.Count, FallbackCenterOffset);
                }
                center = new Vector3(c2.x, c2.y, origin.z);
                Vector3 axis = new Vector3(direction, 0f, 0f);
                Vector3 left = center - axis * FallbackHalfSpan;
                Vector3 right = center + axis * FallbackHalfSpan;
                near = left + Vector3.up * (FallbackDiagonalHeight * FirstStartHeightFactor);
                far = right + Vector3.up * (FallbackDiagonalHeight * FirstEndHeightFactor);
                secondEnd = left + Vector3.up * (FallbackDiagonalHeight * SecondEndHeightFactor);
                diagonalNear = left + Vector3.up * FallbackDiagonalHeight;
                diagonalFar = right - Vector3.up * FallbackDiagonalHeight;
                final = diagonalFar - axis * (FallbackHalfSpan * FinalTravelFraction / half)
                    + Vector3.up * (FallbackDiagonalHeight * 0.65f);
                mode = "WorldFallback";
            }
            Debug.Log($"{Log} Prepared | Mode: {mode} | Camera: {(camera ? camera.name : "None")} | Targets: {targetPositions?.Count ?? 0} | Origin: {origin} | Center: {center} | Slash1: {near} -> {far} | Slash2: {far} -> {secondEnd} | Span: {Vector3.Distance(near, far):F2} | Slash3: {diagonalNear} -> {diagonalFar} | Final: {diagonalFar} -> {final}");
        }

        internal void GetSlashPath(int index, out Vector3 from, out Vector3 to)
        {
            switch (index)
            {
                case 0: from = near; to = far; return;
                case 1: from = far; to = secondEnd; return;
                case 2: from = diagonalNear; to = diagonalFar; return;
                case 3: from = diagonalFar; to = final; return;
                default: throw new System.ArgumentOutOfRangeException(nameof(index));
            }
        }

        private static bool TryProject(Camera camera, float x, float y, float z, out Vector3 point)
        {
            point = Vector3.zero;
            Ray ray = camera.ViewportPointToRay(new Vector3(x, y, 0f));
            if (Mathf.Abs(ray.direction.z) < 0.0001f) return false;
            float distance = (z - ray.origin.z) / ray.direction.z;
            if (distance < 0f || float.IsNaN(distance) || float.IsInfinity(distance)) return false;
            point = ray.GetPoint(distance);
            point.z = z;
            var viewport = camera.WorldToViewportPoint(point);
            return viewport.z >= camera.nearClipPlane && viewport.z <= camera.farClipPlane &&
                Mathf.Abs(viewport.x - x) < 0.01f && Mathf.Abs(viewport.y - y) < 0.01f;
        }

        private static Vector3 Travel(Vector3 from, Vector3 to, float t, float start, float end)
        {
            float u = Mathf.InverseLerp(start, end, t);
            return Vector3.Lerp(from, to, u * u * (3f - 2f * u));
        }

        private static float Facing(Vector3 from, Vector3 to, float fallback)
        {
            float dx = to.x - from.x;
            return Mathf.Abs(dx) > 0.05f ? Mathf.Sign(dx) : fallback;
        }

        internal void Sample(float t, out Vector3 position, out bool mirror)
        {
            int stage;
            float face = initialFacing;
            float first = Facing(near, far, initialFacing);
            float second = Facing(far, secondEnd, -first);
            float third = Facing(diagonalNear, diagonalFar, first);
            float last = Facing(diagonalFar, final, -third);
            if (t < CenterArrival) { stage = 0; position = Travel(origin, center, t, 0f, CenterArrival); }
            else if (t < AcheronUltimateWeaponVisual.DrawEnd) { stage = 1; position = center; }
            else if (t < 0.82f) { stage = 2; position = Travel(center, near, t, AcheronUltimateWeaponVisual.DrawEnd, 0.82f); face = first; }
            else if (t < 1.44f) { stage = 3; position = Travel(near, far, t, 0.88f, 1.12f); face = first; }
            else if (t < 1.96f) { stage = 4; position = Travel(far, secondEnd, t, 1.53f, 1.77f); face = second; }
            else if (t < 2.09f) { stage = 5; position = Travel(secondEnd, diagonalNear, t, 1.96f, 2.09f); face = third; }
            else if (t < 2.72f) { stage = 6; position = Travel(diagonalNear, diagonalFar, t, 2.17f, 2.43f); face = third; }
            else if (t < 3.62f) { stage = 7; position = Travel(diagonalFar, final, t, 2.94f, 3.06f); face = last; }
            else if (t < 4.05f) { stage = 8; position = Travel(final, origin, t, 3.62f, 4.02f); face = Facing(final, origin, initialFacing); }
            else { stage = 9; position = origin; }
            mirror = face != initialFacing;
            if (stage != lastStage)
            {
                lastStage = stage;
                Debug.Log($"{Log} Stage: {stage} | Elapsed: {t:F3}s | Visual: {position} | Mirrored: {mirror}");
            }
        }
    }
}
