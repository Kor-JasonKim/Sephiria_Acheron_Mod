using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    public static class AzusakaVisualSystem
    {
        private const string LogPrefix = "[AcheronMod][AzusakaVisual]";
        private const int Width = 4;
        private const int Height = 6;
        private const float PPU = 16f;

        private static string packageRoot;
        private static GameObject holder;
        private static Texture2D texture;
        private static Sprite sprite;

        public static UI_BuffStack StackPrefab { get; private set; }

        public static void Configure(string root)
        {
            packageRoot = root;
        }

        public static void Initialize()
        {
            if (StackPrefab != null)
                return;

            try
            {
                if (string.IsNullOrWhiteSpace(packageRoot))
                    throw new InvalidOperationException("Package root is not configured.");

                UI_BuffStack template = null;
                foreach (var debuff in Resources.LoadAll<CharacterDebuff>("Debuff"))
                {
                    if (debuff != null && debuff.ID == "ELECTRIC" &&
                        debuff.buffStackUIPrefab != null)
                    {
                        template = debuff.buffStackUIPrefab;
                        break;
                    }
                }

                if (template == null)
                    throw new InvalidOperationException("Electric stack UI template not found.");

                string path = Path.Combine(packageRoot, "assets", "hud", "azusaka_mark.png");
                if (!File.Exists(path))
                    throw new FileNotFoundException("Azusaka icon not found.", path);

                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
                    throw new InvalidDataException("Could not decode azusaka_mark.png.");
                if (texture.width != Width || texture.height != Height)
                    throw new InvalidDataException($"Expected {Width}x{Height}; got {texture.width}x{texture.height}.");

                texture.name = "AzusakaMark_Texture";
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                sprite = Sprite.Create(texture, new Rect(0, 0, Width, Height),
                    new Vector2(0.5f, 0.5f), PPU, 0, SpriteMeshType.FullRect);
                sprite.name = "AzusakaMark";
                Debug.Log($"{LogPrefix} Loaded: azusaka_mark.png | Size: {Width}x{Height} | PPU: {PPU} | Pivot: {sprite.pivot}");

                // The template is activeSelf, but inactive in the holder.
                // Instantiating it under an active UI parent enables the instance.
                holder = new GameObject("AzusakaStackTemplateHolder");
                holder.SetActive(false);
                Object.DontDestroyOnLoad(holder);
                var clone = Object.Instantiate(template.gameObject, holder.transform, false);
                clone.name = "BuffStackElement_Azusaka";
                clone.SetActive(true);

                var stack = clone.GetComponent<UI_BuffStack>();
                var iconTransform = clone.transform.Find("Image");
                var icon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
                if (stack == null || stack.stackText == null || icon == null)
                    throw new InvalidOperationException("Cloned stack UI is missing its image or text.");

                // Preserve the source layout, material and typography.
                icon.overrideSprite = null;
                icon.sprite = sprite;
                icon.color = Color.white;
                stack.stackText.color = new Color(1f, 0.38f, 0.49f, stack.stackText.color.a);
                StackPrefab = stack;
                Debug.Log($"{LogPrefix} Stack UI initialized: {clone.name} | Template: {template.name}");
            }
            catch (Exception exception)
            {
                Debug.LogError($"{LogPrefix} Initialization failed: {exception}");
                ReleaseAssets();
            }
        }

        // Invoke only for the custom Azusaka network prefab, before registration.
        public static void AssignTo(CharacterDebuff debuff)
        {
            if (debuff == null || StackPrefab == null)
            {
                Debug.LogWarning($"{LogPrefix} Stack UI unavailable; debuff logic left unchanged.");
                return;
            }
            debuff.buffStackUIPrefab = StackPrefab;
            Debug.Log($"{LogPrefix} Assigned stack UI to debuff: {debuff.ID}");
        }

        public static void Cleanup()
        {
            ReleaseAssets();
            packageRoot = null;
            Debug.Log($"{LogPrefix} Stack UI resources cleaned up.");
        }

        private static void ReleaseAssets()
        {
            StackPrefab = null;
            if (holder != null)
                Object.Destroy(holder);
            if (sprite != null)
                Object.Destroy(sprite);
            if (texture != null)
                Object.Destroy(texture);
            holder = null;
            sprite = null;
            texture = null;
        }
    }
}
