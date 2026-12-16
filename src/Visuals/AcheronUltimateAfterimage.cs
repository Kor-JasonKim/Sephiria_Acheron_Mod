using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    // Presentation only. The caller supplies the ultimate's unscaled elapsed time.
    internal sealed class AcheronUltimateAfterimage : IDisposable
    {
        private const string Log = "[AcheronMod][UltimateAfterimage]";
        private const int Capacity = 10;
        private const float Lifetime = 0.18f;
        private const float SpawnInterval = 0.035f;
        private const float MinDistance = 0.42f;
        private const float Opacity = 0.52f;
        private static readonly Color Tint = new Color(1f, 0.24f, 0.36f, 1f);
        private readonly Transform source;
        private readonly SpriteRenderer[] parts;
        private readonly Material material;
        private readonly int sortingLayer, sortingOrder;
        private readonly Ghost[] ghosts = new Ghost[Capacity];
        private Vector3 previousPosition, lastSpawnPosition;
        private float lastSpawnTime;
        private bool hasPrevious, moving, disposed;
        private int nextSlot, spawned, expired, recycled;

        private sealed class Ghost
        {
            internal GameObject Root;
            internal SpriteRenderer[] Renderers;
            internal Color[] Colors;
            internal float Start;
            internal bool Active;
        }

        internal AcheronUltimateAfterimage(GameObject rig, Material sharedMaterial,
            SpriteRenderer body, SpriteRenderer blade, SpriteRenderer sheath)
        {
            source = rig.transform;
            material = sharedMaterial;
            parts = new[] { body, blade, sheath };
            var group = rig.GetComponent<SortingGroup>();
            sortingLayer = group.sortingLayerID;
            sortingOrder = Mathf.Max(-32768, group.sortingOrder - 1);
            Debug.Log($"{Log} Ready | Layer: {group.sortingLayerName} | Order: {sortingOrder} | Lifetime: {Lifetime:F2}s | Capacity: {Capacity}");
        }

        private static bool IsDashWindow(float t) =>
            (t >= 0f && t < 0.22f) ||
            (t >= 0.65f && t < 0.82f) ||
            (t >= 0.88f && t < 1.12f) ||
            (t >= 1.53f && t < 1.77f) ||
            (t >= 1.96f && t < 2.09f) ||
            (t >= 2.17f && t < 2.43f) ||
            (t >= 2.94f && t < 3.06f) ||
            (t >= 3.62f && t < 4.02f);

        internal void Render(float elapsed)
        {
            if (disposed || !source) return;
            foreach (var g in ghosts)
            {
                if (g == null || !g.Active) continue;
                float age = Mathf.Max(0f, elapsed - g.Start);
                if (age >= Lifetime)
                {
                    g.Active = false;
                    if (g.Root) g.Root.SetActive(false);
                    expired++;
                    continue;
                }
                float remaining = 1f - age / Lifetime;
                for (int i = 0; i < g.Renderers.Length; i++)
                {
                    var r = g.Renderers[i];
                    if (!r || !r.enabled) continue;
                    Color c = g.Colors[i];
                    c.a *= remaining * remaining;
                    r.color = c;
                }
            }
            Vector3 position = source.position;
            bool inWindow = IsDashWindow(elapsed);
            if (!hasPrevious || !inWindow || !moving)
            {
                lastSpawnPosition = hasPrevious && inWindow ? previousPosition : position;
                lastSpawnTime = elapsed - SpawnInterval;
            }
            bool changed = hasPrevious && (position - previousPosition).sqrMagnitude > 0.0001f;
            previousPosition = position;
            hasPrevious = true;
            moving = inWindow;
            if (!inWindow || !changed || elapsed - lastSpawnTime < SpawnInterval ||
                (position - lastSpawnPosition).sqrMagnitude < MinDistance * MinDistance) return;
            Spawn(elapsed);
            lastSpawnPosition = position;
            lastSpawnTime = elapsed;
        }

        private Ghost CreateGhost(int slot)
        {
            var g = new Ghost { Renderers = new SpriteRenderer[parts.Length], Colors = new Color[parts.Length] };
            // Publish early so a partial construction can also be disposed.
            ghosts[slot] = g;
            g.Root = new GameObject("Acheron_UltimateAfterimage_" + slot);
            g.Root.SetActive(false);
            g.Root.layer = source.gameObject.layer;
            var group = g.Root.AddComponent<SortingGroup>();
            group.sortingLayerID = sortingLayer;
            group.sortingOrder = sortingOrder;
            for (int i = 0; i < parts.Length; i++)
            {
                var obj = new GameObject(parts[i].name);
                obj.layer = parts[i].gameObject.layer;
                obj.transform.SetParent(g.Root.transform, false);
                var r = obj.AddComponent<SpriteRenderer>();
                r.sharedMaterial = material;
                g.Renderers[i] = r;
            }
            return g;
        }

        private void Spawn(float elapsed)
        {
            int slot = nextSlot;
            for (int i = 0; i < Capacity; i++)
            {
                int candidate = (nextSlot + i) % Capacity;
                if (ghosts[candidate] == null || !ghosts[candidate].Active)
                { slot = candidate; break; }
            }
            nextSlot = (slot + 1) % Capacity;
            var g = ghosts[slot] ?? CreateGhost(slot);
            if (g.Active) recycled++;
            g.Root.SetActive(false);
            var t = g.Root.transform;
            t.position = source.position;
            t.rotation = source.rotation;
            t.localScale = source.localScale;
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];
                var r = g.Renderers[i];
                r.enabled = p && p.enabled && p.sprite && !p.forceRenderingOff;
                if (!r.enabled) continue;
                r.transform.localPosition = p.transform.localPosition;
                r.transform.localRotation = p.transform.localRotation;
                r.transform.localScale = p.transform.localScale;
                r.sprite = p.sprite;
                r.flipX = p.flipX;
                r.flipY = p.flipY;
                r.drawMode = p.drawMode;
                if (p.drawMode != SpriteDrawMode.Simple) r.size = p.size;
                r.sortingLayerID = p.sortingLayerID;
                r.sortingOrder = p.sortingOrder;
                Color c = Tint;
                c.a = p.color.a * Opacity;
                g.Colors[i] = c;
                r.color = c;
            }
            g.Start = elapsed;
            g.Active = true;
            g.Root.SetActive(true);
            spawned++;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            int remaining = 0;
            foreach (var g in ghosts)
            {
                if (g == null || !g.Root) continue;
                if (g.Active) remaining++;
                g.Active = false;
                g.Root.SetActive(false);
                Object.Destroy(g.Root);
            }
            Debug.Log($"{Log} Released | Spawned: {spawned} | Expired: {expired} | Recycled: {recycled} | Removed active: {remaining}");
        }
    }
}
