using UnityEngine;
using SephiriaAcheronMod.Weapons;

namespace SephiriaAcheronMod.Diagnostics
{
    public static class SpriteInspector
    {
        private const string LogPrefix =
            "[AcheronMod][Sprite]";

        public static void InspectKatanaSprites()
        {
            InspectWeapon(405);
            InspectWeapon(WeaponRegistry.AcheronId);
        }

        private static void InspectWeapon(int weaponId)
        {
            var weapon = WeaponDatabase.FindWeaponById(weaponId);

            if (weapon == null)
            {
                Debug.LogWarning(
                    $"{LogPrefix} Weapon not found: {weaponId}"
                );

                return;
            }

            Debug.Log(
                $"{LogPrefix} ===== Weapon: {weapon.name} | " +
                $"ID: {weaponId} ====="
            );

            InspectSprite("Icon", weapon.icon);
            InspectSprite("BigIcon", weapon.bigIcon);

            InspectPrefab("MainWeapon", weapon.mainWeaponPrefab);
            InspectPrefab("SubWeapon", weapon.subWeaponPrefab);
        }

        private static void InspectPrefab(
            string label, GameObject prefab)
        {
            if (prefab == null)
            {
                Debug.Log($"{LogPrefix} {label}: None");
                return;
            }

            Debug.Log(
                $"{LogPrefix} {label} Prefab: {prefab.name}"
            );

            var renderers =
                prefab.GetComponentsInChildren<SpriteRenderer>(true);

            Debug.Log(
                $"{LogPrefix} SpriteRenderer count: {renderers.Length}"
            );

            foreach (var renderer in renderers)
            {
                var path = GetObjectPath(
                    renderer.transform, prefab.transform
                );

                Debug.Log(
                    $"{LogPrefix} Renderer: {path} | " +
                    $"Enabled: {renderer.enabled} | " +
                    $"Active: {renderer.gameObject.activeSelf} | " +
                    $"Position: {renderer.transform.localPosition} | " +
                    $"Rotation: {renderer.transform.localEulerAngles} | " +
                    $"Scale: {renderer.transform.localScale} | " +
                    $"SortingLayer: {renderer.sortingLayerName} | " +
                    $"SortingOrder: {renderer.sortingOrder} | " +
                    $"FlipX: {renderer.flipX} | FlipY: {renderer.flipY}"
                );

                InspectSprite("RendererSprite", renderer.sprite);
            }

            var bodies =
                prefab.GetComponentsInChildren<NewWeaponBody>(true);

            foreach (var body in bodies)
            {
                Debug.Log(
                    $"{LogPrefix} WeaponBody: " +
                    GetObjectPath(body.transform, prefab.transform)
                );

                InspectRendererReference(
                    "weaponSpriteRenderer",
                    body.weaponSpriteRenderer,
                    prefab.transform
                );

                InspectRendererReference(
                    "weaponStencilRenderer",
                    body.weaponStencilRenderer,
                    prefab.transform
                );

                InspectRendererReference(
                    "bladeAddOnRenderer",
                    body.bladeAddOnRenderer,
                    prefab.transform
                );
            }

            var animators =
                prefab.GetComponentsInChildren<Animator2D_Basic>(true);

            foreach (var animator in animators)
            {
                InspectAnimator(
                    GetObjectPath(
                        animator.transform, prefab.transform
                    ),
                    animator
                );
            }

            var katana = prefab.GetComponent<WeaponSimple_Katana>();

            if (katana != null)
            {
                InspectAnimator(
                    "katanaAnimator", katana.katanaAnimator
                );

                InspectAnimator(
                    "scabbardAnimator", katana.scabbardAnimator
                );

                InspectAnimator(
                    "cloudSlashSpriteAnimator",
                    katana.cloudSlashSpriteAnimator
                );

                InspectAnimator(
                    "cloudSlashUnlitAnimator",
                    katana.cloudSlashUnlitAnimator
                );
            }
        }

        private static void InspectSprite(
            string label, Sprite sprite)
        {
            if (sprite == null)
            {
                Debug.Log($"{LogPrefix} {label}: None");
                return;
            }

            Rect rect = sprite.rect;
            Vector2 pivot = sprite.pivot;

            Vector2 normalizedPivot = new Vector2(
                pivot.x / rect.width,
                pivot.y / rect.height
            );

            Debug.Log(
                $"{LogPrefix} {label}: {sprite.name} | " +
                $"Size: {rect.width}x{rect.height} | " +
                $"Pivot: ({pivot.x:F3}, {pivot.y:F3}) | " +
                $"NormalizedPivot: " +
                $"({normalizedPivot.x:F4}, {normalizedPivot.y:F4}) | " +
                $"PPU: {sprite.pixelsPerUnit} | " +
                $"Bounds: {sprite.bounds.size} | " +
                $"Packed: {sprite.packed}"
            );

            var texture = sprite.texture;

            if (texture != null)
            {
                Debug.Log(
                    $"{LogPrefix} Texture: {texture.name} | " +
                    $"Size: {texture.width}x{texture.height} | " +
                    $"Filter: {texture.filterMode} | " +
                    $"Wrap: {texture.wrapMode}"
                );
            }
        }

        private static void InspectRendererReference(
            string label,
            SpriteRenderer renderer,
            Transform root)
        {
            if (renderer == null)
            {
                Debug.Log($"{LogPrefix} {label}: None");
                return;
            }

            Debug.Log(
                $"{LogPrefix} {label} -> " +
                GetObjectPath(renderer.transform, root)
            );

            InspectSprite(label, renderer.sprite);
        }

        private static void InspectAnimator(
            string label, Animator2D_Basic animator)
        {
            if (animator == null)
            {
                Debug.Log($"{LogPrefix} Animator {label}: None");
                return;
            }

            var animationSet = animator.currentSet;

            Debug.Log(
                $"{LogPrefix} Animator: {label} | " +
                $"Type: {animator.GetType().Name} | " +
                $"AnimationSet: " +
                $"{(animationSet != null ? animationSet.name : "None")}"
            );

            if (animationSet == null ||
                animationSet.sprites == null)
                return;

            foreach (var state in animationSet.sprites)
            {
                if (state == null)
                    continue;

                Debug.Log(
                    $"{LogPrefix} AnimationState: " +
                    $"{label} -> {state.state} | " +
                    $"FPS: {state.fps} | Repeat: {state.repeat}"
                );

                if (state.timeline == null)
                    continue;

                foreach (var frame in state.timeline)
                {
                    if (frame == null)
                        continue;

                    string frameLabel =
                        $"Frame: {animationSet.name} | " +
                        $"State: {state.state} | " +
                        $"Index: {frame.frameIdx} | Sprite";

                    InspectSprite(frameLabel, frame.sprite);
                }
            }
        }

        private static string GetObjectPath(
            Transform target, Transform root)
        {
            string path = target.name;

            while (target != root && target.parent != null)
            {
                target = target.parent;
                path = target.name + "/" + path;
            }

            return path;
        }
    }
}