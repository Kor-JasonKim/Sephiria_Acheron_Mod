using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using SephiriaAcheronMod.Combat;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    // Client-side sprites only. Never spawns a projectile or changes combat state.
    public static class AcheronFinalComboFxSystem
    {
        internal const string LogPrefix = "[AcheronMod][FinalComboFx]";
        internal const float FPS = 20f;
        private const float PPU = 16f;
        private const float RuptureScale = 0.90f;
        private const float TrailHeight = 0.35f;
        private const float TrailWidthScale = 0.75f;
        private const float TrailVisibleLength = 60f / PPU;
        private static string packageRoot;
        private static Sprite[][] mainFrames;
        private static Sprite[] trailFrames;
        private static Material material;
        private static bool ready;
        private static readonly List<Object> assets = new List<Object>();
        private static readonly HashSet<GameObject> live = new HashSet<GameObject>();

        public static void Configure(string root) => packageRoot = root;

        public static void Initialize()
        {
            if (ready) return;
            try
            {
                if (string.IsNullOrWhiteSpace(packageRoot))
                    throw new InvalidOperationException("Package root is not configured.");
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (!shader) shader = Shader.Find("Sprites/Default");
                if (!shader) throw new InvalidOperationException("Sprite shader unavailable.");
                material = Track(new Material(shader) { name = "Acheron_FinalComboFx_Material" });
                mainFrames = new[] {
                    LoadFrames("rupture", "acheron_rupture", 10, 80, 80),
                    LoadFrames("blackhole", "acheron_blackhole", 10, 32, 32),
                    LoadFrames("lightning", "acheron_lightning", 10, 80, 80),
                    LoadFrames("shards", "acheron_shards", 10, 80, 80)
                };
                trailFrames = LoadFrames("trails", "acheron_trail", 4, 64, 16);
                ready = true;
                Debug.Log($"{LogPrefix} Initialized | Layers: 4 | Main: 40 frames | Trails: 4 frames | FPS: {FPS:F0}");
            }
            catch (Exception ex)
            {
                ReleaseResources();
                Debug.LogWarning($"{LogPrefix} Initialize failed: {ex}");
            }
        }

        private static T Track<T>(T item) where T : Object
        {
            assets.Add(item);
            return item;
        }

        private static Sprite[] LoadFrames(string folder, string prefix, int count, int width, int height)
        {
            string directory = Path.Combine(packageRoot, "assets", "fx", "final_combo", folder);
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string name = $"{prefix}_{i:D2}";
                string path = Path.Combine(directory, name + ".png");
                var texture = Track(new Texture2D(2, 2, TextureFormat.RGBA32, false));
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false) ||
                    texture.width != width || texture.height != height)
                    throw new InvalidDataException("Invalid VFX frame: " + path);
                texture.name = name;
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                var sprite = Track(Sprite.Create(texture, new Rect(0f, 0f, width, height),
                    new Vector2(0.5f, 0.5f), PPU, 0, SpriteMeshType.FullRect));
                sprite.name = name;
                frames[i] = sprite;
            }
            Debug.Log($"{LogPrefix} Loaded | {folder} | Frames: {count} | Size: {width} x {height}");
            return frames;
        }

        internal static void PlayRupture(AcheronFinalComboRangeSystem.Geometry geometry)
        {
            if (!ready) return;
            try
            {
                float angle = Mathf.Atan2(geometry.Forward.y, geometry.Forward.x) * Mathf.Rad2Deg;
                float scale = RuptureScale * geometry.Scale;
                Play("Rupture", geometry.Center, angle, new Vector3(scale, scale, 1f), mainFrames, 1);
                Debug.Log($"{LogPrefix} Rupture | Center: {geometry.Center} | Direction: {geometry.Forward} | RangeScale: {geometry.Scale:F2} | VisualScale: {scale:F3} | Duration: 0.500s");
            }
            catch (Exception ex) { Debug.LogWarning($"{LogPrefix} Rupture failed: {ex}"); }
        }

        internal static void PlayTrail(Vector3 from, Vector3 to, float rangeScale)
        {
            if (!ready) return;
            try
            {
                Vector2 delta = (Vector2)(to - from);
                float length = delta.magnitude;
                if (length < 0.01f) return;
                float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                Vector3 center = (from + to) * 0.5f + new Vector3(0f, TrailHeight, 0f);
                Play("Trail", center, angle,
                    new Vector3(length / TrailVisibleLength, TrailWidthScale * rangeScale, 1f),
                    new[] { trailFrames }, 0);
                Debug.Log($"{LogPrefix} Trail | From: {from} | To: {to} | Length: {length:F2} | RangeScale: {rangeScale:F2}");
            }
            catch (Exception ex) { Debug.LogWarning($"{LogPrefix} Trail failed: {ex}"); }
        }

        private static void Play(string label, Vector3 center, float angle, Vector3 scale,
            Sprite[][] frames, int groupOrder)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("Acheron_FinalCombo_" + label);
                root.SetActive(false);
                root.transform.position = center;
                root.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                root.transform.localScale = scale;
                var group = root.AddComponent<SortingGroup>();
                group.sortingLayerID = SortingLayer.NameToID("FX");
                group.sortingOrder = groupOrder;
                var renderers = new SpriteRenderer[frames.Length];
                for (int i = 0; i < frames.Length; i++)
                {
                    var child = new GameObject(label + "_Layer_" + i);
                    child.transform.SetParent(root.transform, false);
                    var renderer = child.AddComponent<SpriteRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.sortingLayerID = group.sortingLayerID;
                    renderer.sortingOrder = i;
                    renderer.sprite = frames[i][0];
                    renderers[i] = renderer;
                }
                var driver = root.AddComponent<AcheronFinalComboFxDriver>();
                driver.Begin(label, renderers, frames);
                live.Add(root);
                root.SetActive(true);
            }
            catch
            {
                if (root)
                {
                    live.Remove(root);
                    root.SetActive(false);
                    Object.Destroy(root);
                }
                throw;
            }
        }

        internal static void Forget(GameObject root) => live.Remove(root);

        private static void ReleaseResources()
        {
            ready = false;
            foreach (var root in new List<GameObject>(live))
            {
                if (!root) continue;
                root.SetActive(false);
                Object.Destroy(root);
            }
            live.Clear();
            mainFrames = null;
            trailFrames = null;
            material = null;
            for (int i = assets.Count - 1; i >= 0; i--)
                if (assets[i]) Object.Destroy(assets[i]);
            assets.Clear();
        }

        public static void Cleanup()
        {
            ReleaseResources();
            packageRoot = null;
        }
    }

    // Separate scene object, so the hit VFX can finish after attack recovery.
    public sealed class AcheronFinalComboFxDriver : MonoBehaviour
    {
        private string label;
        private SpriteRenderer[] renderers;
        private Sprite[][] frames;
        private float startedAt;
        private int currentFrame;
        private bool playing;

        internal void Begin(string name, SpriteRenderer[] targets, Sprite[][] animation)
        {
            label = name;
            renderers = targets;
            frames = animation;
            startedAt = Time.time;
            currentFrame = 0;
            playing = true;
        }

        private void Update()
        {
            if (!playing) return;
            try
            {
                int frame = Mathf.FloorToInt((Time.time - startedAt) * AcheronFinalComboFxSystem.FPS);
                if (frame >= frames[0].Length)
                {
                    Finish();
                    return;
                }
                if (frame == currentFrame) return;
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i]) renderers[i].sprite = frames[i][frame];
                currentFrame = frame;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{AcheronFinalComboFxSystem.LogPrefix} Playback failed: {ex}");
                Finish();
            }
        }

        private void Finish()
        {
            playing = false;
            gameObject.SetActive(false);
            Debug.Log($"{AcheronFinalComboFxSystem.LogPrefix} Finished | {label} | Elapsed: {Time.time - startedAt:F3}s");
            Object.Destroy(gameObject);
        }

        private void OnDestroy() => AcheronFinalComboFxSystem.Forget(gameObject);
    }
}
