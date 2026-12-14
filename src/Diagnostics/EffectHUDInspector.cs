using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SephiriaAcheronMod.Diagnostics
{
    public static class EffectHUDInspector
    {
        private const string LogPrefix =
            "[AcheronMod][HUD]";

        private const string TemplateId =
            "KATANAELECTRICCHARGE";

        public static void Inspect()
        {
            Debug.Log($"{LogPrefix} Inspection started.");

            try
            {
                var entity =
                    EffectHUDDatabase.FindHUDById(TemplateId);

                if (entity == null)
                {
                    Debug.LogWarning(
                        $"{LogPrefix} Entity not found: {TemplateId}");
                    return;
                }

                Debug.Log($"{LogPrefix} Entity name: {entity.name}");
                Debug.Log($"{LogPrefix} Entity ID: {entity.id}");

                var prefab = entity.hudPrefab;

                if (prefab == null)
                {
                    Debug.LogWarning(
                        $"{LogPrefix} HUD prefab is null.");
                    return;
                }

                Debug.Log(
                    $"{LogPrefix} Prefab name: {prefab.name}");

                Debug.Log(
                    $"{LogPrefix} Prefab active: {prefab.activeSelf}");

                InspectHUDComponent(prefab);
                InspectHierarchy(prefab);
                InspectImages(prefab);
                InspectTexts(prefab);

                Debug.Log(
                    $"{LogPrefix} Inspection completed.");
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"{LogPrefix} Inspection failed: {exception}");
            }
        }

        private static void InspectHUDComponent(
            GameObject prefab)
        {
            var hud = prefab.GetComponent<UI_EffectHUD_Basic>();

            if (hud == null)
            {
                Debug.LogWarning(
                    $"{LogPrefix} Basic HUD component not found.");
                return;
            }

            Debug.Log(
                $"{LogPrefix} HUD type: {hud.GetType().FullName}");

            Debug.Log(
                $"{LogPrefix} Effect type: {hud.effectType}");

            Debug.Log(
                $"{LogPrefix} First sibling: {hud.firstSibling}");

            Debug.Log(
                $"{LogPrefix} Auto popup tooltip: {hud.autoPopupTooltip}");

            Debug.Log(
                $"{LogPrefix} Effect name: {hud.effectName}");

            Debug.Log(
                $"{LogPrefix} Effect flavor text: {hud.effectFlavorText}");

            Debug.Log(
                $"{LogPrefix} White overlay: {GetName(hud.whiteOverlayImage)}");

            if (hud is UI_EffectHUD_Stack stack)
            {
                Debug.Log(
                    $"{LogPrefix} Stack text: {GetName(stack.stackText)}");

                Debug.Log(
                    $"{LogPrefix} Fill image: {GetName(stack.fillImage)}");
            }

            if (hud is UI_EffectHUD_Value value)
            {
                Debug.Log(
                    $"{LogPrefix} Value text: {GetName(value.valueText)}");

                Debug.Log(
                    $"{LogPrefix} Front text: {value.frontText}");

                Debug.Log(
                    $"{LogPrefix} Rear text: {value.rearText}");
            }
        }

        private static void InspectHierarchy(
            GameObject prefab)
        {
            Debug.Log($"{LogPrefix} --- Hierarchy ---");

            var transforms =
                prefab.GetComponentsInChildren<Transform>(true);

            foreach (var transform in transforms)
            {
                var path = GetPath(transform, prefab.transform);

                Debug.Log(
                    $"{LogPrefix} Object: {path} | " +
                    $"Active: {transform.gameObject.activeSelf} | " +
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

        private static void InspectImages(
            GameObject prefab)
        {
            Debug.Log($"{LogPrefix} --- Images ---");

            var images =
                prefab.GetComponentsInChildren<Image>(true);

            foreach (var image in images)
            {
                var path =
                    GetPath(image.transform, prefab.transform);

                Debug.Log(
                    $"{LogPrefix} Image: {path} | " +
                    $"Type: {image.type} | " +
                    $"Color: {image.color} | " +
                    $"Enabled: {image.enabled} | " +
                    $"PreserveAspect: {image.preserveAspect} | " +
                    $"FillAmount: {image.fillAmount} | " +
                    $"FillMethod: {image.fillMethod} | " +
                    $"FillOrigin: {image.fillOrigin} | " +
                    $"FillClockwise: {image.fillClockwise}");

                InspectSprite("Sprite", image.sprite);

                if (image.overrideSprite != image.sprite)
                {
                    InspectSprite(
                        "OverrideSprite", image.overrideSprite);
                }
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

            Debug.Log(
                $"{LogPrefix} {label}: {sprite.name} | " +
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

        private static void InspectTexts(
            GameObject prefab)
        {
            Debug.Log($"{LogPrefix} --- Texts ---");

            var texts =
                prefab.GetComponentsInChildren<TextMeshProUGUI>(true);

            foreach (var text in texts)
            {
                var path =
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
