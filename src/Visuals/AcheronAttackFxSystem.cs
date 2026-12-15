using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Mirror;
using HarmonyLib;
using UnityEngine;
using SephiriaAcheronMod.Weapons;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    public static class AcheronAttackFxSystem
    {
        private const string LogPrefix = "[AcheronMod][AttackFxVisual]";
        private const string HarmonyId = "kor-jasonkim.acheron-weapon.attack-fx";
        private const float PPU = 16f;

        private sealed class AttackFx
        {
            public readonly int Index;
            public readonly int FrameCount;
            public readonly bool IsDash;
            public readonly List<Object> Assets = new List<Object>();
            public readonly HashSet<ObjectPoolingFactory<SpriteFx>> Pools =
                new HashSet<ObjectPoolingFactory<SpriteFx>>();
            public GameObject SourcePrefab;
            public GameObject CustomPrefab;
            public AnimationSet Set;
            public NewWeaponFireData FireData;
            public bool Faulted;
            public string Label => IsDash ? $"Dash[{Index}]" : $"Basic[{Index}]";
            public string FxName => IsDash
                ? $"KatanaDashSwing_AcheronFx_{Index}"
                : $"KatanaSwingBasicAttackFx_Acheron_{Index}";
            public int Width => IsDash ? 8 : 68;
            public int Height => IsDash ? 73 : 69;

            public AttackFx(int index, int frameCount, bool isDash)
            {
                Index = index;
                FrameCount = frameCount;
                IsDash = isDash;
            }

            public T Track<T>(T asset) where T : Object
            {
                Assets.Add(asset);
                return asset;
            }
        }

        private static readonly Dictionary<int, AttackFx> effects =
            new Dictionary<int, AttackFx>();
        private static readonly Dictionary<int, AttackFx> dashEffects =
            new Dictionary<int, AttackFx>();
        private static string packageRoot;
        private static WeaponSimple_Katana weapon;
        private static NewWeaponFireData[] originalBasicAttacks;
        private static NewWeaponFireData[] customBasicAttacks;
        private static NewWeaponFireData[] originalDashAttacks;
        private static NewWeaponFireData[] customDashAttacks;
        private static GameObject holder;
        private static Harmony harmony;
        private static MethodInfo swingMethod;
        private static MethodInfo dashSwingMethod;
        private static MethodInfo makePoolMethod;
        private static FieldInfo poolParentField;
        private static FieldInfo poolMaxField;
        private static FieldInfo prefabsByNameField;

        public static void Configure(string root)
        {
            packageRoot = root;
        }

        public static void Initialize()
        {
            if (weapon != null)
                return;

            try
            {
                if (string.IsNullOrWhiteSpace(packageRoot))
                    throw new InvalidOperationException("Package root is not configured.");

                var entity = WeaponDatabase.FindWeaponById(WeaponRegistry.AcheronId);
                var template = WeaponDatabase.FindWeaponById(405);
                if (entity == null || template == null || entity.mainWeaponPrefab == null ||
                    template.mainWeaponPrefab == null || entity.mainWeaponPrefab == template.mainWeaponPrefab)
                    throw new InvalidOperationException("Isolated Acheron weapon prefab not found.");

                var katana = entity.mainWeaponPrefab.GetComponent<WeaponSimple_Katana>();
                if (katana == null || katana.basicComboAttacks == null ||
                    katana.basicComboAttacks.Length < 3 || katana.finalComboIdx != 2)
                    throw new InvalidOperationException("Expected three-hit katana combo not found.");

                holder = new GameObject("Acheron_AttackFxPrefabs");
                holder.SetActive(false);
                Object.DontDestroyOnLoad(holder);

                var attacks = (NewWeaponFireData[])katana.basicComboAttacks.Clone();
                TryBuildAttack(attacks, 0, 5);
                TryBuildAttack(attacks, 1, 6);
                NewWeaponFireData[] dashAttacks = null;
                if (katana.dashAttacks != null && katana.dashAttacks.Length > 0)
                {
                    dashAttacks = (NewWeaponFireData[])katana.dashAttacks.Clone();
                    TryBuildAttack(dashAttacks, 0, 7, isDash: true);
                }
                else
                {
                    Debug.LogWarning($"{LogPrefix} No dash attack data found; original dash retained.");
                }

                if (effects.Count == 0 && dashEffects.Count == 0)
                    throw new InvalidOperationException("No custom attack FX could be initialized.");

                InstallPoolPatch();
                weapon = katana;
                originalBasicAttacks = katana.basicComboAttacks;
                customBasicAttacks = attacks;
                katana.basicComboAttacks = attacks;
                if (dashEffects.Count > 0)
                {
                    originalDashAttacks = katana.dashAttacks;
                    customDashAttacks = dashAttacks;
                    katana.dashAttacks = dashAttacks;
                }
                Debug.Log($"{LogPrefix} Initialized {effects.Count}/2 basic FX and {dashEffects.Count}/1 dash FX. " +
                    "Pool registration deferred until first swing. Final combo unchanged.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"{LogPrefix} Initialization failed: {exception}");
                ReleaseAssets();
            }
        }

        private static void TryBuildAttack(NewWeaponFireData[] attacks, int index, int count,
            bool isDash = false)
        {
            var fx = new AttackFx(index, count, isDash);
            var registry = isDash ? dashEffects : effects;
            var originalData = attacks[index];
            try
            {
                var sourceData = attacks[index] as NewWeaponFireData_MeleeAttack;
                if (sourceData == null || sourceData.swingFxPrefab == null ||
                    sourceData.showSwingFxOnMeleeCollision)
                    throw new InvalidOperationException($"Unexpected {fx.Label} FX configuration.");

                fx.SourcePrefab = sourceData.swingFxPrefab;
                var sourceFx = fx.SourcePrefab.GetComponent<SpriteFx>();
                var sourceAnimator = sourceFx != null
                    ? sourceFx.animator2D as Animator2D_SpriteRenderer : null;
                if (sourceAnimator == null || sourceAnimator.currentSet == null ||
                    sourceAnimator.spriteRenderer == null || !sourceFx.automaticallyDespawnOnExit ||
                    sourceFx.subAnimator2D == null || sourceFx.subAnimator2D.Length != 0)
                    throw new InvalidOperationException("Unexpected SpriteFx configuration.");

                string directory = Path.Combine(packageRoot, "assets", "fx");
                var frames = new Sprite[count];
                for (int i = 0; i < count; i++)
                    frames[i] = LoadFrame(fx, directory, i, sourceAnimator.currentSet);

                fx.Set = CloneSet(fx, sourceAnimator.currentSet, frames);
                // Inactive parent prevents Awake until the independent set is assigned.
                fx.CustomPrefab = fx.Track(Object.Instantiate(fx.SourcePrefab, holder.transform, false));
                fx.CustomPrefab.name = fx.FxName;
                var clonedFx = fx.CustomPrefab.GetComponent<SpriteFx>();
                var clonedAnimator = clonedFx.animator2D as Animator2D_SpriteRenderer;
                if (clonedAnimator == null || clonedAnimator.spriteRenderer == null || clonedAnimator.IsReady)
                    throw new InvalidOperationException("Cloned FX animator missing or already initialized.");

                clonedAnimator.currentSet = fx.Set;
                clonedAnimator.spriteRenderer.sprite = frames[0];
                fx.CustomPrefab.SetActive(true);
                clonedFx.prewarmSize = 0;

                var clonedData = fx.Track(Object.Instantiate(sourceData));
                clonedData.name = isDash
                    ? $"Weapon_Katana_Acheron_DashAttack{index + 1}"
                    : $"Weapon_Katana_Acheron_BasicAttack{index + 1}";
                clonedData.swingFxPrefab = fx.CustomPrefab;
                fx.FireData = clonedData;
                // Damage, collisions, sounds and movement inherit all source fields.
                registry.Add(index, fx);
                attacks[index] = clonedData;

                Debug.Log($"{LogPrefix} {fx.Label} assigned: {clonedData.name} | FX: {fx.CustomPrefab.name}");
                Debug.Log($"{LogPrefix} Animation: {fx.Set.name} | Frames: {count} | FPS: 20");
                Debug.Log($"{LogPrefix} {fx.Label} Collision prefab unchanged: {clonedData.projectilePrefab == sourceData.projectilePrefab}");
            }
            catch (Exception exception)
            {
                attacks[index] = originalData;
                registry.Remove(index);
                Debug.LogError($"{LogPrefix} {fx.Label} initialization failed; original FX retained: {exception}");
                DestroyAttackAssets(fx);
            }
        }

        private static void InstallPoolPatch()
        {
            var poolType = typeof(ObjectPoolingFactory<SpriteFx>);
            makePoolMethod = AccessTools.Method(poolType, "MakePool",
                new[] { typeof(Transform), typeof(GameObject) });
            poolParentField = AccessTools.Field(poolType, "poolParentByObject");
            poolMaxField = AccessTools.Field(poolType, "poolMaxByObject");
            prefabsByNameField = AccessTools.Field(poolType, "prefabsByName");
            swingMethod = AccessTools.Method(typeof(WeaponSimple),
                "CreateBasicAttackSwingFx", new[] { typeof(int), typeof(string) });
            dashSwingMethod = AccessTools.Method(typeof(WeaponSimple),
                "CreateDashSwingFx", new[] { typeof(int), typeof(Vector3), typeof(Vector3) });
            if (makePoolMethod == null || poolParentField == null || poolMaxField == null ||
                prefabsByNameField == null || swingMethod == null ||
                (dashEffects.Count > 0 && dashSwingMethod == null))
                throw new MissingMemberException("Expected swing/pool API not found.");

            harmony = new Harmony(HarmonyId);
            harmony.Patch(swingMethod,
                prefix: new HarmonyMethod(typeof(AcheronAttackFxSystem), nameof(BeforeBasicSwingFx)),
                finalizer: new HarmonyMethod(typeof(AcheronAttackFxSystem), nameof(AfterSwingFx)));
            if (dashEffects.Count > 0)
            {
                harmony.Patch(dashSwingMethod,
                    prefix: new HarmonyMethod(typeof(AcheronAttackFxSystem), nameof(BeforeDashSwingFx)),
                    finalizer: new HarmonyMethod(typeof(AcheronAttackFxSystem), nameof(AfterSwingFx)));
            }
        }

        private static bool BeforeBasicSwingFx(WeaponSimple __instance, int idx,
            string parameter, out AttackFx __state)
        {
            __state = null;
            if (!NetworkClient.active || __instance == null ||
                __instance.entityId != WeaponRegistry.AcheronId ||
                !effects.TryGetValue(idx, out var fx) || fx.FireData == null ||
                __instance.GetBasicAttack(idx, parameter) != fx.FireData)
                return true;

            return PrepareSwingFx(fx, out __state);
        }

        private static bool BeforeDashSwingFx(WeaponSimple __instance, int idx,
            out AttackFx __state)
        {
            __state = null;
            if (!NetworkClient.active || __instance == null ||
                __instance.entityId != WeaponRegistry.AcheronId ||
                !dashEffects.TryGetValue(0, out var fx) || fx.FireData == null ||
                __instance.GetDashAttack(idx) != fx.FireData)
                return true;

            return PrepareSwingFx(fx, out __state);
        }

        private static bool PrepareSwingFx(AttackFx fx, out AttackFx state)
        {
            state = fx;
            var pool = SpriteFx.Pool;
            if (!fx.Faulted)
            {
                try
                {
                    EnsurePoolRegistration(pool, fx);
                    return true;
                }
                catch (Exception exception)
                {
                    fx.Faulted = true;
                    Debug.LogWarning($"{LogPrefix} {fx.Label} Pool registration failed; using original FX: {exception}");
                }
            }

            if (pool != null && fx.SourcePrefab != null &&
                pool.pooledGameObjects.ContainsKey(fx.SourcePrefab))
            {
                fx.FireData.swingFxPrefab = fx.SourcePrefab;
                return true;
            }
            return false;
        }

        private static Exception AfterSwingFx(Exception __exception, AttackFx __state)
        {
            if (__state == null)
                return __exception;

            if (__state.FireData != null)
                __state.FireData.swingFxPrefab = __state.CustomPrefab;

            if (__exception != null)
            {
                __state.Faulted = true;
                Debug.LogError($"{LogPrefix} {__state.Label} Swing FX failed; gameplay will continue: {__exception}");
            }
            return null;
        }

        private static void EnsurePoolRegistration(ObjectPoolingFactory<SpriteFx> pool, AttackFx fx)
        {
            if (pool == null || fx.CustomPrefab == null || fx.SourcePrefab == null)
                throw new InvalidOperationException("SpriteFx pool or prefab unavailable.");
            if (pool.pooledGameObjects.ContainsKey(fx.CustomPrefab))
                return;
            if (!pool.pooledGameObjects.ContainsKey(fx.SourcePrefab))
                throw new InvalidOperationException("Original FX is not registered in the pool.");

            var parents = (Dictionary<GameObject, Transform>)poolParentField.GetValue(pool);
            bool hasParentEntry = parents.TryGetValue(fx.SourcePrefab, out var parent);
            Debug.Log($"{LogPrefix} {fx.Label} Original pool parent check | " +
                $"Entry: {hasParentEntry} | Parent: {(parent != null ? parent.name : "<null>")} | " +
                $"Active: {parent != null && parent.gameObject.activeInHierarchy}");
            // Confirmed in game: the original FX pool can have a null parent.
            if (parent == null || !parent.gameObject.activeInHierarchy)
                parent = null;

            fx.Pools.Add(pool);
            try
            {
                // Never Initialize the shared pool: that would clear the game's FX.
                makePoolMethod.Invoke(pool, new object[] { parent, fx.CustomPrefab });
                if (!pool.pooledGameObjects.ContainsKey(fx.CustomPrefab))
                    throw new InvalidOperationException("Custom FX pool key missing after MakePool.");
                Debug.Log($"{LogPrefix} {fx.Label} Pool registered: {fx.CustomPrefab.name} | " +
                    $"Parent: {(parent != null ? parent.name : "<Scene Root>")}");
            }
            catch
            {
                RemovePoolEntry(pool, fx);
                fx.Pools.Remove(pool);
                throw;
            }
        }

        private static void RemovePoolEntry(ObjectPoolingFactory<SpriteFx> pool, AttackFx fx)
        {
            if (pool == null || fx.CustomPrefab == null)
                return;
            if (pool.pooledGameObjects.TryGetValue(fx.CustomPrefab, out var instances))
            {
                foreach (var instance in instances)
                {
                    if (instance != null)
                    {
                        instance.gameObject.SetActive(false);
                        Object.Destroy(instance.gameObject);
                    }
                }
            }
            pool.pooledGameObjects.Remove(fx.CustomPrefab);
            pool.poolCountByObject.Remove(fx.CustomPrefab);
            ((Dictionary<GameObject, Transform>)poolParentField.GetValue(pool)).Remove(fx.CustomPrefab);
            ((Dictionary<GameObject, int>)poolMaxField.GetValue(pool)).Remove(fx.CustomPrefab);
            var names = (Dictionary<string, GameObject>)prefabsByNameField.GetValue(pool);
            if (names.TryGetValue(fx.CustomPrefab.name, out var registered) && registered == fx.CustomPrefab)
                names.Remove(fx.CustomPrefab.name);
        }

        private static Sprite LoadFrame(AttackFx fx, string directory, int index,
            AnimationSet sourceSet)
        {
            string fileName = fx.IsDash
                ? $"acheron_dash_{index}.png"
                : $"acheron_basic{fx.Index + 1}_{index}.png";
            string path = Path.Combine(directory, fileName);
            if (!File.Exists(path))
                throw new FileNotFoundException("Missing FX sprite.", path);

            var texture = fx.Track(new Texture2D(2, 2, TextureFormat.RGBA32, false));
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
                throw new InvalidDataException($"Could not decode PNG: {path}");
            if (texture.width != fx.Width || texture.height != fx.Height)
                throw new InvalidDataException($"Expected {fx.Width}x{fx.Height}: {path}");
            texture.name = Path.GetFileNameWithoutExtension(fileName) + "_Texture";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            Vector2 pivot = new Vector2(0.5f, 0.5f);
            float ppu = PPU;
            if (fx.IsDash)
            {
                // Preserve the exact per-frame Unity pivot, not the rounded log value.
                Sprite sourceSprite = null;
                if (sourceSet.sprites != null && sourceSet.sprites.Count == 1 &&
                    sourceSet.sprites[0]?.timeline != null)
                {
                    foreach (var key in sourceSet.sprites[0].timeline)
                    {
                        if (key != null && key.frameIdx == index)
                        {
                            sourceSprite = key.sprite;
                            break;
                        }
                    }
                }
                if (sourceSprite == null || sourceSprite.rect.width != fx.Width ||
                    sourceSprite.rect.height != fx.Height || sourceSprite.pixelsPerUnit != PPU)
                    throw new InvalidOperationException($"Unexpected original {fx.Label} sprite at frame {index}.");
                pivot = new Vector2(sourceSprite.pivot.x / sourceSprite.rect.width,
                    sourceSprite.pivot.y / sourceSprite.rect.height);
                ppu = sourceSprite.pixelsPerUnit;
            }
            var sprite = fx.Track(Sprite.Create(texture, new Rect(0, 0, fx.Width, fx.Height),
                pivot, ppu, 0, SpriteMeshType.FullRect));
            sprite.name = Path.GetFileNameWithoutExtension(fileName);
            Debug.Log($"{LogPrefix} Loaded: {fileName} | Size: {fx.Width}x{fx.Height} | PPU: {ppu} | Pivot: {sprite.pivot}");
            return sprite;
        }

        private static AnimationSet CloneSet(AttackFx fx, AnimationSet source, Sprite[] frames)
        {
            if (source.sprites == null || source.sprites.Count != 1)
                throw new InvalidOperationException("Unexpected FX animation states.");
            var original = source.sprites[0];
            if (original == null || original.state != "IDLE" || original.fps != 20 ||
                original.repeat || original.timeline == null || original.timeline.Count != fx.FrameCount)
                throw new InvalidOperationException($"Unexpected {fx.Label} timeline.");

            var set = fx.Track(ScriptableObject.CreateInstance<AnimationSet>());
            set.name = fx.FxName;
            var state = (AnimationSet.StateInfo)original.Clone();
            state.timeline = new List<AnimationSet.StateInfo.SpriteKeyFrame>();
            var seen = new bool[fx.FrameCount];
            foreach (var key in original.timeline)
            {
                if (key == null || key.frameIdx < 0 || key.frameIdx >= fx.FrameCount || seen[key.frameIdx])
                    throw new InvalidOperationException("Unexpected or duplicate frame index.");
                seen[key.frameIdx] = true;
                state.timeline.Add(new AnimationSet.StateInfo.SpriteKeyFrame
                {
                    frameIdx = key.frameIdx,
                    sprite = frames[key.frameIdx]
                });
            }
            state.timeline.Sort((a, b) => a.frameIdx.CompareTo(b.frameIdx));
            set.sprites.Add(state);
            return set;
        }

        public static void Cleanup()
        {
            ReleaseAssets();
            packageRoot = null;
            Debug.Log($"{LogPrefix} Resources cleaned up.");
        }

        private static void DestroyAttackAssets(AttackFx fx)
        {
            foreach (var pool in fx.Pools)
            {
                try { RemovePoolEntry(pool, fx); }
                catch (Exception exception)
                {
                    Debug.LogWarning($"{LogPrefix} {fx.Label} Pool cleanup failed: {exception}");
                }
            }
            fx.Pools.Clear();
            try
            {
                if (fx.Set != null)
                {
                    var field = AccessTools.Field(typeof(AnimatorManager), "bakedKeyFrames");
                    var cache = field?.GetValue(null) as Dictionary<AnimationSet, KeyFrameData>;
                    cache?.Remove(fx.Set);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{LogPrefix} {fx.Label} Animation cache cleanup failed: {exception}");
            }
            for (int i = fx.Assets.Count - 1; i >= 0; i--)
            {
                if (fx.Assets[i] != null)
                    Object.Destroy(fx.Assets[i]);
            }
            fx.Assets.Clear();
        }

        private static void ReleaseAssets()
        {
            if (weapon != null && weapon.basicComboAttacks == customBasicAttacks)
                weapon.basicComboAttacks = originalBasicAttacks;
            if (weapon != null && customDashAttacks != null && weapon.dashAttacks == customDashAttacks)
                weapon.dashAttacks = originalDashAttacks;
            if (harmony != null && swingMethod != null)
            {
                harmony.Unpatch(swingMethod, HarmonyPatchType.Prefix, HarmonyId);
                harmony.Unpatch(swingMethod, HarmonyPatchType.Finalizer, HarmonyId);
            }
            if (harmony != null && dashSwingMethod != null)
            {
                harmony.Unpatch(dashSwingMethod, HarmonyPatchType.Prefix, HarmonyId);
                harmony.Unpatch(dashSwingMethod, HarmonyPatchType.Finalizer, HarmonyId);
            }
            harmony = null;
            swingMethod = null;
            dashSwingMethod = null;
            foreach (var fx in effects.Values)
                DestroyAttackAssets(fx);
            effects.Clear();
            foreach (var fx in dashEffects.Values)
                DestroyAttackAssets(fx);
            dashEffects.Clear();
            if (holder != null)
                Object.Destroy(holder);
            holder = null;
            weapon = null;
            originalBasicAttacks = null;
            customBasicAttacks = null;
            originalDashAttacks = null;
            customDashAttacks = null;
            makePoolMethod = null;
            poolParentField = null;
            poolMaxField = null;
            prefabsByNameField = null;
        }
    }
}
