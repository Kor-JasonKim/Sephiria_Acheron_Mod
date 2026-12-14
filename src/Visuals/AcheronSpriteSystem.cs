using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;
using SephiriaAcheronMod.Weapons;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    public static class AcheronSpriteSystem
    {
        private const string LogPrefix = "[AcheronMod][Visual]";
        private const int Width = 11;
        private const int Height = 35;
        private const float PPU = 16f;
        private static readonly Vector2 WeaponPivot = new Vector2(0.5f, 8f / 35f);
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly List<Object> ownedAssets = new List<Object>();
        private static readonly Dictionary<SpriteRenderer, Sprite> originalSprites =
            new Dictionary<SpriteRenderer, Sprite>();

        private static string packageRoot;
        private static WeaponEntity weaponEntity;
        private static Sprite originalIcon;
        private static Sprite customIcon;
        private static Animator2D_Basic mainAnimator;
        private static Animator2D_Basic subAnimator;
        private static AnimationSet originalMainSet;
        private static AnimationSet originalSubSet;
        private static AnimationSet customMainSet;
        private static AnimationSet customSubSet;

        public static Sprite CombinedSprite { get; private set; }
        public static Sprite BladeSprite { get; private set; }
        public static Sprite ScabbardSprite { get; private set; }
        public static Sprite FlashSprite { get; private set; }
        public static Sprite TransparentSprite { get; private set; }

        public static void Configure(string root)
        {
            packageRoot = root;
        }

        public static void Initialize()
        {
            if (weaponEntity != null)
                return;

            try
            {
                var weapon = WeaponDatabase.FindWeaponById(WeaponRegistry.AcheronId);
                var template = WeaponDatabase.FindWeaponById(WeaponRegistry.TemplateId);

                if (weapon == null || template == null || weapon.mainWeaponPrefab == null)
                    throw new InvalidOperationException("Weapon prefab not found.");

                var prefab = weapon.mainWeaponPrefab;
                if (prefab == template.mainWeaponPrefab)
                    throw new InvalidOperationException("Prefab is not isolated.");

                var katana = prefab.GetComponent<WeaponSimple_Katana>();
                if (katana == null || katana.katanaAnimator == null ||
                    katana.scabbardAnimator == null)
                    throw new InvalidOperationException("Katana animators not found.");

                var main = katana.katanaAnimator;
                var sub = katana.scabbardAnimator;
                if (main.currentSet == null || sub.currentSet == null ||
                    main.IsReady || sub.IsReady)
                    throw new InvalidOperationException("Animation sets missing or already initialized.");

                if (string.IsNullOrWhiteSpace(packageRoot))
                    throw new InvalidOperationException("Package root is not configured.");

                string spriteDirectory = Path.Combine(packageRoot, "assets", "sprites");
                Debug.Log($"{LogPrefix} Sprite directory: {spriteDirectory}");

                // Load all five files before modifying the isolated prefab.
                customIcon = LoadSprite(spriteDirectory, "acheron_icon.png", CenterPivot);
                CombinedSprite = LoadSprite(spriteDirectory, "acheron_combined.png", WeaponPivot);
                BladeSprite = LoadSprite(spriteDirectory, "acheron_blade.png", WeaponPivot);
                ScabbardSprite = LoadSprite(spriteDirectory, "acheron_scabbard.png", WeaponPivot);
                FlashSprite = LoadSprite(spriteDirectory, "acheron_flash.png", WeaponPivot);
                TransparentSprite = CreateTransparentSprite();

                // Keep the tested normal-combat appearance: a sheathed sword.
                customMainSet = CloneAnimationSet(main.currentSet,
                    "Katana_Acheron", ReplaceSprite);
                customSubSet = CloneAnimationSet(sub.currentSet,
                    "KatanaScabbard_Acheron", ReplaceSprite);

                var renderers = prefab.GetComponentsInChildren<SpriteRenderer>(true);
                foreach (var renderer in renderers)
                {
                    if (renderer == null)
                        continue;
                    Sprite previous = renderer.sprite;
                    if (previous != ReplaceSprite(previous))
                        originalSprites.Add(renderer, previous);
                }

                // Save references for rollback and unload, then apply.
                weaponEntity = weapon;
                originalIcon = weapon.icon;
                mainAnimator = main;
                subAnimator = sub;
                originalMainSet = main.currentSet;
                originalSubSet = sub.currentSet;

                main.currentSet = customMainSet;
                sub.currentSet = customSubSet;
                foreach (var entry in originalSprites)
                {
                    var replacement = ReplaceSprite(entry.Value);
                    entry.Key.sprite = replacement;
                    Debug.Log($"{LogPrefix} Renderer replaced: {entry.Key.name} | " +
                              $"{entry.Value.name} -> {replacement.name}");
                }
                weapon.icon = customIcon;

                Debug.Log($"{LogPrefix} Main animation set: {customMainSet.name}");
                Debug.Log($"{LogPrefix} Sub animation set: {customSubSet.name}");
                Debug.Log($"{LogPrefix} PNG sprite system initialized. Default appearance: Combined");
            }
            catch (Exception exception)
            {
                Debug.LogError($"{LogPrefix} Initialization failed: {exception}");
                ReleaseAssets();
            }
        }

        private static Sprite LoadSprite(string directory, string fileName, Vector2 pivot)
        {
            string path = Path.Combine(directory, fileName);
            if (!File.Exists(path))
                throw new FileNotFoundException("Missing sprite file.", path);

            var texture = Track(new Texture2D(2, 2, TextureFormat.RGBA32, false));
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
                throw new InvalidDataException($"Could not decode PNG: {path}");
            if (texture.width != Width || texture.height != Height)
                throw new InvalidDataException($"Expected {Width}x{Height}: {path} " +
                    $"({texture.width}x{texture.height})");

            string name = Path.GetFileNameWithoutExtension(fileName);
            texture.name = name + "_Texture";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var sprite = CreateSprite(texture, pivot, name);
            Debug.Log($"{LogPrefix} Loaded: {fileName} | Size: {texture.width}x{texture.height} | " +
                      $"PPU: {sprite.pixelsPerUnit} | Pivot: {sprite.pivot}");
            return sprite;
        }

        private static Sprite CreateTransparentSprite()
        {
            var texture = Track(new Texture2D(1, 1, TextureFormat.RGBA32, false));
            texture.name = "Acheron_Transparent_Texture";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixel(0, 0, Color.clear);
            texture.Apply();
            return CreateSprite(texture, CenterPivot, "Acheron_Transparent");
        }

        private static Sprite CreateSprite(Texture2D texture, Vector2 pivot, string name)
        {
            var sprite = Track(Sprite.Create(texture,
                new Rect(0, 0, texture.width, texture.height), pivot, PPU,
                0, SpriteMeshType.FullRect));
            sprite.name = name;
            return sprite;
        }

        private static Sprite ReplaceSprite(Sprite original)
        {
            if (original == null)
                return null;
            switch (original.name)
            {
                case "katana_Lightning_DarkCloud_0":
                case "katana_Lightning_DarkCloud_1":
                    return CombinedSprite;
                case "katana_Lightning_DarkCloud_2":
                    return FlashSprite;
                case "katana_Lightning_DarkCloud_3":
                case "TransUI":
                    return TransparentSprite;
                default:
                    return original;
            }
        }

        private static AnimationSet CloneAnimationSet(AnimationSet source, string name,
            Func<Sprite, Sprite> replaceSprite)
        {
            var result = Track(ScriptableObject.CreateInstance<AnimationSet>());
            result.name = name;
            foreach (var sourceState in source.sprites)
            {
                if (sourceState == null)
                    continue;
                // Preserve the source timing and read-only event/sound data.
                // Allocate a new list and new frame objects; never edit the source.
                var state = (AnimationSet.StateInfo)sourceState.Clone();
                state.timeline = new List<AnimationSet.StateInfo.SpriteKeyFrame>();
                foreach (var sourceFrame in sourceState.timeline)
                {
                    if (sourceFrame == null)
                        continue;
                    var frame = new AnimationSet.StateInfo.SpriteKeyFrame
                    {
                        frameIdx = sourceFrame.frameIdx,
                        sprite = replaceSprite(sourceFrame.sprite)
                    };
                    state.timeline.Add(frame);
                    string spriteName = frame.sprite != null ? frame.sprite.name : "None";
                    Debug.Log($"{LogPrefix} Animation frame: {name} | State: {state.state} | " +
                              $"Index: {frame.frameIdx} | Sprite: {spriteName}");
                }
                result.sprites.Add(state);
            }
            return result;
        }

        private static T Track<T>(T asset) where T : Object
        {
            ownedAssets.Add(asset);
            return asset;
        }

        public static void Cleanup()
        {
            ReleaseAssets();
            packageRoot = null;
            Debug.Log($"{LogPrefix} PNG sprite resources cleaned up.");
        }

        private static void ReleaseAssets()
        {
            if (weaponEntity != null && weaponEntity.icon == customIcon)
                weaponEntity.icon = originalIcon;
            if (mainAnimator != null && mainAnimator.currentSet == customMainSet)
                mainAnimator.currentSet = originalMainSet;
            if (subAnimator != null && subAnimator.currentSet == customSubSet)
                subAnimator.currentSet = originalSubSet;
            foreach (var entry in originalSprites)
            {
                if (entry.Key != null)
                    entry.Key.sprite = entry.Value;
            }
            originalSprites.Clear();

            try
            {
                var cacheField = AccessTools.Field(typeof(AnimatorManager), "bakedKeyFrames");
                var cache = cacheField?.GetValue(null) as Dictionary<AnimationSet, KeyFrameData>;
                foreach (var asset in ownedAssets)
                {
                    if (asset is AnimationSet set)
                        cache?.Remove(set);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{LogPrefix} Animation cache cleanup failed: {exception}");
            }

            for (int i = ownedAssets.Count - 1; i >= 0; i--)
            {
                if (ownedAssets[i] != null)
                    Object.Destroy(ownedAssets[i]);
            }
            ownedAssets.Clear();
            weaponEntity = null;
            originalIcon = null;
            customIcon = null;
            mainAnimator = null;
            subAnimator = null;
            originalMainSet = null;
            originalSubSet = null;
            customMainSet = null;
            customSubSet = null;
            CombinedSprite = null;
            BladeSprite = null;
            ScabbardSprite = null;
            FlashSprite = null;
            TransparentSprite = null;
        }
    }
}
