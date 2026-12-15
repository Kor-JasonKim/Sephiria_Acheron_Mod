using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SephiriaAcheronMod.Visuals
{
    // A visual-only snapshot. No actor, animator, collider or network component.
    internal static class AcheronAfterimageSystem
    {
        internal const float InitialOpacity = 0.65f;
        private static readonly Color Tint = new Color32(182, 154, 217, 255);
        private const string LogPrefix = "[AcheronMod][Afterimage]";

        internal sealed class Snapshot : IDisposable
        {
            private GameObject root;
            private Material material;
            private readonly List<Part> parts = new List<Part>();
            private sealed class Part
            {
                internal SpriteRenderer Renderer;
                internal float SourceAlpha;
                internal bool IsBody;
                internal Quaternion BaseRotation;
            }

            internal Snapshot(GameObject rootObject, Material ownedMaterial)
            {
                root = rootObject;
                material = ownedMaterial;
            }

            internal int Count => parts.Count;

            internal void Add(SpriteRenderer renderer, float sourceAlpha, bool isBody)
            {
                parts.Add(new Part { Renderer = renderer, SourceAlpha = sourceAlpha,
                    IsBody = isBody, BaseRotation = renderer.transform.localRotation });
            }

            // Duplicate the already captured pose, not the hidden live renderers.
            internal Snapshot Duplicate(Vector3 position, Vector2 originalFacing,
                Vector2 facing, float opacity)
            {
                GameObject cloneRoot = null;
                Material cloneMaterial = null;
                Snapshot clone = null;
                try
                {
                    if (!root || !material) return null;
                    cloneRoot = new GameObject("Acheron_FinalComboClone");
                    cloneRoot.SetActive(false);
                    cloneRoot.layer = root.layer;
                    cloneRoot.transform.position = position;
                    var oldGroup = root.GetComponent<SortingGroup>();
                    var group = cloneRoot.AddComponent<SortingGroup>();
                    group.sortingLayerID = oldGroup.sortingLayerID;
                    group.sortingOrder = oldGroup.sortingOrder;
                    cloneMaterial = new Material(material) { name = "Acheron_Clone_Material" };
                    clone = new Snapshot(cloneRoot, cloneMaterial);
                    bool flip = Mathf.Abs(originalFacing.x) > 0.05f &&
                        Mathf.Abs(facing.x) > 0.05f && originalFacing.x * facing.x < 0f;
                    float angle = Vector2.SignedAngle(originalFacing, facing);
                    foreach (var part in parts)
                    {
                        var source = part.Renderer;
                        if (!source) continue;
                        var obj = new GameObject("ClonePart_" + source.name);
                        obj.layer = source.gameObject.layer;
                        obj.transform.SetParent(cloneRoot.transform, false);
                        Vector3 local = source.transform.localPosition;
                        if (flip && !part.IsBody) local.x = -local.x;
                        obj.transform.localPosition = local;
                        obj.transform.localScale = source.transform.localScale;
                        obj.transform.localRotation = part.IsBody ? source.transform.localRotation :
                            Quaternion.AngleAxis(angle, Vector3.forward) * source.transform.localRotation;
                        var copy = obj.AddComponent<SpriteRenderer>();
                        copy.sprite = source.sprite;
                        copy.flipX = part.IsBody ? source.flipX ^ flip : source.flipX;
                        copy.flipY = source.flipY;
                        copy.drawMode = source.drawMode;
                        if (source.drawMode != SpriteDrawMode.Simple) copy.size = source.size;
                        copy.sortingLayerID = source.sortingLayerID;
                        copy.sortingOrder = source.sortingOrder;
                        copy.sharedMaterial = cloneMaterial;
                        clone.Add(copy, part.SourceAlpha, part.IsBody);
                    }
                    clone.SetOpacity(opacity);
                    cloneRoot.SetActive(true);
                    return clone;
                }
                catch (Exception ex)
                {
                    if (clone != null) clone.Dispose();
                    else
                    {
                        if (cloneRoot) UnityEngine.Object.Destroy(cloneRoot);
                        if (cloneMaterial) UnityEngine.Object.Destroy(cloneMaterial);
                    }
                    Debug.LogWarning($"[AcheronMod][FinalComboClones] Duplicate failed: {ex}");
                    return null;
                }
            }

            internal void SetWeaponSwing(float degrees)
            {
                foreach (var part in parts)
                {
                    if (!part.Renderer || part.IsBody) continue;
                    part.Renderer.transform.localRotation =
                        Quaternion.AngleAxis(degrees, Vector3.forward) * part.BaseRotation;
                }
            }

            internal void SetOpacity(float opacity)
            {
                opacity = Mathf.Clamp01(opacity);
                foreach (var part in parts)
                {
                    if (!part.Renderer) continue;
                    Color color = Tint;
                    color.a = opacity * part.SourceAlpha;
                    part.Renderer.color = color;
                }
            }

            // Available for later clone placement; not used by the stationary afterimage.
            internal void SetPosition(Vector3 position)
            {
                if (root) root.transform.position = position;
            }

            public void Dispose()
            {
                if (root)
                {
                    root.SetActive(false);
                    UnityEngine.Object.Destroy(root);
                }
                if (material) UnityEngine.Object.Destroy(material);
                root = null;
                material = null;
                parts.Clear();
            }
        }

        internal static Snapshot Create(IEnumerable<SpriteRenderer> sources,
            SpriteRenderer body, SortingGroup bodyGroup,
            SpriteRenderer mainStencil, SpriteRenderer subStencil, Vector3 origin)
        {
            Snapshot snapshot = null;
            GameObject root = null;
            Material material = null;
            try
            {
                // Only copy visible sprite renderers; do not duplicate stencil passes.
                var visible = new List<SpriteRenderer>();
                foreach (var source in sources)
                {
                    if (!source || source == mainStencil || source == subStencil ||
                        !source.enabled || !source.gameObject.activeInHierarchy ||
                        source.forceRenderingOff || !source.sprite || source.color.a <= 0f)
                        continue;
                    visible.Add(source);
                }
                if (!body || !visible.Contains(body))
                    throw new InvalidOperationException("Visible body sprite not available.");

                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (!shader) shader = Shader.Find("Sprites/Default");
                if (!shader) throw new InvalidOperationException("Afterimage sprite shader not found.");

                // The root is scene-local and detached from the original actor.
                root = new GameObject("Acheron_Afterimage");
                root.SetActive(false);
                root.layer = body.gameObject.layer;
                root.transform.position = origin;
                var group = root.AddComponent<SortingGroup>();
                group.sortingLayerID = bodyGroup ? bodyGroup.sortingLayerID : body.sortingLayerID;
                group.sortingOrder = bodyGroup ? bodyGroup.sortingOrder : body.sortingOrder;
                material = new Material(shader) { name = "Acheron_Afterimage_Material" };
                snapshot = new Snapshot(root, material);

                // Flatten the visual parts under a new sorting group. Use their original
                // relative group/renderer order rather than copying the live actor hierarchy.
                visible.Sort((a, b) => CompareOrder(a, b, bodyGroup));
                for (int i = 0; i < visible.Count; i++)
                {
                    var source = visible[i];
                    var part = new GameObject("Part_" + source.name);
                    part.layer = source.gameObject.layer;
                    part.transform.SetParent(root.transform, false);
                    part.transform.position = source.transform.position;
                    part.transform.rotation = source.transform.rotation;
                    part.transform.localScale = source.transform.lossyScale;
                    var copy = part.AddComponent<SpriteRenderer>();
                    copy.sprite = source.sprite;
                    copy.flipX = source.flipX;
                    copy.flipY = source.flipY;
                    copy.drawMode = source.drawMode;
                    if (source.drawMode != SpriteDrawMode.Simple) copy.size = source.size;
                    copy.sharedMaterial = material;
                    copy.sortingLayerID = group.sortingLayerID;
                    copy.sortingOrder = i;
                    snapshot.Add(copy, source.color.a, source == body);
                }
                snapshot.SetOpacity(InitialOpacity);
                root.SetActive(true);
                Debug.Log($"{LogPrefix} Created | Parts: {snapshot.Count} | Alpha: {InitialOpacity:F2}");
                return snapshot;
            }
            catch (Exception ex)
            {
                if (snapshot != null) snapshot.Dispose();
                else
                {
                    if (root) { root.SetActive(false); UnityEngine.Object.Destroy(root); }
                    if (material) UnityEngine.Object.Destroy(material);
                }
                Debug.LogWarning($"{LogPrefix} Create failed: {ex}");
                return null;
            }
        }

        private static int CompareOrder(SpriteRenderer a, SpriteRenderer b, SortingGroup bodyGroup)
        {
            var ga = a.GetComponentInParent<SortingGroup>();
            var gb = b.GetComponentInParent<SortingGroup>();
            bool separateA = ga && ga != bodyGroup;
            bool separateB = gb && gb != bodyGroup;
            int layerA = separateA ? ga.sortingLayerID : a.sortingLayerID;
            int layerB = separateB ? gb.sortingLayerID : b.sortingLayerID;
            int result = SortingLayer.GetLayerValueFromID(layerA)
                .CompareTo(SortingLayer.GetLayerValueFromID(layerB));
            if (result != 0) return result;
            int orderA = separateA ? ga.sortingOrder : a.sortingOrder;
            int orderB = separateB ? gb.sortingOrder : b.sortingOrder;
            result = orderA.CompareTo(orderB);
            if (result != 0) return result;
            result = a.sortingOrder.CompareTo(b.sortingOrder);
            return result != 0 ? result : a.GetInstanceID().CompareTo(b.GetInstanceID());
        }
    }
}
