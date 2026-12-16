using System;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using SephiriaAcheronMod.Weapons;
using SephiriaAcheronMod.Visuals;

namespace SephiriaAcheronMod.Combat
{
    public static class AcheronUltimateSequenceSystem
    {
        private const string HarmonyId = "kor-jasonkim.acheron-weapon.ultimate-sequence";
        private const string Log = "[AcheronMod][UltimateSequence]";
        internal const float Duration = 4.5f;
        private static readonly float[] HitTimes = { 1f, 1.65f, 2.3f, AcheronUltimateColorSystem.ImpactAt };
        private static readonly int[] HitWeights = { 20, 20, 20, 40 };
        private static Harmony harmony;
        private static AcheronUltimateSequenceDriver active;

        public static void Install()
        {
            if (harmony != null) return;
            var instance = new Harmony(HarmonyId);
            try
            {
                foreach (string method in new[] { "AttackButtonDown", "SubAttackButtonDown", "ReloadButtonDown", "CastButtonDownServerside" })
                {
                    var original = AccessTools.Method(typeof(WeaponControllerSimple), method);
                    if (original == null) throw new MissingMethodException(typeof(WeaponControllerSimple).Name, method);
                    instance.Patch(original, prefix: new HarmonyMethod(typeof(AcheronUltimateSequenceSystem), nameof(BeforeAttackInput)));
                }
                HorayModAPI.OnStartSessionServerside += ResetSession;
                HorayModAPI.OnUnitDespawnedServerside += OnUnitDespawned;
                SceneManager.activeSceneChanged += OnSceneChanged;
                harmony = instance;
                AcheronUltimateDamageParticlePatch.Install();
                Debug.Log($"{Log} Installed | Duration: {Duration:F2}s | Single-player prototype");
            }
            catch (Exception ex)
            {
                AcheronUltimateDamageParticlePatch.Cleanup();
                instance.UnpatchAll(HarmonyId);
                harmony = null;
                HorayModAPI.OnStartSessionServerside -= ResetSession;
                HorayModAPI.OnUnitDespawnedServerside -= OnUnitDespawned;
                SceneManager.activeSceneChanged -= OnSceneChanged;
                Debug.LogError($"{Log} Install failed: {ex}");
            }
        }

        private static bool BeforeAttackInput(WeaponControllerSimple __instance)
        {
            return active == null || __instance.unitAvatar != active.Owner;
        }

        public static bool IsActive(PlayerAvatar player)
        {
            return active != null && active.Owner == player;
        }

        internal static bool IsSinglePlayer(PlayerAvatar player)
        {
            return NetworkServer.active && NetworkClient.active && player != null
                && player.isServer && player.isClient && player.isLocalPlayer
                && NetworkServer.connections.Count == 1;
        }

        public static bool TryBegin(PlayerAvatar player)
        {
            if (harmony == null || active != null || !IsSinglePlayer(player)
                || player.IsDead || !player.CanMove || player.canMoveCount != 0 || player.blockMoveByInput != 0
                || Time.timeScale <= 0f)
            {
                Debug.LogWarning($"{Log} Start rejected | Active: {active != null} | SinglePlayer: {IsSinglePlayer(player)} | TimeScale: {Time.timeScale:F3}");
                return false;
            }
            var controller = player.GetComponent<WeaponControllerSimple>();
            if (controller == null || controller.currentWeapon == null
                || controller.currentWeapon.entityId != WeaponRegistry.AcheronId
                || controller.currentWeaponSwing != -1 || controller.IsCastAnimationRunning)
                return false;

            AcheronUltimateSequenceDriver driver = null;
            try
            {
                driver = player.gameObject.AddComponent<AcheronUltimateSequenceDriver>();
                active = driver;
                driver.Begin(player, controller);
                return true;
            }
            catch (Exception ex)
            {
                if (driver != null) driver.Finish("Start exception");
                Debug.LogError($"{Log} Start failed: {ex}");
                return false;
            }
        }

        internal static void Release(AcheronUltimateSequenceDriver driver)
        {
            if (active == driver) active = null;
        }

        internal static void RunPhases(float elapsed, ref int next, AcheronUltimateSequenceDriver driver)
        {
            while (next < HitTimes.Length && elapsed >= HitTimes[next] && !driver.Finished)
            {
                int index = next++;
                Debug.Log($"{Log} Phase | Hit: {index + 1}/4 | Weight: {HitWeights[index]}% | Elapsed: {elapsed:F3}s");
                driver.ApplyHit(index, HitWeights[index]);
            }
        }

