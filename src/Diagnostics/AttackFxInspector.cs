using System;
using UnityEngine;

namespace SephiriaAcheronMod.Diagnostics
{
    public static class AttackFxInspector
    {
        private const string LogPrefix =
            "[AcheronMod][AttackFx]";

        public static void Inspect()
        {
            try
            {
                var entity =
                    WeaponDatabase.FindWeaponById(405);

                var weapon = entity.mainWeaponPrefab
                    .GetComponent<WeaponSimple_Katana>();

                InspectAnimation(
                    "Basic[0]", weapon.basicComboAttacks[0]);

                InspectAnimation(
                    "Basic[1]", weapon.basicComboAttacks[1]);

                InspectAnimation(
                    "Dash[0]", weapon.dashAttacks[0]);

                Debug.Log(
                    $"{LogPrefix} Inspection completed.");
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"{LogPrefix} Inspection failed: {exception}");
            }
        }

        private static void InspectAnimation(
            string label, NewWeaponFireData data)
        {
            Debug.Log($"{LogPrefix} --- {label} ---");

            if (data == null || data.swingFxPrefab == null)
                return;

            var fx = data.swingFxPrefab
                .GetComponent<SpriteFx>();

            if (fx == null || fx.animator2D == null)
                return;

            var animator = fx.animator2D;
            var animationSet = animator.currentSet;

            Debug.Log(
                $"{LogPrefix} Prefab: {fx.name} | " +
                $"Speed: {fx.animationSpeed} | " +
                $"AutoDespawn: {fx.automaticallyDespawnOnExit} | " +
                $"SubAnimators: {fx.subAnimator2D.Length}");

            if (animator is Animator2D_SpriteRenderer renderer)
            {
                var material = renderer.defaultMaterial;

                if (material != null)
                {
                    Debug.Log(
                        $"{LogPrefix} Default material: " +
                        $"{material.name} | " +
                        $"Shader: {material.shader.name}");
                }
            }

            if (animationSet == null)
                return;

            Debug.Log(
                $"{LogPrefix} AnimationSet: {animationSet.name}");

            foreach (var state in animationSet.sprites)
            {
                Debug.Log(
                    $"{LogPrefix} State: {state.state} | " +
                    $"FPS: {state.fps} | " +
                    $"Repeat: {state.repeat} | " +
                    $"Keyframes: {state.timeline.Count}");

                foreach (var frame in state.timeline)
                {
                    var sprite = frame.sprite;

                    if (sprite == null)
                    {
                        Debug.Log(
                            $"{LogPrefix} Frame {frame.frameIdx}: None");

                        continue;
                    }

                    Debug.Log(
                        $"{LogPrefix} Frame {frame.frameIdx}: " +
                        $"{sprite.name} | " +
                        $"Size: {sprite.rect.width}x" +
                        $"{sprite.rect.height} | " +
                        $"PPU: {sprite.pixelsPerUnit} | " +
                        $"Pivot: {sprite.pivot}");
                }

                foreach (var frameEvent in state.frameEvents)
                {
                    foreach (var animationEvent in frameEvent.events)
                    {
                        Debug.Log(
                            $"{LogPrefix} Event frame " +
                            $"{frameEvent.frame}: " +
                            $"{animationEvent.componentName}." +
                            $"{animationEvent.methodName}");
                    }
                }

                Debug.Log(
                    $"{LogPrefix} Sound events: " +
                    $"{state.soundEvents.Count} | " +
                    $"Transform attributes: " +
                    $"{state.transformAttributes.Count}");
            }
        }
    }
}