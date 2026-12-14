using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SephiriaAcheronMod.Diagnostics
{
    public static class BuffStackInspector
    {
        private const string LogPrefix =
            "[AcheronMod][BuffStack]";

        public static void Inspect()
        {
            Debug.Log($"{LogPrefix} Inspection started.");

            try
            {
                var debuffs =
                    Resources.LoadAll<CharacterDebuff>("Debuff");

                foreach (var debuff in debuffs)
                {
                    if (debuff == null)
                        continue;

                    if (debuff.ID != "ELECTRIC" &&
                        debuff.ID != "BURN" &&
                        debuff.ID != "FROSTBITE")
                        continue;

                    Debug.Log(
                        $"{LogPrefix} --- {debuff.ID} ---");

                    Debug.Log(
                        $"{LogPrefix} Debuff prefab: {debuff.name}");

                    var stackUI = debuff.buffStackUIPrefab;

                    if (stackUI == null)
                    {
                        Debug.LogWarning(
                            $"{LogPrefix} Buff stack UI is null.");
                        continue;
                    }

                    Debug.Log(
                        $"{LogPrefix} UI prefab: {stackUI.name}");

                    Debug.Log(
                        $"{LogPrefix} UI prefab active: " +
                        $"{stackUI.gameObject.activeSelf}");

                    Debug.Log(
                        $"{LogPrefix} Stack text: " +
                        $"{GetName(stackUI.stackText)}");

                    InspectHierarchy(stackUI.gameObject);
                    InspectImages(stackUI.gameObject);
                    InspectTexts(stackUI.gameObject);
                }

                Debug.Log(
                    $"{LogPrefix} Inspection completed.");
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"{LogPrefix} Inspection failed: {exception}");
            }
        }

        private static void InspectHierarchy(GameObject prefab)
        {
            Debug.Log($"{LogPrefix} --- Hierarchy ---");

            var transforms =
                prefab.GetComponentsInChildren<Transform>(true);

            foreach (var transform in transforms)
            {
                string path =
                    GetPath(transform, prefab.transform);

                Debug.Log(
                    $"{LogPrefix} Object: {path} | " +
                    $"Active: {transform.gameObject.activeSelf} | " +
                    $"Position: {transform.localPosition} | " +
                    $"Scale: {transform.localScale}");

                if (transform is RectTransform rect)
                {
                    Debug.Log(
                        $"{LogPrefix} RectTransform: {path} | " +
                        $"Rect: {rect.rect} | " +
                        $"SizeDelta: {rect.sizeDelta} | " +
                        $"Pivot: {rect.pivot} | " +
                        $"Position: {rect.anchoredPosition} | " +
                        $"AnchorMin: {rect.anchorMin} | " +
                        $"AnchorMax: {rect.anchorMax}");
                }

                foreach (var component in
                    transform.GetComponents<Component>())
                {
                    if (component == null)
                        continue;

                    Debug.Log(
                        $"{LogPrefix} Component: {path} | " +
                        $"{component.GetType().FullName}");
                }
            }
        }

        private static void InspectImages(GameObject prefab)
        {
            Debug.Log($"{LogPrefix} --- Images ---");

            var images =
                prefab.GetComponentsInChildren<Image>(true);

            foreach (var image in images)
            {
                string path =
                    GetPath(image.transform, prefab.transform);

                Debug.Log(
                    $"{LogPrefix} Image: {path} | " +
                    $"Type: {image.type} | " +
                    $"Color: {image.color} | " +
                    $"Enabled: {image.enabled} | " +
                    $"PreserveAspect: {image.preserveAspect}");

                InspectSprite(image.sprite);

                if (image.overrideSprite != image.sprite)
                {
                    Debug.Log(
                        $"{LogPrefix} Override sprite:");

                    InspectSprite(image.overrideSprite);
                }
            }

            var renderers =
                prefab.GetComponentsInChildren<SpriteRenderer>(true);

            foreach (var renderer in renderers)
            {
                string path =
                    GetPath(renderer.transform, prefab.transform);

                Debug.Log(
                    $"{LogPrefix} SpriteRenderer: {path} | " +
                    $"Color: {renderer.color} | " +
                    $"SortingLayer: {renderer.sortingLayerName} | " +
                    $"SortingOrder: {renderer.sortingOrder}");

                InspectSprite(renderer.sprite);
            }
        }

        private static void InspectSprite(Sprite sprite)
        {
            if (sprite == null)
            {
                Debug.Log($"{LogPrefix} Sprite: None");
                return;
            }

            Debug.Log(
                $"{LogPrefix} Sprite: {sprite.name} | " +
                $"Size: {sprite.rect.width}x{sprite.rect.height} | " +
                $"PPU: {sprite.pixelsPerUnit} | " +
                $"Pivot: {sprite.pivot} | " +
                $"Border: {sprite.border}");

            var texture = sprite.texture;

            if (texture != null)
            {
                Debug.Log(
                    $"{LogPrefix} Texture: {texture.name} | " +
                    $"Size: {texture.width}x{texture.height} | " +
                    $"Filter: {texture.filterMode} | " +
                    $"Wrap: {texture.wrapMode}");
            }
        }

        private static void InspectTexts(GameObject prefab)
        {
            Debug.Log($"{LogPrefix} --- Texts ---");

            var texts =
                prefab.GetComponentsInChildren<TextMeshProUGUI>(true);

            foreach (var text in texts)
            {
                string path =
                    GetPath(text.transform, prefab.transform);

                Debug.Log(
                    $"{LogPrefix} Text: {path} | " +
                    $"Value: {text.text} | " +
                    $"Font: {GetName(text.font)} | " +
                    $"FontSize: {text.fontSize} | " +
                    $"Color: {text.color} | " +
                    $"Alignment: {text.alignment} | " +
                    $"AutoSize: {text.enableAutoSizing}");
            }
        }

        private static string GetPath(
            Transform current, Transform root)
        {
            string path = current.name;

            while (current != root && current.parent != null)
            {
                current = current.parent;
                path = current.name + "/" + path;
            }

            return path;
        }

        private static string GetName(UnityEngine.Object obj)
        {
            return obj != null ? obj.name : "None";
        }
    }
}
