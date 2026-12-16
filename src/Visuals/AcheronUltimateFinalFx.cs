using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    // All four approved sprite sequences share a pivot, orientation and uniform scale.
    // Pure presentation: the sequence driver is the sole owner of damage and game time.
    internal sealed class AcheronUltimateFinalFx : IDisposable
    {
        private const string Log = "[AcheronMod][UltimateFinalFx]";
        private const float FPS = 20f, PPU = 16f;
        internal const float CutAt = 2.94f;
        internal const float FractureAt = 3.00f;
        internal const float ChargeAt = 3.25f;
        internal const float ImpactAt = AcheronUltimateColorSystem.ImpactAt;
        private const int CutFrames = 10, FractureFrames = 8, CoreFrames = 12, ShardFrames = 12;
        private const int BurstFrame = 3;
        private const int GroupOrder = 32766; // Above the screen overlay (32765), below the actor (32767).
        private const float VisibleCutPixels = 242f;
        private const float ScreenOverscan = 1.04f;
        private static string packageRoot;
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly List<Sprite> sprites = new List<Sprite>();
        private GameObject root;
        private Material material;
        private SpriteRenderer cut, fracture, core, shards;
        private Sprite[] cutFrames, fractureFrames, coreFrames, shardFrames;
        private bool disposed;
        private int lastStage = -1;
        private bool cutShown, fractureShown, chargeShown, burstShown, shardsShown;
        private int lastCutFrame = -1, lastFractureFrame = -1;

        internal static void Configure(string path) => packageRoot = path;

        internal static AcheronUltimateFinalFx TryCreate(PlayerAvatar player, AcheronUltimateWeaponVisual visual)
        {
            if (!player || visual == null) return null;
            var fx = new AcheronUltimateFinalFx();
            try { fx.Begin(player, visual); return fx; }
            catch (Exception ex)
            {
                try { fx.Dispose(); }
                catch (Exception cleanupEx) { Debug.LogWarning($"{Log} Setup cleanup failed: {cleanupEx}"); }
                Debug.LogWarning($"{Log} Setup failed; final VFX skipped: {ex}");
                return null;
            }
        }

        private Sprite[] LoadFrames(string folder, string prefix, int count, int width, int height)
        {
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string name = $"{prefix}_{i:D2}.png";
                string path = Path.Combine(packageRoot, "assets", "fx", "ultimate", folder, name);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name };
                textures.Add(tex);
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), false) || tex.width != width || tex.height != height)
                    throw new InvalidOperationException($"Invalid FX texture: {name}");
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(.5f, .5f), PPU, 0, SpriteMeshType.FullRect);
                sprite.name = name;
                sprites.Add(sprite);
                frames[i] = sprite;
            }
            return frames;
        }

        private SpriteRenderer CreateRenderer(string name, int relativeOrder, int sortingLayer, int layer)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(root.transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = material;
            r.sortingLayerID = sortingLayer;
            r.sortingOrder = relativeOrder;
            r.enabled = false;
            return r;
        }

        // The cut crosses the screen through the same center used by the shatter shader.
        // Scale the full group, not each texture individually, to preserve the shard seam.
        private static float FitScale(Camera camera, Vector3 center, Vector2 direction)
        {
            Vector3 c = camera.WorldToViewportPoint(center);
            Vector3 d = camera.WorldToViewportPoint(center + (Vector3)direction) - c;
            if (c.z <= 0f || c.x < 0f || c.x > 1f || c.y < 0f || c.y > 1f)
                return 1f;
            float dx = Mathf.Abs(d.x), dy = Mathf.Abs(d.y);
            float forward = float.PositiveInfinity, backward = float.PositiveInfinity;
            if (dx > .00001f)
            {
                forward = Mathf.Min(forward, (d.x > 0f ? 1f-c.x : c.x) / dx);
                backward = Mathf.Min(backward, (d.x > 0f ? c.x : 1f-c.x) / dx);
            }
            if (dy > .00001f)
            {
                forward = Mathf.Min(forward, (d.y > 0f ? 1f-c.y : c.y) / dy);
                backward = Mathf.Min(backward, (d.y > 0f ? c.y : 1f-c.y) / dy);
            }
            float span = 2f * Mathf.Max(forward, backward);
            if (float.IsNaN(span) || float.IsInfinity(span) || span <= .01f) return 1f;
            return Mathf.Clamp(span * ScreenOverscan / (VisibleCutPixels / PPU), .25f, 4f);
        }

        private void Begin(PlayerAvatar player, AcheronUltimateWeaponVisual visual)
        {
            var camera = Camera.main;
            if (!camera || !camera.isActiveAndEnabled || string.IsNullOrWhiteSpace(packageRoot))
                throw new InvalidOperationException("Camera or package path unavailable.");
            var actor = player.TopdownActor;
            var body = actor ? actor.bodyRenderer : null;
            int layer = body ? body.gameObject.layer : player.gameObject.layer;
            if ((camera.cullingMask & (1 << layer)) == 0)
                throw new InvalidOperationException("Effect layer not visible to main camera.");
            var layers = SortingLayer.layers;
            if (layers.Length == 0) throw new InvalidOperationException("No sorting layers.");
            var top = layers[0];
            foreach (var item in layers) if (item.value > top.value) top = item;
            visual.GetSlashPath(3, out Vector3 from, out Vector3 to);
            Vector2 direction = (Vector2)(to - from);
            if (direction.sqrMagnitude < .0001f) throw new InvalidOperationException("Degenerate final slash path.");
            direction.Normalize();
            Vector3 center = visual.WaveOrigin;
            float scale = FitScale(camera, center, direction);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            cutFrames = LoadFrames("final_cut", "acheron_final_cut", CutFrames, 256, 64);
            fractureFrames = LoadFrames("final_fracture", "acheron_final_fracture", FractureFrames, 256, 256);
            coreFrames = LoadFrames("final_core", "acheron_final_core", CoreFrames, 256, 256);
            shardFrames = LoadFrames("final_shards", "acheron_final_shards", ShardFrames, 384, 384);
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader) throw new InvalidOperationException("Sprite shader unavailable.");
            material = new Material(shader) { name = "Acheron_UltimateFinalMaterial" };
            root = new GameObject("Acheron_UltimateFinalFx");
            root.layer = layer;
            root.SetActive(false);
            root.transform.position = center;
            root.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            root.transform.localScale = new Vector3(scale, scale, 1f);
            var group = root.AddComponent<SortingGroup>();
            group.sortingLayerID = top.id;
            group.sortingOrder = GroupOrder;
            cut = CreateRenderer("FinalCut", 0, top.id, layer);
            fracture = CreateRenderer("FinalFracture", 1, top.id, layer);
            shards = CreateRenderer("FinalShards", 2, top.id, layer);
            core = CreateRenderer("FinalCore", 3, top.id, layer);
            root.SetActive(true);
            Debug.Log($"{Log} Ready | Frames: {sprites.Count} | Cut: {CutFrames} | Fracture: {FractureFrames} | Core: {CoreFrames} | Shards: {ShardFrames} | Center: {center} | Angle: {angle:F1} | Scale: {scale:F3} | Layer: {top.name} ({GroupOrder}) | Impact: {ImpactAt:F2}s");
        }

        private static int Frame(float age) => Mathf.Max(0, Mathf.FloorToInt(age * FPS + .0001f));
        private static void Show(SpriteRenderer r, Sprite[] frames, int index)
        {
            r.sprite = frames[index];
            r.enabled = true;
        }
        private static void Hide(SpriteRenderer r) { if (r) r.enabled = false; }
        private static bool Play(SpriteRenderer r, Sprite[] frames, int index)
        {
            if (index >= frames.Length) { Hide(r); return false; }
            Show(r, frames, index); return true;
        }

        internal void Render(float elapsed)
        {
            if (disposed || !root) return;
            int stage = elapsed < CutAt ? 0 : elapsed < FractureAt ? 1 : elapsed < ChargeAt ? 2 : elapsed < ImpactAt ? 3 : elapsed < ImpactAt + ShardFrames / FPS ? 4 : 5;
            if (elapsed < ImpactAt)
            {
                if (elapsed >= CutAt)
                {
                    lastCutFrame = Mathf.Min(CutFrames - 1, Frame(elapsed - CutAt));
                    Show(cut, cutFrames, lastCutFrame);
                    cutShown = true;
                }
                if (elapsed >= FractureAt)
                {
                    lastFractureFrame = Mathf.Min(FractureFrames - 1, Frame(elapsed - FractureAt));
                    Show(fracture, fractureFrames, lastFractureFrame);
                    fractureShown = true;
                }
                if (elapsed >= ChargeAt)
                {
                    Show(core, coreFrames, Mathf.Min(BurstFrame - 1, Frame(elapsed - ChargeAt)));
                    chargeShown = true;
                }
            }
            else
            {
                // No closing or independent fade of either held layer. They disappear together.
                Hide(cut); Hide(fracture);
                int frame = Frame(elapsed - ImpactAt);
                burstShown |= Play(core, coreFrames, BurstFrame + frame);
                shardsShown |= Play(shards, shardFrames, frame);
            }
            if (stage != lastStage)
            {
                lastStage = stage;
                string name = stage == 0 ? "Waiting" : stage == 1 ? "Cut" : stage == 2 ? "Fracture" : stage == 3 ? "Charge" : stage == 4 ? "Shatter / burst" : "Hidden";
                Debug.Log($"{Log} Phase | {name} | Elapsed: {elapsed:F3}s | Cut frame: {lastCutFrame} | Fracture frame: {lastFractureFrame}");
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (root) { root.SetActive(false); Object.Destroy(root); }
            foreach (var s in sprites) if (s) Object.Destroy(s);
            foreach (var t in textures) if (t) Object.Destroy(t);
            if (material) Object.Destroy(material);
            Debug.Log($"{Log} Released | Cut: {cutShown} | Fracture: {fractureShown} | Charge: {chargeShown} | Burst: {burstShown} | Shards: {shardsShown} | Sprites released: {sprites.Count} | Textures released: {textures.Count}");
        }
    }
}
