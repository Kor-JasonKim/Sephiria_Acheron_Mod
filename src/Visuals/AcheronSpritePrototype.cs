using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using SephiriaAcheronMod.Weapons;

using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    public static class AcheronSpritePrototype
    {
        private const string LogPrefix =
            "[AcheronMod][Visual]";

        private const int Width = 11;
        private const int Height = 35;
        private const float PPU = 16f;

        private static readonly Vector2 WeaponPivot =
            new Vector2(0.5f, 8f / 35f);

        private static readonly List<Object> ownedAssets =
            new List<Object>();

        private static WeaponEntity weaponEntity;
        private static Sprite originalIcon;
        private static Sprite customIcon;

        public static void Initialize()
        {
            if (weaponEntity != null)
                return;

            var weapon = WeaponDatabase.FindWeaponById(
                WeaponRegistry.AcheronId
            );

            var template = WeaponDatabase.FindWeaponById(
                WeaponRegistry.TemplateId
            );

            if (weapon == null ||
                template == null ||
                weapon.mainWeaponPrefab == null)
            {
                Debug.LogWarning(
                    $"{LogPrefix} Weapon prefab not found."
                );

                return;
            }

            var prefab = weapon.mainWeaponPrefab;

            // Never modify the original Issen prefab.
            if (prefab == template.mainWeaponPrefab)
            {
                Debug.LogError(
                    $"{LogPrefix} Prefab is not isolated."
                );

                return;
            }

            var katana =
                prefab.GetComponent<WeaponSimple_Katana>();

            if (katana == null)
                return;

            var mainAnimator = katana.katanaAnimator;
            var subAnimator = katana.scabbardAnimator;

            if (mainAnimator == null ||
                subAnimator == null ||
                mainAnimator.currentSet == null ||
                subAnimator.currentSet == null)
            {
                Debug.LogError(
                    $"{LogPrefix} Animation sets not found."
                );

                return;
            }

            // Replace sets before animator initialization.
            if (mainAnimator.IsReady || subAnimator.IsReady)
            {
                Debug.LogError(
                    $"{LogPrefix} Animator already initialized."
                );

                return;
            }

            // Create temporary custom textures.
            var combinedTexture = CreateTestTexture(false);
            var flashTexture = CreateTestTexture(true);

            var transparentTexture = Track(
                new Texture2D(
                    1, 1, TextureFormat.RGBA32, false
                )
            );

            transparentTexture.name =
                "Acheron_Transparent_Texture";

            transparentTexture.filterMode = FilterMode.Point;
            transparentTexture.wrapMode = TextureWrapMode.Clamp;

            transparentTexture.SetPixel(0, 0, Color.clear);
            transparentTexture.Apply();

            // Create sprites with the original weapon pivot.
            var combinedSprite = CreateSprite(
                combinedTexture,
                WeaponPivot,
                "Acheron_Prototype_Combined"
            );

            var flashSprite = CreateSprite(
                flashTexture,
                WeaponPivot,
                "Acheron_Prototype_Flash"
            );

            var transparentSprite = CreateSprite(
                transparentTexture,
                new Vector2(0.5f, 0.5f),
                "Acheron_Transparent"
            );

            customIcon = CreateSprite(
                combinedTexture,
                new Vector2(0.5f, 0.5f),
                "Acheron_Prototype_Icon"
            );

            // Map source sprites to custom sprites.
            Sprite ReplaceSprite(Sprite original)
            {
                if (original == null)
                    return null;

                switch (original.name)
                {
                    case "katana_Lightning_DarkCloud_0":
                    case "katana_Lightning_DarkCloud_1":
                        return combinedSprite;

                    case "katana_Lightning_DarkCloud_2":
                        return flashSprite;

                    case "katana_Lightning_DarkCloud_3":
                    case "TransUI":
                        return transparentSprite;

                    default:
                        return original;
                }
            }

            // Create independent animation sets.
            var mainSet = CloneAnimationSet(
                mainAnimator.currentSet,
                "Katana_Acheron_Prototype",
                ReplaceSprite
            );

            var subSet = CloneAnimationSet(
                subAnimator.currentSet,
                "KatanaScabbard_Acheron_Prototype",
                ReplaceSprite
            );

            mainAnimator.currentSet = mainSet;
            subAnimator.currentSet = subSet;

            // Also replace the initial prefab sprites.
            var renderers =
                prefab.GetComponentsInChildren<SpriteRenderer>(
                    true
                );

            foreach (var renderer in renderers)
            {
                var previous = renderer.sprite;
                var replacement = ReplaceSprite(previous);

                if (previous == replacement)
                    continue;

                renderer.sprite = replacement;

                Debug.Log(
                    $"{LogPrefix} Renderer replaced: " +
                    $"{renderer.name} | " +
                    $"{previous.name} -> {replacement.name}"
                );
            }

            weaponEntity = weapon;

            originalIcon = weapon.icon;
            weapon.icon = customIcon;

            Debug.Log(
                $"{LogPrefix} Main animation set: {mainSet.name}"
            );

            Debug.Log(
                $"{LogPrefix} Sub animation set: {subSet.name}"
            );

            Debug.Log(
                $"{LogPrefix} Prototype initialized."
            );
        }

        // ========================================
        // Independent animation set creation
        // ========================================

        private static AnimationSet CloneAnimationSet(
            AnimationSet source,
            string name,
            Func<Sprite, Sprite> replaceSprite)
        {
            var result = Track(
                ScriptableObject.CreateInstance<AnimationSet>()
            );

            result.name = name;

            foreach (var sourceState in source.sprites)
            {
                if (sourceState == null)
                    continue;

                var state =
                    (AnimationSet.StateInfo)sourceState.Clone();

                // Do not modify the source timeline.
                state.timeline =
                    new List<AnimationSet.StateInfo.SpriteKeyFrame>();

                foreach (var sourceFrame in sourceState.timeline)
                {
                    if (sourceFrame == null)
                        continue;

                    var frame =
                        new AnimationSet.StateInfo.SpriteKeyFrame
                        {
                            frameIdx = sourceFrame.frameIdx,

                            sprite = replaceSprite(
                                sourceFrame.sprite
                            )
                        };

                    state.timeline.Add(frame);

                    string spriteName = frame.sprite != null
                        ? frame.sprite.name
                        : "None";

                    Debug.Log(
                        $"{LogPrefix} Animation frame: " +
                        $"{name} | State: {state.state} | " +
                        $"Index: {frame.frameIdx} | " +
                        $"Sprite: {spriteName}"
                    );
                }

                result.sprites.Add(state);
            }

            return result;
        }

        // ========================================
        // Temporary pixel-art texture
        // ========================================

        private static Texture2D CreateTestTexture(bool flash)
        {
            var texture = Track(
                new Texture2D(
                    Width,
                    Height,
                    TextureFormat.RGBA32,
                    false
                )
            );

            texture.name = flash
                ? "Acheron_Prototype_Flash_Texture"
                : "Acheron_Prototype_Combined_Texture";

            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[Width * Height];

            var outline = new Color32(43, 34, 58, 255);
            var white = new Color32(229, 226, 240, 255);
            var purple = new Color32(108, 53, 159, 255);
            var silver = new Color32(159, 158, 176, 255);
            var red = new Color32(193, 37, 75, 255);

            void Paint(int x, int y, Color32 color)
            {
                pixels[y * Width + x] = flash
                    ? new Color32(255, 255, 255, 255)
                    : color;
            }

            // Handle.
            for (int y = 1; y <= 8; y++)
            {
                Paint(4, y, outline);
                Paint(5, y, y % 2 == 0 ? red : silver);
                Paint(6, y, outline);
            }

            // Guard.
            for (int x = 2; x <= 8; x++)
            {
                Paint(x, 9, silver);
                Paint(x, 10, outline);
            }

            Paint(5, 9, red);

            // White and purple scabbard.
            for (int y = 11; y <= 32; y++)
            {
                int centerX = y >= 27 ? 4 : 5;

                Paint(centerX - 2, y, outline);
                Paint(centerX - 1, y, white);

                Paint(
                    centerX,
                    y,
                    y >= 19 && y <= 22
                        ? purple
                        : white
                );

                Paint(centerX + 1, y, purple);
                Paint(centerX + 2, y, outline);
            }

            // Scabbard tip.
            Paint(3, 33, outline);
            Paint(4, 33, silver);
            Paint(5, 33, outline);
            Paint(4, 34, outline);

            texture.SetPixels32(pixels);
            texture.Apply();

            return texture;
        }

        private static Sprite CreateSprite(
            Texture2D texture,
            Vector2 pivot,
            string name)
        {
            var sprite = Track(
                Sprite.Create(
                    texture,
                    new Rect(
                        0, 0,
                        texture.width,
                        texture.height
                    ),
                    pivot,
                    PPU,
                    0,
                    SpriteMeshType.FullRect
                )
            );

            sprite.name = name;

            return sprite;
        }

        private static T Track<T>(T asset)
            where T : Object
        {
            ownedAssets.Add(asset);
            return asset;
        }

        // ========================================
        // Cleanup
        // ========================================

        public static void Cleanup()
        {
            if (weaponEntity != null &&
                weaponEntity.icon == customIcon)
            {
                weaponEntity.icon = originalIcon;
            }

            // Remove only our animation sets from the cache.
            var cacheField = AccessTools.Field(
                typeof(AnimatorManager),
                "bakedKeyFrames"
            );

            var cache = cacheField?.GetValue(null)
                as Dictionary<AnimationSet, KeyFrameData>;

            foreach (var asset in ownedAssets)
            {
                if (asset is AnimationSet animationSet)
                {
                    cache?.Remove(animationSet);
                }
            }

            for (int i = ownedAssets.Count - 1; i >= 0; i--)
            {
                if (ownedAssets[i] != null)
                {
                    Object.Destroy(ownedAssets[i]);
                }
            }

            ownedAssets.Clear();

            weaponEntity = null;
            originalIcon = null;
            customIcon = null;

            Debug.Log(
                $"{LogPrefix} Prototype resources cleaned up."
            );
        }
    }
}