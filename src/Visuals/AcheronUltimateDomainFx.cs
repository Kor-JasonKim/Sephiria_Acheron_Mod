using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    // Visual-only particles, evaluated directly on the unscaled sequence clock.
    internal sealed class AcheronUltimateDomainFx : IDisposable
    {
        private const string Log = "[AcheronMod][UltimateDomainFx]";
        private const int BurstCount = 22;
        private const int DriftCount = 24;
        private const int PetalOrder = 32766;
        private const float PPU = 16f;
        private const float BurstStart = AcheronUltimateColorSystem.WaveStart;
        private const float DriftStart = 0.62f;
        private const float FadeStart = AcheronUltimateColorSystem.FadeOutStart;
        private const float FadeEnd = AcheronUltimateColorSystem.FadeOutEnd;
        private static string packageRoot;
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly List<Sprite> sprites = new List<Sprite>();
        private readonly List<Petal> petals = new List<Petal>();
        private GameObject root;
        private Material material;
        private Camera camera;
        private Vector2 center;
        private float depth;
        private bool disposed;
        private int stage = -1, shownBurst, shownDrift;

        private sealed class Petal
        {
            internal SpriteRenderer Renderer;
            internal bool Burst, Shown;
            internal float Start, Life, Angle, Distance, Spin, Rotation, Size, Alpha, X, Y, Speed, Phase;
        }

        internal static void Configure(string rootPath) => packageRoot = rootPath;
        internal static AcheronUltimateDomainFx TryCreate(PlayerAvatar player, Vector3 waveOrigin)
        {
            var fx = new AcheronUltimateDomainFx();
            try { fx.Begin(player, waveOrigin); return fx; }
            catch (Exception ex)
            {
                fx.Dispose();
                Debug.LogWarning($"{Log} Setup failed; petals skipped: {ex}");
                return null;
            }
        }
        private static float Range(System.Random random, float a, float b) => a + (b - a) * (float)random.NextDouble();
        private void Begin(PlayerAvatar player, Vector3 waveOrigin)
        {
            camera = Camera.main;
            if (!player || !camera || !camera.isActiveAndEnabled || string.IsNullOrWhiteSpace(packageRoot))
                throw new InvalidOperationException("Player, camera or package path unavailable.");
            var viewport = camera.WorldToViewportPoint(waveOrigin);
            center = new Vector2(Mathf.Clamp01(viewport.x), Mathf.Clamp01(viewport.y));
            depth = camera.WorldToViewportPoint(player.transform.position).z;
            if (depth <= camera.nearClipPlane || depth >= camera.farClipPlane)
                throw new InvalidOperationException("Invalid camera depth.");
            var actor = player.TopdownActor;
            var body = actor ? actor.bodyRenderer : null;
            int layer = body ? body.gameObject.layer : player.gameObject.layer;
            if ((camera.cullingMask & (1 << layer)) == 0)
                throw new InvalidOperationException("Petal layer not visible to main camera.");
            var layers = SortingLayer.layers;
            if (layers.Length == 0) throw new InvalidOperationException("No sorting layers.");
            int top = layers[0].id, highest = layers[0].value;
            foreach (var sorting in layers)
                if (sorting.value > highest) { highest = sorting.value; top = sorting.id; }
            for (int i = 0; i < 3; i++)
            {
                string name = $"acheron_petal_{i:D2}.png";
                string path = Path.Combine(packageRoot, "assets", "fx", "ultimate", "petals", name);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name };
                textures.Add(tex);
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), false) || tex.width != 12 || tex.height != 12)
                    throw new InvalidOperationException($"Invalid petal texture: {name}");
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), PPU, 0, SpriteMeshType.FullRect);
                sprite.name = name;
                sprites.Add(sprite);
            }
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader) throw new InvalidOperationException("Sprite shader unavailable.");
            material = new Material(shader) { name = "Acheron_UltimatePetals" };
            root = new GameObject("Acheron_UltimateDomainFx");
            root.SetActive(false);
            root.layer = layer;
            var random = new System.Random(unchecked(Environment.TickCount ^ player.GetInstanceID()));
            for (int i = 0; i < BurstCount + DriftCount; i++)
            {
                bool burst = i < BurstCount;
                var go = new GameObject(burst ? $"Burst_{i:D2}" : $"Drift_{i-BurstCount:D2}");
                go.layer = layer;
                go.transform.SetParent(root.transform, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = sprites[i % sprites.Count];
                r.sharedMaterial = material;
                r.sortingLayerID = top;
                r.sortingOrder = PetalOrder;
                r.enabled = false;
                petals.Add(new Petal
                {
                    Renderer = r, Burst = burst,
                    Start = burst ? BurstStart + Range(random, 0f, .16f) : DriftStart + Range(random, 0f, .55f),
                    Life = burst ? Range(random, .62f, .90f) : FadeEnd - DriftStart,
                    Angle = burst ? (i + Range(random, -.35f, .35f)) * (2f * Mathf.PI / BurstCount) : 0f,
                    Distance = Range(random, .28f, .66f),
                    Spin = Range(random, -220f, 220f), Rotation = Range(random, 0f, 360f),
                    Size = Range(random, .40f, .80f), Alpha = burst ? Range(random, .75f, .98f) : Range(random, .42f, .78f),
                    X = Range(random, .04f, .96f), Y = Range(random, .02f, .98f),
                    Speed = Range(random, .055f, .125f), Phase = Range(random, 0f, 2f * Mathf.PI)
                });
            }
            root.SetActive(true);
            Debug.Log($"{Log} Ready | Layer: {SortingLayer.IDToName(top)} ({PetalOrder}) | Sprites: {sprites.Count} | Burst: {BurstCount} | Drift: {DriftCount} | Center: {center}");
        }
        private static float Smooth(float a, float b, float value)
        {
            float t = Mathf.InverseLerp(a, b, value);
            return t * t * (3f - 2f * t);
        }
        internal void Render(float elapsed)
        {
            if (disposed || !root) return;
            if (!camera || Camera.main != camera || !camera.isActiveAndEnabled)
                throw new InvalidOperationException("Main Camera changed.");
            float aspect = Mathf.Max(.01f, camera.pixelWidth / (float)Mathf.Max(1, camera.pixelHeight));
            float globalFade = 1f - Smooth(FadeStart, FadeEnd, elapsed);
            int currentStage = elapsed < BurstStart ? 0 : elapsed < DriftStart ? 1 : elapsed < FadeStart ? 2 : elapsed < FadeEnd ? 3 : 4;
            if (stage != currentStage)
            {
                stage = currentStage;
                Debug.Log($"{Log} Phase | {(stage == 0 ? "Waiting" : stage == 1 ? "Burst" : stage == 2 ? "Drift" : stage == 3 ? "Fade" : "Hidden")} | Elapsed: {elapsed:F3}s");
            }
            foreach (var p in petals)
            {
                float age = elapsed - p.Start;
                var r = p.Renderer;
                if (!r) continue;
                if (age < 0f || globalFade <= .001f || (p.Burst && age >= p.Life))
                { r.enabled = false; continue; }
                float x, y, alpha, scale;
                if (p.Burst)
                {
                    float t = Mathf.Clamp01(age / p.Life);
                    float travel = p.Distance * (1f - (1f - t) * (1f - t));
                    x = center.x + Mathf.Cos(p.Angle) * travel / aspect;
                    y = center.y + Mathf.Sin(p.Angle) * travel;
                    alpha = Smooth(0f, .10f, t) * (1f - Smooth(.55f, 1f, t));
                    scale = p.Size * Mathf.Lerp(.65f, 1f, t);
                }
                else
                {
                    // Wrap outside screen; fade near the edge to avoid visible jumps.
                    x = Mathf.Repeat(p.X + age * p.Speed * .65f / aspect + .018f * Mathf.Sin(age * 2f + p.Phase) + .12f, 1.24f) - .12f;
                    y = Mathf.Repeat(p.Y - age * p.Speed + .12f, 1.24f) - .12f;
                    float edge = Mathf.Min(Mathf.Min(x, 1f - x), Mathf.Min(y, 1f - y));
                    alpha = Smooth(0f, .35f, age) * Smooth(-.04f, .05f, edge);
                    scale = p.Size;
                }
                alpha *= p.Alpha * globalFade;
                if (alpha <= .003f) { r.enabled = false; continue; }
                r.transform.position = camera.ViewportToWorldPoint(new Vector3(x, y, depth));
                r.transform.rotation = camera.transform.rotation * Quaternion.Euler(0f, 0f, p.Rotation + p.Spin * age);
                r.transform.localScale = new Vector3(scale, scale, 1f);
                r.color = new Color(1f, 1f, 1f, alpha);
                r.enabled = true;
                if (!p.Shown)
                {
                    p.Shown = true;
                    if (p.Burst) shownBurst++; else shownDrift++;
                }
            }
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (root) { root.SetActive(false); Object.Destroy(root); }
            foreach (var sprite in sprites) if (sprite) Object.Destroy(sprite);
            foreach (var tex in textures) if (tex) Object.Destroy(tex);
            if (material) Object.Destroy(material);
            Debug.Log($"{Log} Released | Burst shown: {shownBurst}/{BurstCount} | Drift shown: {shownDrift}/{DriftCount} | Objects released: {petals.Count}");
            petals.Clear(); sprites.Clear(); textures.Clear();
        }
    }
}