        public static void Cancel(string reason)
        {
            if (active != null) active.Finish(reason);
        }
        private static void ResetSession(bool _) => Cancel("Session started");
        private static void OnUnitDespawned(UnitAvatar unit)
        {
            if (active != null && active.Owner == unit) Cancel("Owner despawned");
        }
        private static void OnSceneChanged(Scene oldScene, Scene newScene) => Cancel("Scene changed");

        public static void Cleanup()
        {
            Cancel("Mod unloaded");
            AcheronUltimateDamageParticlePatch.Cleanup();
            HorayModAPI.OnStartSessionServerside -= ResetSession;
            HorayModAPI.OnUnitDespawnedServerside -= OnUnitDespawned;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
        }
    }

    public sealed class AcheronUltimateSequenceDriver : MonoBehaviour
    {
        private const string Log = "[AcheronMod][UltimateSequence]";
        internal PlayerAvatar Owner { get; private set; }
        private WeaponControllerSimple controller;
        private WeaponSimple weapon;
        private float previousTimeScale;
        private float startedAt;
        private bool ownsFreeze, ownsMoveLock, ownsInvulnerability;
        private bool started, finished;
        private int nextPhase;
        private UltimateSystem.AttackPlan attackPlan;
        private AcheronUltimateWeaponVisual weaponVisual;
        private AcheronUltimateColorSystem colorVisual;
        private AcheronUltimateDomainFx domainVisual;
        private AcheronUltimateSlashFx slashVisual;
        private AcheronUltimateFinalFx finalVisual;
        internal bool Finished => finished;

        internal void ApplyHit(int index, int weight)
        {
            // No change to damage logic: only notify visuals about successful hits 1-3.
            System.Action<Vector3> onHit = null;
            if (index < 3 && slashVisual != null)
                onHit = position => slashVisual?.ShowBloom(position, Time.realtimeSinceStartup - startedAt);
            attackPlan.ApplyHit(index, weight, onHit);
        }

        internal void Begin(PlayerAvatar player, WeaponControllerSimple wc)
        {
            Owner = player;
            controller = wc;
            weapon = wc.currentWeapon;
            previousTimeScale = Time.timeScale;
            startedAt = Time.realtimeSinceStartup;
            attackPlan = UltimateSystem.Prepare(player);
            startedAt = Time.realtimeSinceStartup;

            // Clear held basic attack and pending attack triggers; do not change the sheath state.
            wc.AttackButtonUp();
            wc.ResetAnimationTrigger(AnimHashContainer.Instance.AttackHash);
            wc.ResetAnimationTrigger(AnimHashContainer.Instance.DashAttackHash);
            player.StartInvulnerable();
            ownsInvulnerability = true;
            player.CanMove = false;
            ownsMoveLock = true;
            Time.timeScale = 0f;
            ownsFreeze = true;
            started = true;
            var targetPositions = new System.Collections.Generic.List<Vector3>();
            foreach (var snapshot in attackPlan.Targets)
                if (snapshot.Target != null) targetPositions.Add(snapshot.Target.transform.position);
            weaponVisual = AcheronUltimateWeaponVisual.TryCreate(player, weapon,
                (Vector2)(wc.aimedPositionClientside - player.transform.position), targetPositions);
            colorVisual = AcheronUltimateColorSystem.TryCreate(player,
                weaponVisual != null ? weaponVisual.WaveOrigin : player.transform.position);
            domainVisual = AcheronUltimateDomainFx.TryCreate(player,
                weaponVisual != null ? weaponVisual.WaveOrigin : player.transform.position);
            slashVisual = AcheronUltimateSlashFx.TryCreate(player, weaponVisual);
            finalVisual = AcheronUltimateFinalFx.TryCreate(player, weaponVisual);
            // The first frame must start after loading the shader and setting up visuals.
            startedAt = Time.realtimeSinceStartup;
            Debug.Log($"{Log} Begin | TimeScale: {previousTimeScale:F3} -> {Time.timeScale:F3} | Invulnerable: {player.IsInvulnerable} | CanMove: {player.CanMove}");
        }

