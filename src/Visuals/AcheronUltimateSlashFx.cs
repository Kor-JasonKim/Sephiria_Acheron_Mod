using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    // Visual-only. All animation is sampled on the ultimate's real-time clock.
    internal sealed class AcheronUltimateSlashFx : IDisposable
    {
        private const string Log = "[AcheronMod][UltimateSlashFx]";
        private const float FPS = 20f, PPU = 16f;
        // Extend the luminous slash beyond both ends of the movement path.
        private const float SlashLengthMultiplier = 1.28f;
        private const float SlashHeightScale = 1.20f, BloomScale = .65f;
        private const float VisibleLength = 112f / PPU;
        private const int SlashFrames = 9, BloomFrames = 8, BloomCapacity = 32;
        private const int EffectOrder = 32766;
        private static readonly float[] Starts = { .90f, 1.55f, 2.20f };
        private static string packageRoot;
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly List<Sprite> sprites = new List<Sprite>();
        private Sprite[] slashSprites, bloomSprites;
        private readonly SpriteRenderer[] slashes = new SpriteRenderer[3];
        private readonly bool[] played = new bool[3], ended = new bool[3];
        private readonly Bloom[] blooms = new Bloom[BloomCapacity];
        private GameObject root;
        private Material material;
        private int layer, sortingLayer, shownBlooms, skippedBlooms, completedBlooms;
        private bool disposed;

        private sealed class Bloom
        {
            internal SpriteRenderer Renderer;
            internal bool Active;
            internal float Start;
        }

        internal static void Configure(string path) => packageRoot = path;

        internal static AcheronUltimateSlashFx TryCreate(PlayerAvatar player, AcheronUltimateWeaponVisual visual)
        {
            if (visual == null) return null;
            var fx = new AcheronUltimateSlashFx();
            try { fx.Begin(player, visual); return fx; }
            catch (Exception ex)
            {
                fx.Dispose();
                Debug.LogWarning($"{Log} Setup failed; slash VFX skipped: {ex}");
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

        private SpriteRenderer CreateRenderer(string name)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(root.transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = material;
            r.sortingLayerID = sortingLayer;
            r.sortingOrder = EffectOrder;
            r.enabled = false;
            return r;
        }

        private void Begin(PlayerAvatar player, AcheronUltimateWeaponVisual visual)
        {
            var camera = Camera.main;
            if (!player || !camera || !camera.isActiveAndEnabled || string.IsNullOrWhiteSpace(packageRoot))
                throw new InvalidOperationException("Player, camera or package path unavailable.");
            var actor = player.TopdownActor;
            var body = actor ? actor.bodyRenderer : null;
            layer = body ? body.gameObject.layer : player.gameObject.layer;
            if ((camera.cullingMask & (1 << layer)) == 0)
                throw new InvalidOperationException("Effect layer not visible to main camera.");
            var layers = SortingLayer.layers;
            if (layers.Length == 0) throw new InvalidOperationException("No sorting layers.");
            sortingLayer = layers[0].id;
            int highest = layers[0].value;
            foreach (var item in layers)
                if (item.value > highest) { highest = item.value; sortingLayer = item.id; }
            slashSprites = LoadFrames("slashes", "acheron_ultimate_slash", SlashFrames, 128, 40);
            bloomSprites = LoadFrames("blooms", "acheron_ultimate_bloom", BloomFrames, 40, 40);
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader) throw new InvalidOperationException("Sprite shader unavailable.");
            material = new Material(shader) { name = "Acheron_UltimateSlashMaterial" };
            root = new GameObject("Acheron_UltimateSlashFx");
            root.layer = layer;
            root.SetActive(false);
            for (int i = 0; i < slashes.Length; i++)
            {
                visual.GetSlashPath(i, out Vector3 from, out Vector3 to);
                Vector2 delta = (Vector2)(to - from);
                float length = delta.magnitude;
                if (length < .01f) throw new InvalidOperationException("Degenerate slash path.");
                var r = CreateRenderer($"Slash_{i+1}");
                r.sprite = slashSprites[0];
                r.transform.position = (from + to) * .5f;
                r.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                float visualLength = length * SlashLengthMultiplier;
                r.transform.localScale = new Vector3(visualLength / VisibleLength, SlashHeightScale, 1f);
                slashes[i] = r;
                Debug.Log($"{Log} Path | Hit: {i+1}/3 | From: {from} | To: {to} | Length: {length:F2} | VisualLength: {visualLength:F2} | Extension per end: {(visualLength - length) * .5f:F2}");
            }
            for (int i = 0; i < blooms.Length; i++)
            {
                var r = CreateRenderer($"Bloom_{i:D2}");
                r.transform.localScale = new Vector3(BloomScale, BloomScale, 1f);
                blooms[i] = new Bloom { Renderer = r };
            }
            root.SetActive(true);
            Debug.Log($"{Log} Ready | Slash frames: {SlashFrames} | Bloom frames: {BloomFrames} | FPS: {FPS} | Layer: {SortingLayer.IDToName(sortingLayer)} ({EffectOrder}) | Bloom capacity: {BloomCapacity}");
        }

        // Called only for successful hits 1-3; independent of damage calculations.
        internal void ShowBloom(Vector3 position, float elapsed)
        {
            if (disposed || !root) return;
            foreach (var b in blooms)
            {
                if (b.Active || !b.Renderer) continue;
                b.Active = true;
                b.Start = elapsed;
                b.Renderer.transform.position = position + Vector3.up * .22f;
                b.Renderer.transform.rotation = Quaternion.Euler(0f, 0f, (shownBlooms % 6) * 17f);
                b.Renderer.sprite = bloomSprites[0];
                b.Renderer.enabled = true;
                shownBlooms++;
                return;
            }
            skippedBlooms++;
        }

        internal void Render(float elapsed)
        {
            if (disposed || !root) return;
            for (int i = 0; i < slashes.Length; i++)
            {
                float age = elapsed - Starts[i];
                var r = slashes[i];
                if (age < 0f || !r) continue;
                int frame = Mathf.FloorToInt(age * FPS);
                if (frame >= SlashFrames)
                {
                    r.enabled = false;
                    if (played[i] && !ended[i])
                    {
                        ended[i] = true;
                        Debug.Log($"{Log} Finished | Slash: {i+1} | Elapsed: {elapsed:F3}s");
                    }
                    continue;
                }
                if (!played[i])
                {
                    played[i] = true;
                    Debug.Log($"{Log} Play | Slash: {i+1} | Elapsed: {elapsed:F3}s");
                }
                r.sprite = slashSprites[frame];
                // Swell perpendicular to the path during the cut, then contract
                // as the existing sprite animation fades. Keep the path axis fixed.
                float swell = age <= .15f
                    ? Mathf.SmoothStep(.75f, 1f, Mathf.Clamp01(age / .15f))
                    : Mathf.SmoothStep(1f, .72f, Mathf.Clamp01((age - .15f) / .30f));
                Vector3 scale = r.transform.localScale;
                scale.y = SlashHeightScale * swell;
                r.transform.localScale = scale;
                r.enabled = true;
            }
            foreach (var b in blooms)
            {
                if (!b.Active || !b.Renderer) continue;
                int frame = Mathf.Max(0, Mathf.FloorToInt((elapsed - b.Start) * FPS));
                if (frame >= BloomFrames)
                {
                    b.Active = false;
                    b.Renderer.enabled = false;
                    completedBlooms++;
                }
                else b.Renderer.sprite = bloomSprites[frame];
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
            int count = 0;
            foreach (bool p in played) if (p) count++;
            Debug.Log($"{Log} Released | Slashes: {count}/3 | Blooms shown: {shownBlooms} | Expired: {completedBlooms} | Capacity skipped: {skippedBlooms}");
        }
    }
}
