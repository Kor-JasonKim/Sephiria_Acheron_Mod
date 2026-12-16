using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SephiriaAcheronMod.Visuals
{
    // Visual-only weapon stand-ins. Never run the real weapon animator or fire events.
    internal sealed class AcheronUltimateWeaponVisual : IDisposable
    {
        private const string Log = "[AcheronMod][UltimateWeapon]";
        internal const float DrawStart = AcheronUltimateMovement.CenterArrival;
        internal const float DrawEnd = 0.65f;
        internal const float SheathStart = 4.05f;
        internal const float SheathEnd = 4.45f;
        private const int ForegroundSortingOrder = 32767;
        private const float PullDistance = 1.50f; // 24 px at PPU 16, before source scale.
        private readonly List<SpriteRenderer> hidden = new List<SpriteRenderer>();
        private GameObject root;
        private Material material;
        private SpriteRenderer blade, sheath, bodyCopy;
        private AcheronUltimateMovement movement;
        private AcheronUltimateAfterimage afterimage;
        private Vector3 actorOrigin;
        private SpriteRenderer anchor;
        private Vector3 origin, scale, drawOffset;
        private Quaternion rotation;
        private int order, phase = -1;
        private float sign;
        private bool disposed;
        internal Vector3 WaveOrigin => movement != null ? movement.WaveOrigin : actorOrigin;

        internal void GetSlashPath(int index, out Vector3 from, out Vector3 to)
        {
            if (movement == null) throw new InvalidOperationException("Movement unavailable.");
            movement.GetSlashPath(index, out from, out to);
        }

        internal static AcheronUltimateWeaponVisual TryCreate(PlayerAvatar player, WeaponSimple weapon, Vector2 aim, IReadOnlyList<Vector3> targets)
        {
            var visual = new AcheronUltimateWeaponVisual();
            try
            {
                visual.Begin(player, weapon, aim, targets);
                return visual;
            }
            catch (Exception ex)
            {
                visual.Dispose();
                Debug.LogWarning($"{Log} Setup failed; original weapon retained: {ex}");
                return null;
            }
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

        private static bool Visible(SpriteRenderer r) => r && r.enabled &&
            r.gameObject.activeInHierarchy && !r.forceRenderingOff && r.sprite && r.color.a > 0f;

        private void Begin(PlayerAvatar player, WeaponSimple weapon, Vector2 aim, IReadOnlyList<Vector3> targets)
        {
            if (!weapon || !AcheronSpriteSystem.CombinedSprite || !AcheronSpriteSystem.BladeSprite ||
                !AcheronSpriteSystem.ScabbardSprite)
                throw new InvalidOperationException("Weapon or loaded Acheron sprites unavailable.");
            var all = new HashSet<SpriteRenderer>();
            AddTree(all, weapon.mainWeapon);
            AddTree(all, weapon.subWeapon);
            AddBody(all, weapon.mainWeaponBody);
            AddBody(all, weapon.subWeaponBody);
            // The idle combined sprite may reside on either rig; don't assume the main hand.
            var main = weapon.mainWeaponBody ? weapon.mainWeaponBody.weaponSpriteRenderer : null;
            var sub = weapon.subWeaponBody ? weapon.subWeaponBody.weaponSpriteRenderer : null;
            if (Visible(main) && main.sprite == AcheronSpriteSystem.CombinedSprite) anchor = main;
            else if (Visible(sub) && sub.sprite == AcheronSpriteSystem.CombinedSprite) anchor = sub;
            else foreach (var r in all)
            {
                if (!Visible(r) || r.sprite != AcheronSpriteSystem.CombinedSprite ||
                    (weapon.mainWeaponBody && r == weapon.mainWeaponBody.weaponStencilRenderer) ||
                    (weapon.subWeaponBody && r == weapon.subWeaponBody.weaponStencilRenderer)) continue;
                anchor = r;
                break;
            }
            if (!anchor) throw new InvalidOperationException("Visible sheathed sword not found.");
            var actor = player ? player.TopdownActor : null;
            var body = actor ? actor.bodyRenderer : null;
            if (!Visible(body)) throw new InvalidOperationException("Visible actor body not found.");
            actorOrigin = player.transform.position;
            origin = anchor.transform.position;
            rotation = anchor.transform.rotation;
            scale = anchor.transform.lossyScale;
            sign = (scale.x < 0f) ^ anchor.flipX ? -1f : 1f;
            float ySign = anchor.flipY ? -1f : 1f;
            drawOffset = rotation * new Vector3(0f, -PullDistance * scale.y * ySign, 0f);
            order = anchor.sortingOrder;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader) throw new InvalidOperationException("Sprite shader unavailable.");
            material = new Material(shader) { name = "Acheron_UltimateWeapon_Material" };
            root = new GameObject("Acheron_UltimateWeaponVisual");
            root.SetActive(false);
            root.layer = anchor.gameObject.layer;
            root.transform.position = actorOrigin;
            // Promote only the detached cinematic rig. Child orders remain relative
            // to one another inside the group (body, blade, scabbard).
            var sourceGroup = actor.bodyWrapper ? actor.bodyWrapper : body.GetComponentInParent<SortingGroup>();
            int sourceLayer = sourceGroup ? sourceGroup.sortingLayerID : body.sortingLayerID;
            int sourceOrder = sourceGroup ? sourceGroup.sortingOrder : body.sortingOrder;
            var group = root.AddComponent<SortingGroup>();
            group.sortingLayerID = GetForegroundLayer(sourceLayer);
            group.sortingOrder = ForegroundSortingOrder;
            Debug.Log($"{Log} Foreground | Source: {SortingLayer.IDToName(sourceLayer)} ({sourceOrder}) | " +
                $"Visual: {group.sortingLayerName} ({group.sortingOrder})");
            bodyCopy = CopyBody(body);
            // Body facing follows the live controller's aim when it has a horizontal component.
            // The original weapon mirror is the fallback for a vertical aim.
            float facing = Mathf.Abs(aim.x) > 0.05f ? Mathf.Sign(aim.x) : sign;
            movement = new AcheronUltimateMovement(actorOrigin, aim, facing, targets);
            blade = CreatePart("Blade", AcheronSpriteSystem.CombinedSprite);
            sheath = CreatePart("Scabbard", AcheronSpriteSystem.ScabbardSprite);
            sheath.enabled = false;
            SetPose(blade, origin, 0f);
            SetPose(sheath, origin, 0f);
            all.Add(body);
            foreach (var r in all)
            {
                if (!r || r.forceRenderingOff) continue;
                hidden.Add(r);
                r.forceRenderingOff = true;
            }
            root.SetActive(true);
            try { afterimage = new AcheronUltimateAfterimage(root, material, bodyCopy, blade, sheath); }
            catch (Exception ex) { Debug.LogWarning($"{Log} Afterimage setup failed: {ex}"); }
            Debug.Log($"{Log} Begin | Anchor: {anchor.name} | Hidden: {hidden.Count} | Scale: {scale} | Order: {order}");
        }

        private static int GetForegroundLayer(int fallbackLayer)
        {
            int bestId = fallbackLayer;
            int bestValue = SortingLayer.GetLayerValueFromID(fallbackLayer);
            // Sorting layer IDs are arbitrary; compare their actual render priority.
            foreach (var layer in SortingLayer.layers)
            {
                if (layer.value <= bestValue) continue;
                bestId = layer.id;
                bestValue = layer.value;
            }
            return bestId;
        }

        private SpriteRenderer CreatePart(string name, Sprite sprite)
        {
            var obj = new GameObject(name);
            obj.layer = anchor.gameObject.layer;
            obj.transform.SetParent(root.transform, false);
            var r = obj.AddComponent<SpriteRenderer>();
            r.sharedMaterial = material;
            r.sprite = sprite;
            r.color = anchor.color;
            r.flipX = anchor.flipX;
            r.flipY = anchor.flipY;
            r.sortingLayerID = anchor.sortingLayerID;
            r.sortingOrder = order;
            return r;
        }

        private SpriteRenderer CopyBody(SpriteRenderer source)
        {
            var obj = new GameObject("Body");
            obj.layer = source.gameObject.layer;
            var t = obj.transform;
            t.SetParent(root.transform, false);
            t.localPosition = source.transform.position - actorOrigin;
            t.localRotation = source.transform.rotation;
            t.localScale = source.transform.lossyScale;
            var r = obj.AddComponent<SpriteRenderer>();
            r.sharedMaterial = material;
            r.sprite = source.sprite;
            r.color = source.color;
            r.flipX = source.flipX;
            r.flipY = source.flipY;
            r.drawMode = source.drawMode;
            if (source.drawMode != SpriteDrawMode.Simple) r.size = source.size;
            r.sortingLayerID = source.sortingLayerID;
            r.sortingOrder = source.sortingOrder;
            return r;
        }

        private void SetPose(SpriteRenderer r, Vector3 pos, float angle)
        {
            // All parts remain in original world-aligned local coordinates. The rig
            // handles translation and mirroring as a unit, including blade and sheath.
            var t = r.transform;
            t.localPosition = pos - actorOrigin;
            t.localRotation = Quaternion.AngleAxis(angle * sign, Vector3.forward) * rotation;
            t.localScale = scale;
        }

        private static float Ease(float time, float start, float end)
        {
            float t = Mathf.InverseLerp(start, end, time);
            return t * t * (3f - 2f * t);
        }

        private void LogPhase(int value, string name, float elapsed)
        {
            if (phase == value) return;
            phase = value;
            Debug.Log($"{Log} {name} | Elapsed: {elapsed:F3}s");
        }

        internal void Render(float elapsed)
        {
            if (disposed) return;
            if (!root || !anchor || !blade || !sheath || !bodyCopy) throw new InvalidOperationException("Visual rig lost.");
            movement.Sample(elapsed, out Vector3 position, out bool mirror);
            root.transform.position = position;
            root.transform.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
            if (elapsed < DrawStart || elapsed >= SheathEnd)
            {
                blade.sprite = AcheronSpriteSystem.CombinedSprite;
                blade.sortingOrder = order;
                sheath.enabled = false;
                SetPose(blade, origin, 0f);
                LogPhase(elapsed < DrawStart ? 0 : 8, elapsed < DrawStart ? "Sheathed" : "Resheathed", elapsed);
                RenderAfterimage(elapsed);
                return;
            }
            blade.sprite = AcheronSpriteSystem.BladeSprite;
            sheath.enabled = true;
            sheath.sortingOrder = order;
            float separation, angle, sheathAngle;
            Vector3 offset;
            if (elapsed < DrawEnd)
            {
                // Slide the red blade out beneath the sheath, then arc into ready pose.
                float pull = Ease(elapsed, DrawStart, 0.46f);
                float arc = Ease(elapsed, 0.46f, DrawEnd);
                separation = pull * (1f - arc);
                angle = -70f * arc;
                sheathAngle = 24f * arc;
                offset = drawOffset * separation;
                blade.sortingOrder = arc > 0.01f ? order + 1 : order - 1;
                LogPhase(1, "Draw", elapsed);
            }
            else if (elapsed < SheathStart)
            {
                // Static held poses between swings. Each swing crosses its damage time.
                blade.sortingOrder = order + 1;
                offset = Vector3.zero;
                sheathAngle = 24f;
                if (elapsed < 0.82f) { angle = -70f; LogPhase(2, "Drawn", elapsed); }
                else if (elapsed < 1.44f) { angle = Mathf.Lerp(-70f, 80f, Ease(elapsed, 0.82f, 1.18f)); LogPhase(3, "Swing 1", elapsed); }
                else if (elapsed < 2.09f) { angle = Mathf.Lerp(80f, -80f, Ease(elapsed, 1.44f, 1.86f)); LogPhase(4, "Swing 2", elapsed); }
                else if (elapsed < 2.72f) { angle = Mathf.Lerp(-80f, 90f, Ease(elapsed, 2.09f, 2.51f)); LogPhase(5, "Swing 3", elapsed); }
                else { angle = Mathf.Lerp(90f, -110f, Ease(elapsed, 2.82f, 3.18f)); LogPhase(6, "Final swing", elapsed); }
            }
            else
            {
                float align = Ease(elapsed, SheathStart, 4.23f);
                float insert = Ease(elapsed, 4.23f, SheathEnd);
                angle = -110f * (1f - align);
                sheathAngle = 24f * (1f - align);
                offset = drawOffset * align * (1f - insert);
                blade.sortingOrder = align >= 0.999f ? order - 1 : order + 1;
                LogPhase(7, "Sheathe", elapsed);
            }
            SetPose(blade, origin + offset, angle);
            SetPose(sheath, origin, sheathAngle);
            RenderAfterimage(elapsed);
        }

        private void RenderAfterimage(float elapsed)
        {
            if (afterimage == null) return;
            try { afterimage.Render(elapsed); }
            catch (Exception ex)
            {
                Debug.LogWarning($"{Log} Afterimage failed; motion retained: {ex}");
                ReleaseAfterimage();
            }
        }

        private void ReleaseAfterimage()
        {
            var effect = afterimage;
            afterimage = null;
            try { effect?.Dispose(); }
            catch (Exception ex) { Debug.LogWarning($"{Log} Afterimage cleanup failed: {ex}"); }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ReleaseAfterimage();
            // Disable immediately; Destroy itself is deferred to end of frame.
            try { if (root) { root.SetActive(false); Object.Destroy(root); } }
            finally
            {
                try { foreach (var r in hidden) if (r) r.forceRenderingOff = false; }
                finally { hidden.Clear(); if (material) Object.Destroy(material); }
            }
            Debug.Log($"{Log} Released");
        }
    }
}
