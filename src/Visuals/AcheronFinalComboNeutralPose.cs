using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SephiriaAcheronMod.Visuals
{
    // Rendering-only held weapon pose. Original aim, animation rig and combat
    // transforms continue running; the stand-ins have no gameplay components.
    public sealed class AcheronFinalComboNeutralPose : MonoBehaviour
    {
        private const string LogPrefix = "[AcheronMod][FinalComboPose]";
        private WeaponControllerSimple controller;
        private PlayerAvatar player;
        private WeaponSimple weapon;
        private readonly List<Part> cached = new List<Part>();
        private readonly List<Part> held = new List<Part>();
        private readonly List<SpriteRenderer> suppressed = new List<SpriteRenderer>();
        private bool cachedIdle;
        private float nextCapture;
        internal bool Holding { get; private set; }

        private sealed class Part
        {
            internal SpriteRenderer Source, Copy;
            internal GameObject Object;
            internal Sprite Sprite;
            internal Vector3 Position, Scale;
            internal Quaternion Rotation;
            internal Color Color;
            internal bool FlipX, FlipY, IsStencil;
            internal SpriteDrawMode DrawMode;
            internal Vector2 Size;
            internal int Layer, Order;
            internal Material[] Materials;
        }

        internal void Bind(WeaponControllerSimple owner, PlayerAvatar avatar, WeaponSimple source)
        {
            controller = owner;
            player = avatar;
            weapon = source;
        }

        internal bool Matches(WeaponSimple source) => weapon == source;

        private static Vector3 Divide(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x / Nonzero(b.x), a.y / Nonzero(b.y), a.z / Nonzero(b.z));
        }

        private static float Nonzero(float n) => Mathf.Abs(n) > 0.0001f ? n : 1f;

        private HashSet<SpriteRenderer> Collect()
        {
            var result = new HashSet<SpriteRenderer>();
            AddTree(result, weapon.mainWeapon);
            AddTree(result, weapon.subWeapon);
            AddBody(result, weapon.mainWeaponBody);
            AddBody(result, weapon.subWeaponBody);
            return result;
        }

        private static void AddTree(HashSet<SpriteRenderer> set, Transform root)
        {
            if (!root) return;
            foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true))
                if (r) set.Add(r);
        }

        private static void AddBody(HashSet<SpriteRenderer> set, NewWeaponBody body)
        {
            if (!body) return;
            if (body.weaponSpriteRenderer) set.Add(body.weaponSpriteRenderer);
            if (body.weaponStencilRenderer) set.Add(body.weaponStencilRenderer);
            if (body.bladeAddOnRenderer) set.Add(body.bladeAddOnRenderer);
        }

        private bool IsStencil(SpriteRenderer r) =>
            (weapon.mainWeaponBody && r == weapon.mainWeaponBody.weaponStencilRenderer) ||
            (weapon.subWeaponBody && r == weapon.subWeaponBody.weaponStencilRenderer);

        private void Capture(bool idle)
        {
            var root = player.transform;
            var next = new List<Part>();
            foreach (var r in Collect())
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy ||
                    r.forceRenderingOff || !r.sprite) continue;
                next.Add(new Part
                {
                    Source = r, Sprite = r.sprite,
                    Position = root.InverseTransformPoint(r.transform.position),
                    Rotation = Quaternion.Inverse(root.rotation) * r.transform.rotation,
                    Scale = Divide(r.transform.lossyScale, root.lossyScale),
                    Color = r.color, FlipX = r.flipX, FlipY = r.flipY,
                    IsStencil = IsStencil(r), DrawMode = r.drawMode, Size = r.size,
                    Layer = r.sortingLayerID, Order = r.sortingOrder,
                    Materials = r.sharedMaterials
                });
            }
            if (next.Count == 0) return;
            cached.Clear();
            cached.AddRange(next);
            cachedIdle = idle;
        }

        private bool IsIdle()
        {
            var a = controller.animator;
            const int layer = AcheronFinalComboVisualSystem.KatanaLayer;
            if (!a || !a.isActiveAndEnabled || a.layerCount <= layer ||
                controller.currentWeaponSwing != -1 || controller.IsCastAnimationRunning ||
                a.IsInTransition(layer)) return false;
            var clips = a.GetCurrentAnimatorClipInfo(layer);
            foreach (var info in clips)
            {
                if (!info.clip || info.weight < 0.5f) continue;
                string name = info.clip.name;
                // Only capture recognizable neutral states; otherwise fall back
                // to the initial pose of the final attack, not a random attack frame.
                return name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("wait", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("stand", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            return false;
        }

        private void LateUpdate()
        {
            if (!controller || !player || !weapon || player.IsDead || controller.currentWeapon != weapon)
            {
                Release();
                return;
            }
            if (Holding) return; // visual driver owns refresh while attacking
            try
            {
                if (Time.time >= nextCapture && IsIdle())
                {
                    nextCapture = Time.time + 0.08f;
                    Capture(true);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{LogPrefix} Capture failed: {ex.Message}");
            }
        }

        internal bool BeginHold()
        {
            Release();
            try
            {
                if (cached.Count == 0 || !cachedIdle) Capture(false);
                if (cached.Count == 0) return false;
                var originals = Collect();
                foreach (var p in cached)
                {
                    if (!p.Source || !p.Sprite) continue;
                    // Use the same sorting group as the original. No animator,
                    // network identity, collider or original Transform is changed.
                    var obj = new GameObject("Acheron_Held_" + p.Source.name);
                    p.Object = obj;
                    held.Add(p);
                    obj.SetActive(false);
                    obj.layer = p.Source.gameObject.layer;
                    var group = p.Source.GetComponentInParent<SortingGroup>();
                    // If there is no sorting group, keep the proxy scene-local.
                    if (group) obj.transform.SetParent(group.transform, false);
                    p.Copy = obj.AddComponent<SpriteRenderer>();
                    p.Copy.sprite = p.Sprite;
                    p.Copy.sharedMaterials = p.Materials;
                    p.Copy.color = p.Color;
                    p.Copy.flipX = p.FlipX;
                    p.Copy.flipY = p.FlipY;
                    p.Copy.drawMode = p.DrawMode;
                    if (p.DrawMode != SpriteDrawMode.Simple) p.Copy.size = p.Size;
                    p.Copy.sortingLayerID = p.Layer;
                    p.Copy.sortingOrder = p.Order;
                    var block = new MaterialPropertyBlock();
                    p.Source.GetPropertyBlock(block);
                    p.Copy.SetPropertyBlock(block);
                    obj.SetActive(true);
                }
                if (held.Count == 0) return false;
                foreach (var r in originals)
                {
                    if (!r || r.forceRenderingOff) continue;
                    suppressed.Add(r);
                    r.forceRenderingOff = true;
                }
                Holding = true;
                Refresh();
                Debug.Log($"{LogPrefix} Held | Source: {(cachedIdle ? "Idle" : "Initial pose")} | Parts: {held.Count}");
                return true;
            }
            catch (Exception ex)
            {
                Release();
                Debug.LogWarning($"{LogPrefix} Hold failed; original pose retained: {ex}");
                return false;
            }
        }

        internal void Refresh()
        {
            if (!Holding || !player) return;
            var root = player.transform;
            foreach (var p in held)
            {
                if (!p.Copy) continue;
                var t = p.Copy.transform;
                if (p.Source) p.Copy.sortingOrder = p.Source.sortingOrder;
                t.SetPositionAndRotation(root.TransformPoint(p.Position), root.rotation * p.Rotation);
                var worldScale = Vector3.Scale(root.lossyScale, p.Scale);
                t.localScale = t.parent ? Divide(worldScale, t.parent.lossyScale) : worldScale;
            }
        }

        internal void AddCopies(HashSet<SpriteRenderer> set)
        {
            if (!Holding) return;
            foreach (var p in held)
                if (p.Copy) set.Add(p.Copy);
        }

        internal SpriteRenderer GetStencil(SpriteRenderer original)
        {
            if (!Holding || !original) return original;
            foreach (var p in held)
                if (p.IsStencil && p.Source == original && p.Copy) return p.Copy;
            return original;
        }

        internal void Release()
        {
            bool wasHolding = Holding;
            Holding = false;
            foreach (var p in held)
            {
                if (p.Object)
                {
                    p.Object.SetActive(false);
                    Destroy(p.Object);
                }
                p.Object = null;
                p.Copy = null;
            }
            held.Clear();
            foreach (var r in suppressed)
                if (r) r.forceRenderingOff = false;
            suppressed.Clear();
            if (wasHolding) Debug.Log($"{LogPrefix} Released");
        }

        private void OnDisable() => Release();
        private void OnDestroy() => Release();
    }
}
