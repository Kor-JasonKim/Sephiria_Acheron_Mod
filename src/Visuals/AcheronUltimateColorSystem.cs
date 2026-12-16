using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    // Draw a radial color conversion over the captured lower sorting layers.
    // The cinematic character (32767) and afterimages (32766) draw above it.
    // No timeScale, gameplay, camera volume or original materials are changed.
    internal sealed class AcheronUltimateColorSystem : IDisposable
    {
        private const string Log = "[AcheronMod][UltimateColor]";
        internal const float WaveStart = 0.35f;
        internal const float WaveEnd = 0.85f;
        // Screen-only prototype: the existing fourth gameplay hit remains at 3.00s.
        // The integration pass will align the actual hit and sprite burst to ImpactAt.
        internal const float ImpactAt = 3.40f;
        internal const float FadeOutStart = 3.65f; // Shared with existing petals.
        internal const float FadeOutEnd = 4.25f;
        private const float FlashPeak = 3.44f;
        private const float FlashEnd = 3.62f;
        private const float BurstEnd = 3.92f;
        private const float Feather = 0.012f;
        private const float RingWidth = 0.009f;
        private const int OverlayOrder = 32765;
        private const string BundleName = "acheron_ultimate_wave.bundle";
        private const string ShaderAsset = "acheron_wave_shader";
        private static string packageRoot;
        private Camera camera;
        private GameObject root;
        private SpriteRenderer overlay;
        private Sprite quad;
        private Material material;
        private Object bundle;
        private object rendererData;
        private FieldInfo useCaptureField, boundField;
        private bool previousUse, changedUse, changedBound, subscribed, visible, disposed;
        private int previousBound, appliedBound, phase = -1;
        private float actorDepth;
        private Vector2 waveCenter;
        private static readonly BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        internal static void Configure(string rootPath) => packageRoot = rootPath;

        internal static AcheronUltimateColorSystem TryCreate(PlayerAvatar player, Vector3 waveOrigin)
        {
            var result = new AcheronUltimateColorSystem();
            try { result.Begin(player, waveOrigin); return result; }
            catch (Exception ex)
            {
                result.Dispose();
                Debug.LogWarning($"{Log} Radial setup failed; normal colors retained: {ex}");
                return null;
            }
        }

        private static FieldInfo Field(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Members | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        private static object GetRendererData(Camera cam)
        {
            Component data = null;
            foreach (var c in cam.GetComponents<Component>())
                if (c && c.GetType().FullName == "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData") { data = c; break; }
            if (!data) throw new InvalidOperationException("URP camera data unavailable.");
            var property = data.GetType().GetProperty("scriptableRenderer", Members);
            var renderer = property?.GetValue(data, null);
            if (renderer == null) throw new InvalidOperationException("URP renderer unavailable.");
            for (var t = renderer.GetType(); t != null; t = t.BaseType)
            foreach (var field in t.GetFields(Members | BindingFlags.DeclaredOnly))
            {
                if (field.FieldType.Name != "Renderer2DData") continue;
                var value = field.GetValue(renderer);
                if (value != null) return value;
            }
            throw new InvalidOperationException($"Cannot locate Renderer2DData in {renderer.GetType().FullName}.");
        }

        private Shader LoadShader()
        {
            if (string.IsNullOrEmpty(packageRoot)) throw new InvalidOperationException("Configure(Context.PackageRoot) missing.");
            string path = Path.Combine(packageRoot, "assets", "fx", "ultimate", BundleName);
            if (!File.Exists(path)) throw new FileNotFoundException("Build/deploy the wave shader AssetBundle first.", path);
            // Reflection avoids a new compile-time reference to AssetBundleModule.
            var t = Type.GetType("UnityEngine.AssetBundle, UnityEngine.AssetBundleModule", false);
            if (t == null) throw new TypeLoadException("UnityEngine.AssetBundleModule");
            var load = t.GetMethod("LoadFromFile", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            if (load == null) throw new MissingMethodException(t.FullName, "LoadFromFile");
            bundle = load.Invoke(null, new object[] { path }) as Object;
            if (!bundle) throw new InvalidOperationException("AssetBundle load failed. Check Unity version and Windows build target.");
            var getAsset = t.GetMethod("LoadAsset", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string), typeof(Type) }, null);
            if (getAsset == null) throw new MissingMethodException(t.FullName, "LoadAsset(string, Type)");
            var shader = getAsset.Invoke(bundle, new object[] { ShaderAsset, typeof(Shader) }) as Shader;
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Radial shader missing or unsupported.");
            return shader;
        }

        private void Begin(PlayerAvatar player, Vector3 waveOrigin)
        {
            camera = Camera.main;
            if (!camera || !camera.isActiveAndEnabled || !player) throw new InvalidOperationException("Main Camera/player unavailable.");
            var layers = SortingLayer.layers;
            Array.Sort(layers, (a, b) => a.value.CompareTo(b.value));
            if (layers.Length < 2) throw new InvalidOperationException("At least two sorting layers required.");
            var top = layers[layers.Length - 1];
            var captureLayer = layers[layers.Length - 2];
            rendererData = GetRendererData(camera);
            var type = rendererData.GetType();
            useCaptureField = Field(type, "m_UseCameraSortingLayersTexture") ?? Field(type, "m_UseCameraSortingLayerTexture");
            boundField = Field(type, "m_CameraSortingLayersTextureBound") ?? Field(type, "m_CameraSortingLayerTextureBound");
            if (useCaptureField == null || boundField == null || useCaptureField.FieldType != typeof(bool) || boundField.FieldType != typeof(int))
                throw new MissingFieldException(type.FullName, "CameraSortingLayerTexture fields");
            previousUse = (bool)useCaptureField.GetValue(rendererData);
            previousBound = (int)boundField.GetValue(rendererData);
            appliedBound = captureLayer.id;
            Debug.Log($"{Log} Renderer | Unity: {Application.unityVersion} | Data: {type.FullName} | Capture: {previousUse} | Bound: {SortingLayer.IDToName(previousBound)} ({previousBound}) | Requested: {captureLayer.name} | Overlay: {top.name}");
            var shader = LoadShader();
            material = new Material(shader) { name = "Acheron_UltimateWave_Material" };
            if (!material.HasProperty("_Shatter") || !material.HasProperty("_Impact")
                || !material.HasProperty("_Burst") || !material.HasProperty("_FractureCenter"))
                throw new InvalidOperationException("Old wave bundle detected. Rebuild with the phase 9 shader before deployment.");
            // Temporarily capture the world immediately BEFORE the top sorting layer.
            // Existing game effects sampling the original boundary may be affected during the ultimate.
            if (previousBound != appliedBound)
            {
                boundField.SetValue(rendererData, appliedBound);
                changedBound = true;
            }
            if (!previousUse)
            {
                useCaptureField.SetValue(rendererData, true);
                changedUse = true;
            }
            var actor = player.TopdownActor;
            var body = actor ? actor.bodyRenderer : null;
            int unityLayer = body ? body.gameObject.layer : player.gameObject.layer;
            if ((camera.cullingMask & (1 << unityLayer)) == 0) throw new InvalidOperationException("Actor render layer not visible to Main Camera.");
            var centerViewport = camera.WorldToViewportPoint(waveOrigin);
            waveCenter = new Vector2(Mathf.Clamp01(centerViewport.x), Mathf.Clamp01(centerViewport.y));
            actorDepth = camera.WorldToViewportPoint(player.transform.position).z;
            if (actorDepth <= camera.nearClipPlane || actorDepth >= camera.farClipPlane)
                throw new InvalidOperationException("Actor outside camera depth range.");
            root = new GameObject("Acheron_UltimateRadialWave");
            root.SetActive(false);
            root.layer = unityLayer;
            var white = Texture2D.whiteTexture;
            quad = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(.5f, .5f), 1f, 0, SpriteMeshType.FullRect);
            overlay = root.AddComponent<SpriteRenderer>();
            overlay.sprite = quad;
            overlay.sharedMaterial = material;
            overlay.sortingLayerID = top.id;
            overlay.sortingOrder = OverlayOrder;
            overlay.enabled = false;
            root.SetActive(true);
            FitCamera();
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            subscribed = true;
            Debug.Log($"{Log} Ready | Mode: RadialCapture | Camera: {camera.name} | Capture: {captureLayer.name} | Overlay: {top.name} ({OverlayOrder}) | Center: {waveCenter} | Wave: {WaveStart:F2}-{WaveEnd:F2}s | Shatter: {ImpactAt:F2}-{FadeOutEnd:F2}s");
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera renderingCamera)
        {
            if (overlay) overlay.enabled = visible && !disposed && renderingCamera == camera;
        }

        private void FitCamera()
        {
            Vector3 c = camera.ViewportToWorldPoint(new Vector3(.5f, .5f, actorDepth));
            Vector3 l = camera.ViewportToWorldPoint(new Vector3(0f, .5f, actorDepth));
            Vector3 r = camera.ViewportToWorldPoint(new Vector3(1f, .5f, actorDepth));
            Vector3 b = camera.ViewportToWorldPoint(new Vector3(.5f, 0f, actorDepth));
            Vector3 t = camera.ViewportToWorldPoint(new Vector3(.5f, 1f, actorDepth));
            root.transform.SetPositionAndRotation(c, camera.transform.rotation);
            root.transform.localScale = new Vector3(Vector3.Distance(l, r) / quad.bounds.size.x * 1.002f,
                Vector3.Distance(b, t) / quad.bounds.size.y * 1.002f, 1f);
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.InverseLerp(from, to, value);
            return t * t * (3f - 2f * t);
        }

        internal void Render(float elapsed)
        {
            if (disposed || !root || !overlay || !material) return;
            if (!camera || Camera.main != camera || !camera.isActiveAndEnabled) throw new InvalidOperationException("Main Camera changed.");
            int stage = elapsed < WaveStart ? 0 : elapsed < WaveEnd ? 1 : elapsed < ImpactAt ? 2 : elapsed < FadeOutEnd ? 3 : 4;
            // Actor has reached (0.5, 0.5) at 0.22s and remains there until 0.65s.
            // Freeze the origin in viewport coordinates instead of following subsequent slashes.
            float aspect = camera.pixelWidth / (float)Mathf.Max(1, camera.pixelHeight);
            float dx = Mathf.Max(waveCenter.x, 1f - waveCenter.x) * aspect;
            float dy = Mathf.Max(waveCenter.y, 1f - waveCenter.y);
            float maxRadius = Mathf.Sqrt(dx * dx + dy * dy) + Feather + RingWidth * 3f;
            float progress = Mathf.InverseLerp(WaveStart, WaveEnd, elapsed);
            float radius = maxRadius * progress;
            // Keep grayscale until the individual faces disappear, rather than fading
            // the entire screen simultaneously. The underlying game is always in color.
            float shatter = Smooth(ImpactAt, FadeOutEnd, elapsed);
            float impact = Smooth(ImpactAt, FlashPeak, elapsed) * (1f - Smooth(FlashPeak, FlashEnd, elapsed));
            float burst = Smooth(ImpactAt, FlashPeak, elapsed) * (1f - Smooth(FlashPeak, BurstEnd, elapsed));
            float strength = stage == 0 || stage == 4 ? 0f : 1f;
            float ring = stage == 1 ? Mathf.Min(1f, progress * 16f) * (1f - Smooth(.85f, 1f, progress)) : 0f;
            visible = stage != 0 && stage != 4 && strength > 0f;
            material.SetVector("_WaveCenter", new Vector4(waveCenter.x, waveCenter.y, 0f, 0f));
            material.SetFloat("_Aspect", aspect);
            material.SetFloat("_Radius", radius);
            material.SetFloat("_Feather", Feather);
            material.SetFloat("_RingWidth", RingWidth);
            material.SetFloat("_Strength", strength);
            material.SetFloat("_RingStrength", ring);
            material.SetVector("_FractureCenter", new Vector4(waveCenter.x, waveCenter.y, 0f, 0f));
            material.SetFloat("_Shatter", shatter);
            material.SetFloat("_Impact", impact);
            material.SetFloat("_Burst", burst);
            if (visible) FitCamera();
            if (!visible) overlay.enabled = false;
            if (stage != phase)
            {
                phase = stage;
                Debug.Log($"{Log} Phase | {(stage == 0 ? "Normal" : stage == 1 ? "Wave expanding" : stage == 2 ? "World converted" : stage == 3 ? "Shattering / revealing colors" : "Normal restored")} | Elapsed: {elapsed:F3}s | Radius: {radius:F3} | Strength: {strength:F3} | Shatter: {shatter:F3} | Impact: {impact:F3}");
            }
        }

        private static void ReleaseStep(Action action)
        {
            try { action(); }
            catch (Exception ex) { Debug.LogWarning($"{Log} Cleanup step failed: {ex}"); }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            visible = false;
            if (subscribed) RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            ReleaseStep(() => { if (root) root.SetActive(false); });
            ReleaseStep(() => { if (rendererData != null && changedBound && (int)boundField.GetValue(rendererData) == appliedBound) boundField.SetValue(rendererData, previousBound); });
            ReleaseStep(() => { if (rendererData != null && changedUse && (bool)useCaptureField.GetValue(rendererData)) useCaptureField.SetValue(rendererData, previousUse); });
            ReleaseStep(() => { if (root) Object.Destroy(root); });
            ReleaseStep(() => { if (quad) Object.Destroy(quad); });
            ReleaseStep(() => { if (material) Object.Destroy(material); });
            ReleaseStep(() => { if (bundle) bundle.GetType().GetMethod("Unload", new[] { typeof(bool) })?.Invoke(bundle, new object[] { true }); });
            Debug.Log($"{Log} Released | Radial overlay removed | Capture settings restored if changed");
        }
    }
}
