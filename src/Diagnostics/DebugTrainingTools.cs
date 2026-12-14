using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

namespace SephiriaAcheronMod.Diagnostics
{
    public static class DebugTrainingTools
    {
        public const bool Enabled = true;

        private const string DummyPrefabName =
            "DamageDummy_Attack";

        private static readonly List<GameObject>
            spawnedDummies = new List<GameObject>();

        public static void OnUnitSpawned(UnitAvatar unit)
        {
            if (!Enabled || !NetworkServer.active)
                return;

            if (unit == null)
                return;

            if (unit.monsterType != EMonsterType.Dummy)
                return;

            if (unit.name != DummyPrefabName + "(Clone)")
                return;

            // Wait until the original dummy finishes spawning.
            unit.StartCoroutine(SpawnAdditionalDummies(unit));
        }

        private static IEnumerator SpawnAdditionalDummies(
            UnitAvatar original)
        {
            yield return null;

            if (!NetworkServer.active || original == null)
                yield break;

            var manager = NetworkManager.singleton;

            if (manager == null)
                yield break;

            GameObject prefab = null;

            foreach (var candidate in manager.spawnPrefabs)
            {
                if (candidate != null &&
                    candidate.name == DummyPrefabName &&
                    candidate.GetComponent<UnitAvatar>() != null)
                {
                    prefab = candidate;
                    break;
                }
            }

            if (prefab == null)
            {
                Debug.LogWarning(
                    "[AcheronMod][Training] " +
                    "Dummy prefab not found."
                );

                yield break;
            }

            Vector3 center = original.transform.position;

            SpawnDummy(
                prefab,
                center + new Vector3(-2f, 0f, 0f),
                "A"
            );

            SpawnDummy(
                prefab,
                center + new Vector3(2f, 0f, 0f),
                "B"
            );
        }

        private static void SpawnDummy(
            GameObject prefab,
            Vector3 position,
            string suffix)
        {
            var dummy = Object.Instantiate(
                prefab,
                position,
                Quaternion.identity
            );

            // Prevent recursive dummy spawning.
            dummy.name = "AcheronTestDummy_" + suffix;

            NetworkServer.Spawn(dummy);

            spawnedDummies.Add(dummy);

            Debug.Log(
                $"[AcheronMod][Training] " +
                $"Spawned: {dummy.name} | " +
                $"Position: {position}"
            );
        }

        public static void Cleanup()
        {
            if (NetworkServer.active)
            {
                foreach (var dummy in spawnedDummies)
                {
                    if (dummy != null)
                    {
                        NetworkServer.Destroy(dummy);
                    }
                }
            }

            spawnedDummies.Clear();
        }
    }
}