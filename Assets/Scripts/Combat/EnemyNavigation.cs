using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FantasyKingdom.Combat
{
    /// <summary>A local, asynchronously built navigation surface using the scene's actual colliders.</summary>
    public sealed class EnemyNavigation : MonoBehaviour
    {
        NavMeshData data;
        NavMeshDataInstance instance;
        readonly List<DoorObstacle> doors = new List<DoorObstacle>();
        struct DoorObstacle { public InteractiveDoor door; public NavMeshObstacle obstacle; }
        IEnumerator Start()
        {
            // Runtime door installation and combatant binding finish before source collection.
            yield return null; yield return null;
            if (EnemyBrain.All.Count == 0) yield break;
            foreach (var door in FindObjectsByType<InteractiveDoor>())
            {
                Transform leaf = door.doorLeaf ? door.doorLeaf : door.transform;
                var obstacle = leaf.GetComponent<NavMeshObstacle>();
                if (!obstacle) obstacle = leaf.gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                var filter = leaf.GetComponent<MeshFilter>();
                var bounds = filter && filter.sharedMesh ? filter.sharedMesh.bounds : new Bounds(Vector3.up, new Vector3(1f, 2f, .2f));
                obstacle.center = bounds.center; obstacle.size = bounds.size + new Vector3(.05f, 0f, .05f);
                obstacle.carving = true; obstacle.carveOnlyStationary = false; obstacle.enabled = !door.IsOpen;
                doors.Add(new DoorObstacle { door = door, obstacle = obstacle });
            }
            var first = EnemyBrain.All[0];
            if (!first) yield break;
            if (NavMesh.SamplePosition(first.transform.position, out _, 2f, NavMesh.AllAreas)) yield break;
            var area = new Bounds(first.transform.position, new Vector3(80f, 30f, 80f));
            foreach (var enemy in EnemyBrain.All) if (enemy) area.Encapsulate(new Bounds(enemy.transform.position, new Vector3(80f, 30f, 80f)));
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            foreach (var enemy in EnemyBrain.All) if (enemy) markups.Add(new NavMeshBuildMarkup { root = enemy.transform, ignoreFromBuild = true });
            foreach (var player in FindObjectsByType<SimplePlayerController>())
                markups.Add(new NavMeshBuildMarkup { root = player.transform, ignoreFromBuild = true });
            foreach (var door in doors)
                markups.Add(new NavMeshBuildMarkup { root = door.door.doorLeaf ? door.door.doorLeaf : door.door.transform, ignoreFromBuild = true });
            Physics.SyncTransforms();
            NavMeshBuilder.CollectSources(area, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            if (sources.Count == 0) yield break;
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = .4f; settings.agentHeight = 2.6f; settings.agentClimb = .3f; settings.agentSlope = 45f;
            settings.overrideVoxelSize = true; settings.voxelSize = .12f;
            data = new NavMeshData(settings.agentTypeID);
            var operation = NavMeshBuilder.UpdateNavMeshDataAsync(data, settings, sources, area);
            yield return operation;
            if (data) instance = NavMesh.AddNavMeshData(data);
        }
        void Update()
        {
            foreach (var pair in doors)
                if (pair.door && pair.obstacle) pair.obstacle.enabled = !pair.door.IsOpen;
        }
        void OnDestroy() { if (instance.valid) instance.Remove(); if (data) Destroy(data); }
    }
}