        private void Update()
        {
            if (!started || finished) return;
            try
            {
                if (!AcheronUltimateSequenceSystem.IsSinglePlayer(Owner) || Owner.IsDead
                    || controller == null || controller.currentWeapon != weapon || weapon == null)
                {
                    Finish("Owner/session/weapon changed");
                    return;
                }
                // Do not fight another system that explicitly resumes the game.
                if (Time.timeScale != 0f)
                {
                    Finish("TimeScale changed externally");
                    return;
                }
                if (Owner.CanMove || !Owner.IsInvulnerable)
                {
                    Finish("Protection changed externally");
                    return;
                }
                float elapsed = Time.realtimeSinceStartup - startedAt;
                // Presentation failure must not interrupt the already-tested attack plan.
                if (weaponVisual != null)
                {
                    try { weaponVisual.Render(elapsed); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"{Log} Weapon visual failed: {ex}");
                        ReleaseWeaponVisual();
                    }
                }
                if (colorVisual != null)
                {
                    try { colorVisual.Render(elapsed); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"{Log} Color visual failed: {ex}");
                        ReleaseColorVisual();
                    }
                }
                if (domainVisual != null)
                {
                    try { domainVisual.Render(elapsed); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"{Log} Domain visual failed: {ex}");
                        ReleaseDomainVisual();
                    }
                }
                if (slashVisual != null)
                {
                    try { slashVisual.Render(elapsed); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"{Log} Slash visual failed: {ex}");
                        ReleaseSlashVisual();
                    }
                }
                if (finalVisual != null)
                {
                    try { finalVisual.Render(elapsed); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"{Log} Final visual failed: {ex}");
                        ReleaseFinalVisual();
                    }
                }
                AcheronUltimateSequenceSystem.RunPhases(elapsed, ref nextPhase, this);
                if (elapsed >= AcheronUltimateSequenceSystem.Duration) Finish("Completed");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{Log} Update failed: {ex}");
                Finish("Update exception");
            }
        }

        private void ReleaseWeaponVisual()
        {
            var visual = weaponVisual;
            weaponVisual = null;
            try { visual?.Dispose(); }
            catch (Exception ex) { Debug.LogWarning($"{Log} Visual cleanup failed: {ex}"); }
        }

        private void ReleaseColorVisual()
        {
            var visual = colorVisual;
            colorVisual = null;
            try { visual?.Dispose(); }
            catch (Exception ex) { Debug.LogWarning($"{Log} Color cleanup failed: {ex}"); }
        }

        private void ReleaseDomainVisual()
        {
            var visual = domainVisual;
            domainVisual = null;
            try { visual?.Dispose(); }
            catch (Exception ex) { Debug.LogWarning($"{Log} Domain cleanup failed: {ex}"); }
        }

        private void ReleaseSlashVisual()
        {
            var visual = slashVisual;
            slashVisual = null;
            try { visual?.Dispose(); }
            catch (Exception ex) { Debug.LogWarning($"{Log} Slash cleanup failed: {ex}"); }
        }

        private void ReleaseFinalVisual()
        {
            var visual = finalVisual;
            finalVisual = null;
            try { visual?.Dispose(); }
            catch (Exception ex) { Debug.LogWarning($"{Log} Final visual cleanup failed: {ex}"); }
        }

        internal void Finish(string reason)
        {
            if (finished) return;
            finished = true;
            ReleaseFinalVisual();
            ReleaseSlashVisual();
            ReleaseDomainVisual();
            ReleaseColorVisual();
            ReleaseWeaponVisual();
            try { attackPlan?.Close(reason); }
            catch (Exception ex) { Debug.LogError($"{Log} Attack cleanup failed: {ex}"); }
            // Each resource is released independently even if another release throws.
            try
            {
                if (ownsFreeze && Time.timeScale == 0f) Time.timeScale = previousTimeScale;
            }
            finally
            {
                ownsFreeze = false;
                try
                {
                    if (Owner != null && ownsMoveLock) Owner.CanMove = true;
                }
                catch (Exception ex) { Debug.LogError($"{Log} Movement restore failed: {ex}"); }
                finally { ownsMoveLock = false; }
                try
                {
                    if (Owner != null && ownsInvulnerability) Owner.StopInvulnerable();
                }
                catch (Exception ex) { Debug.LogError($"{Log} Invulnerability restore failed: {ex}"); }
                finally { ownsInvulnerability = false; }
                AcheronUltimateSequenceSystem.Release(this);
                Debug.Log($"{Log} End | Reason: {reason} | Elapsed: {Time.realtimeSinceStartup - startedAt:F3}s | TimeScale: {Time.timeScale:F3} | Invulnerable: {(Owner != null && Owner.IsInvulnerable)} | CanMove: {(Owner != null && Owner.CanMove)}");
                if (this != null) Destroy(this);
            }
        }
        private void OnDisable() => Finish("Driver disabled");
        private void OnDestroy() => Finish("Driver destroyed");
    }
}
