using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    public static class AcheronHUDSystem
    {
        public const string HudEntityId = "ACHERON_DREAMFRAGMENT";
        public const string HudInstanceId = "AcheronDreamFragment";

        private const string TemplateId = "KATANAELECTRICCHARGE";
        private const string HarmonyId = "kor-jasonkim.acheron-weapon.hud";
        private const string LogPrefix = "[AcheronMod][HUD]";
        private const string NameKey = "AcheronMod_DreamFragment_Name";
        private const string DescriptionKey = "AcheronMod_DreamFragment_FlavorText";
        private const int MaxFragments = 9;
        private const int SpriteSize = 14;
        private const float PPU = 16f;

        private static readonly Color NormalColor = new Color32(164, 112, 218, 255);
        private static readonly Color ReadyColor = new Color32(239, 58, 91, 255);
        private static readonly List<Object> ownedAssets = new List<Object>();

        private static string packageRoot;
        private static GameObject holder;
        private static EffectHUDEntity customEntity;
        private static Sprite normalSprite;
        private static Sprite readySprite;
        private static Sprite flashSprite;
        private static Harmony harmony;

        public static void Configure(string root)
        {
            packageRoot = root;
        }

        public static void RegisterLocalization(HorayModLocalizationContext context)
        {
            context.AddText("ko-KR", NameKey, "꿈 조각");
            context.AddText("en-US", NameKey, "Slashed Dream");
            context.AddText("ko-KR", DescriptionKey,
                "꿈 조각이 9개 모이면 궁극기를 사용할 수 있습니다. 궁극기 사용 시 모든 꿈 조각을 소모합니다.");
            context.AddText("en-US", DescriptionKey,
                "Collect 9 Slashed Dream stacks to use the Ultimate. Using the Ultimate consumes all stacks.");
        }

        public static void Initialize()
        {
            if (customEntity != null)
                return;

            try
            {
                var template = EffectHUDDatabase.FindHUDById(TemplateId);
                if (template == null || template.hudPrefab == null)
                    throw new InvalidOperationException("Electric charge HUD template not found.");
                if (EffectHUDDatabase.FindHUDById(HudEntityId) != null)
                    throw new InvalidOperationException("Custom HUD ID is already in use.");
                if (string.IsNullOrWhiteSpace(packageRoot))
                    throw new InvalidOperationException("Package root is not configured.");

                string directory = Path.Combine(packageRoot, "assets", "hud");
                Debug.Log($"{LogPrefix} Asset directory: {directory}");
                normalSprite = LoadSprite(directory, "dream_fragment_normal.png");
                readySprite = LoadSprite(directory, "dream_fragment_ready.png");
                flashSprite = LoadSprite(directory, "dream_fragment_flash.png");

                // Keep the template inactive, but its child prefab activeSelf = true.
                // UI_PlayerEffectHUD will instantiate the child as a new root.
                holder = new GameObject("AcheronHUDTemplateHolder");
                holder.SetActive(false);
                Object.DontDestroyOnLoad(holder);
                var prefab = Object.Instantiate(template.hudPrefab, holder.transform, false);
                prefab.name = "EffectHUD_AcheronDreamFragment";
                prefab.SetActive(true);

                var hud = prefab.GetComponent<UI_EffectHUD_Stack>();
                var frame = prefab.GetComponent<Image>();
                var iconTransform = prefab.transform.Find("Icon");
                var icon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;

                if (hud == null || frame == null || icon == null ||
                    hud.stackText == null || hud.whiteOverlayImage == null || hud.fillImage == null)
                    throw new InvalidOperationException("Unexpected HUD prefab hierarchy.");

                if (hud.fillImage.gameObject == prefab || hud.fillImage == icon ||
                    hud.fillImage == hud.whiteOverlayImage)
                    throw new InvalidOperationException("Unexpected fill image reference.");

                frame.color = NormalColor;
                SetImageSprite(icon, normalSprite);
                icon.color = Color.white;
                SetImageSprite(hud.whiteOverlayImage, flashSprite);
                hud.whiteOverlayImage.color = new Color(1f, 1f, 1f, 0f);
                hud.fillImage.fillAmount = 0f;
                hud.fillImage.gameObject.SetActive(false);
                hud.stackText.text = "";
                hud.stackText.color = Color.white;
                hud.effectType = UI_EffectHUD_Basic.EEffectType.Boon;
                hud.firstSibling = true;
                hud.autoPopupTooltip = false;
                hud.effectName = new LocalizedString(NameKey);
                hud.effectFlavorText = new LocalizedString(DescriptionKey);

                var entity = Track(ScriptableObject.CreateInstance<EffectHUDEntity>());
                entity.name = "AcheronDreamFragment";
                entity.id = HudEntityId;
                entity.hudPrefab = prefab;

                // Only intercept our own ID. Leave the game's database untouched.
                harmony = new Harmony(HarmonyId);
                var lookup = AccessTools.Method(typeof(EffectHUDDatabase),
                    nameof(EffectHUDDatabase.FindHUDById), new[] { typeof(string) });
                var setValue = AccessTools.Method(typeof(UI_EffectHUD_Stack),
                    nameof(UI_EffectHUD_Stack.SetValue), new[] { typeof(string) });
                if (lookup == null || setValue == null)
                    throw new MissingMethodException("HUD patch target not found.");

                harmony.Patch(lookup, prefix: new HarmonyMethod(typeof(AcheronHUDSystem),
                    nameof(FindHUDPrefix)));
                harmony.Patch(setValue, postfix: new HarmonyMethod(typeof(AcheronHUDSystem),
                    nameof(SetValuePostfix)));
                customEntity = entity;

                if (EffectHUDDatabase.FindHUDById(HudEntityId) != customEntity)
                    throw new InvalidOperationException("Custom HUD lookup verification failed.");

                Debug.Log($"{LogPrefix} Registered: {HudEntityId} | Prefab: {prefab.name}");
                Debug.Log($"{LogPrefix} Dream fragment HUD initialized.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"{LogPrefix} Initialization failed: {exception}");
                ReleaseResources();
            }
        }

        private static bool FindHUDPrefix(string __0, ref EffectHUDEntity __result)
        {
            if (customEntity == null || !string.Equals(__0, HudEntityId,
                    StringComparison.OrdinalIgnoreCase))
                return true;

            __result = customEntity;
            return false;
        }

        private static void SetValuePostfix(UI_EffectHUD_Stack __instance, string __0)
        {
            if (customEntity == null || __instance == null ||
                __instance.gameObject.name != HudInstanceId)
                return;

            var iconTransform = __instance.transform.Find("Icon");
            var icon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
            var frame = __instance.GetComponent<Image>();
            if (icon == null || frame == null || !IsCustomIcon(icon))
                return;

            // The original SetValue has already updated the number.
            // Only update visuals, never the actual combat resource.
            if (!int.TryParse(__0, out int count) || count < 1 || count > MaxFragments)
                return;

            bool ready = count == MaxFragments;
            bool wasReady = icon.sprite == readySprite;
            SetImageSprite(icon, ready ? readySprite : normalSprite);
            frame.color = ready ? ReadyColor : NormalColor;

            if (ready && !wasReady)
                __instance.ResetAlpha();

            Debug.Log($"{LogPrefix} Dream fragments: {count}/{MaxFragments} | Ready: {ready}");
        }

        private static bool IsCustomIcon(Image icon)
        {
            return icon != null && (icon.sprite == normalSprite || icon.sprite == readySprite);
        }

        private static void SetImageSprite(Image image, Sprite sprite)
        {
            image.overrideSprite = null;
            image.sprite = sprite;
        }

        private static Sprite LoadSprite(string directory, string fileName)
        {
            string path = Path.Combine(directory, fileName);
            if (!File.Exists(path))
                throw new FileNotFoundException("Missing HUD sprite.", path);

            var texture = Track(new Texture2D(2, 2, TextureFormat.RGBA32, false));
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
                throw new InvalidDataException($"Could not decode PNG: {path}");
            if (texture.width != SpriteSize || texture.height != SpriteSize)
                throw new InvalidDataException($"Expected {SpriteSize}x{SpriteSize}: {path}");

            string name = Path.GetFileNameWithoutExtension(fileName);
            texture.name = name + "_Texture";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var sprite = Track(Sprite.Create(texture,
                new Rect(0, 0, SpriteSize, SpriteSize), new Vector2(0.5f, 0.5f),
                PPU, 0, SpriteMeshType.FullRect));
            sprite.name = name;
            Debug.Log($"{LogPrefix} Loaded: {fileName} | Size: {SpriteSize}x{SpriteSize} | " +
                      $"PPU: {sprite.pixelsPerUnit} | Pivot: {sprite.pivot}");
            return sprite;
        }

        private static T Track<T>(T asset) where T : Object
        {
            ownedAssets.Add(asset);
            return asset;
        }

        public static void Cleanup()
        {
            ReleaseResources();
            packageRoot = null;
            Debug.Log($"{LogPrefix} Dream fragment HUD cleaned up.");
        }

        private static void ReleaseResources()
        {
            // Normally DreamFragmentSystem removes its HUD first. Also clean up
            // surviving client-side instances before destroying their sprites.
            if (customEntity != null)
            {
                try
                {
                    var field = AccessTools.Field(typeof(UI_PlayerEffectHUD), "instantiatedHUDs");
                    var destroy = AccessTools.Method(typeof(UI_PlayerEffectHUD), "OnEffectHUDDestroyed",
                        new[] { typeof(string) });
                    if (field != null && destroy != null)
                    {
                        foreach (var ui in Resources.FindObjectsOfTypeAll<UI_PlayerEffectHUD>())
                        {
                            var items = field.GetValue(ui) as Dictionary<string, UI_EffectHUD_Basic>;
                            if (items == null || !items.TryGetValue(HudInstanceId, out var hud) || hud == null)
                                continue;
                            var t = hud.transform.Find("Icon");
                            if (t != null && IsCustomIcon(t.GetComponent<Image>()))
                            {
                                hud.gameObject.SetActive(false);
                                destroy.Invoke(ui, new object[] { HudInstanceId });
                            }
                        }
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"{LogPrefix} Live HUD cleanup failed: {exception}");
                }
            }

            try
            {
                if (harmony != null)
                {
                    var lookup = AccessTools.Method(typeof(EffectHUDDatabase),
                        nameof(EffectHUDDatabase.FindHUDById), new[] { typeof(string) });
                    var setValue = AccessTools.Method(typeof(UI_EffectHUD_Stack),
                        nameof(UI_EffectHUD_Stack.SetValue), new[] { typeof(string) });
                    if (lookup != null)
                        harmony.Unpatch(lookup, HarmonyPatchType.Prefix, HarmonyId);
                    if (setValue != null)
                        harmony.Unpatch(setValue, HarmonyPatchType.Postfix, HarmonyId);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{LogPrefix} Patch cleanup failed: {exception}");
            }

            harmony = null;
            customEntity = null;
            if (holder != null)
                Object.Destroy(holder);
            holder = null;
            for (int i = ownedAssets.Count - 1; i >= 0; i--)
            {
                if (ownedAssets[i] != null)
                    Object.Destroy(ownedAssets[i]);
            }
            ownedAssets.Clear();
            normalSprite = null;
            readySprite = null;
            flashSprite = null;
        }
    }
}
