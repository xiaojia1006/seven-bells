using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Authored mesh splits for the sample's combined buildings; source FBX files stay intact.</summary>
public sealed class DoorModelCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Leaf
    {
        public Mesh mesh;
        public Vector3 hinge;
        public float lift;
        public float openAngle = 100f;
        public Bounds interactionBounds;
    }

    [Serializable]
    public sealed class Entry
    {
        public Mesh source;
        public Mesh frame;
        public Mesh visual;
        public Mesh floor;
        public Leaf[] leaves;
    }

    public Entry[] entries;
    static Dictionary<Mesh, Entry> lookup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        lookup = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void ConfigureLoadedScenes()
    {
        // Enter Play Mode can keep the scene alive, so sceneLoaded alone is insufficient.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded) ConfigureScene(scene);
        }
        InteractiveDoor.RegisterLoadedDoors();
        foreach (var player in UnityEngine.Object.FindObjectsByType<SimplePlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var interactor = player.GetComponent<PlayerDoorInteractor>();
            if (!interactor) interactor = player.gameObject.AddComponent<PlayerDoorInteractor>();
            interactor.enabled = player.enabled;
        }
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { ConfigureScene(scene); }

    public static int ConfigureScene(Scene scene)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<Mesh, Entry>();
            var catalog = Resources.Load<DoorModelCatalog>("WoodenDoorCatalog");
            if (!catalog || catalog.entries == null) return 0;
            foreach (var entry in catalog.entries)
                if (entry.source && entry.frame)
                {
                    lookup[entry.source] = entry;
                    lookup[entry.frame] = entry;
                }
        }
        int count = 0;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter.sharedMesh || !lookup.TryGetValue(filter.sharedMesh, out var entry)) continue;
            var renderer = filter.GetComponent<MeshRenderer>();
            if (filter.sharedMesh == entry.frame)
            {
                // Fast play mode and script reloads retain the installed frame. Refresh
                // its fixed floor without duplicating doors or resetting their open state.
                var existingFloor = SyncFloor(filter, renderer, entry.floor);
                if (existingFloor) IncludeInLODs(filter, existingFloor);
                DisableProxyCollisions(filter, entry);
                foreach (Transform child in filter.transform)
                    if (child.name == "InteractiveWoodenDoor") EnsureDoorCollider(child.gameObject);
                continue;
            }
            var sourceMesh = filter.sharedMesh;
            filter.sharedMesh = entry.frame;
            // Preserve the collision tool's empty vegetation submeshes.
            foreach (var collider in filter.GetComponentsInChildren<MeshCollider>(true))
            {
                var marker = collider.GetComponent<GeneratedSceneCollision>();
                if (collider.sharedMesh == sourceMesh) collider.sharedMesh = entry.frame;
                else if (marker && marker.source == filter && collider.sharedMesh
                    && collider.sharedMesh.subMeshCount == entry.frame.subMeshCount)
                {
                    var collisionFrame = Instantiate(entry.frame);
                    collisionFrame.name = entry.frame.name + "_SolidOnly";
                    for (int i = 0; i < collisionFrame.subMeshCount; i++)
                        if (collider.sharedMesh.GetIndexCount(i) == 0)
                            collisionFrame.SetTriangles(Array.Empty<int>(), i, false);
                    collider.sharedMesh = collisionFrame;
                    var owner = collider.gameObject.AddComponent<DoorCollisionMeshOwner>();
                    owner.mesh = collisionFrame;
                }
            }
            DisableProxyCollisions(filter, entry);
            if (!renderer) continue;
            // A fresh renderer also works when the imported renderer was statically batched.
            var frameObject = new GameObject("DoorFrameGeometry");
            frameObject.layer = filter.gameObject.layer;
            frameObject.transform.SetParent(filter.transform, false);
            frameObject.AddComponent<MeshFilter>().sharedMesh = entry.visual ? entry.visual : entry.frame;
            var frameRenderer = frameObject.AddComponent<MeshRenderer>();
            frameRenderer.sharedMaterials = renderer.sharedMaterials;
            frameRenderer.shadowCastingMode = renderer.shadowCastingMode;
            frameRenderer.receiveShadows = renderer.receiveShadows;
            frameRenderer.lightProbeUsage = renderer.lightProbeUsage;
            frameRenderer.reflectionProbeUsage = renderer.reflectionProbeUsage;
            frameRenderer.lightmapIndex = renderer.lightmapIndex;
            frameRenderer.lightmapScaleOffset = renderer.lightmapScaleOffset;
            frameRenderer.realtimeLightmapIndex = renderer.realtimeLightmapIndex;
            frameRenderer.realtimeLightmapScaleOffset = renderer.realtimeLightmapScaleOffset;
            frameRenderer.enabled = renderer.enabled;
            renderer.enabled = false;
            var movingRenderers = new List<Renderer>();
            if (entry.floor)
            {
                var floorRenderer = SyncFloor(filter, renderer, entry.floor);
                // Keep the fixed floor at every LOD, just like the moving door.
                movingRenderers.Add(floorRenderer);
            }
            foreach (var leaf in entry.leaves ?? Array.Empty<Leaf>())
            {
                var go = new GameObject("InteractiveWoodenDoor");
                go.layer = filter.gameObject.layer;
                go.transform.SetParent(filter.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = leaf.mesh;
                var movingRenderer = go.AddComponent<MeshRenderer>();
                movingRenderer.sharedMaterials = renderer.sharedMaterials;
                movingRenderer.shadowCastingMode = renderer.shadowCastingMode;
                movingRenderer.receiveShadows = renderer.receiveShadows;
                movingRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                // Imported buildings may be mirrored. A convex mesh retains the proper
                // collision volume under negative scale, unlike BoxCollider.
                EnsureDoorCollider(go);
                var door = go.AddComponent<InteractiveDoor>();
                door.doorLeaf = go.transform;
                door.hingeLocalPosition = leaf.hinge;
                door.openAngle = leaf.openAngle;
                door.liftDistance = leaf.lift;
                door.interactionBounds = leaf.interactionBounds;
                door.useInteractionBounds = true;
                door.interactionDistance = leaf.lift > 0f ? 3f : 2.2f;
                door.RefreshClosedPose();
                movingRenderers.Add(movingRenderer);
                count++;
            }
            var lodGroup = filter.GetComponentInParent<LODGroup>();
            if (lodGroup)
            {
                var lods = lodGroup.GetLODs();
                for (int i = 0; i < lods.Length; i++)
                {
                    var renderers = new List<Renderer>(lods[i].renderers);
                    for (int r = 0; r < renderers.Count; r++)
                        if (renderers[r] == renderer) renderers[r] = frameRenderer;
                    renderers.AddRange(movingRenderers);
                    lods[i].renderers = renderers.ToArray();
                }
                lodGroup.SetLODs(lods);
                lodGroup.RecalculateBounds();
            }
        }
        RemoveDuplicateLeaves(scene);
        Physics.SyncTransforms();
        DoorApproachRepair.Install(scene);
        return count;
    }

    static void RemoveDuplicateLeaves(Scene scene)
    {
        var installed = new List<InteractiveDoor>();
        foreach (var root in scene.GetRootGameObjects())
        foreach (var door in root.GetComponentsInChildren<InteractiveDoor>())
        {
            if (door.name != "InteractiveWoodenDoor" || !door.isActiveAndEnabled) continue;
            InteractiveDoor duplicate = null;
            var b = door.interactionBounds;
            Vector3 normal = door.transform.parent.TransformVector(b.size.x >= b.size.z ? Vector3.forward : Vector3.right).normalized;
            foreach (var other in installed)
            {
                if (!other.isActiveAndEnabled || Vector3.Distance(other.DoorwayCenter, door.DoorwayCenter) > .06f) continue;
                var ob = other.interactionBounds;
                if (Mathf.Abs(ob.size.y - b.size.y) > .15f || Mathf.Abs(Mathf.Max(ob.size.x, ob.size.z) - Mathf.Max(b.size.x, b.size.z)) > .1f) continue;
                Vector3 on = other.transform.parent.TransformVector(ob.size.x >= ob.size.z ? Vector3.forward : Vector3.right).normalized;
                if (Mathf.Abs(Vector3.Dot(normal, on)) > .99f) { duplicate = other; break; }
            }
            if (duplicate)
            {
                // A facade and its assembled tower can contain the very same door.
                // Keep one physical leaf, preferring the complete building's entry.
                if (door.transform.parent.Find("DoorInteriorFloor") && !duplicate.transform.parent.Find("DoorInteriorFloor"))
                    duplicate.gameObject.SetActive(false);
                else { door.gameObject.SetActive(false); continue; }
            }
            installed.Add(door);
        }
    }

    static MeshRenderer SyncFloor(MeshFilter source, MeshRenderer renderer, Mesh floor)
    {
        if (!renderer) return null;
        var existing = source.transform.Find("DoorInteriorFloor");
        if (!floor)
        {
            if (existing) existing.gameObject.SetActive(false);
            return null;
        }
        var go = existing ? existing.gameObject : new GameObject("DoorInteriorFloor");
        if (!existing) go.transform.SetParent(source.transform, false);
        go.SetActive(true); go.layer = source.gameObject.layer;
        var filter = go.GetComponent<MeshFilter>();
        if (!filter) filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = floor;
        var visual = go.GetComponent<MeshRenderer>();
        if (!visual) visual = go.AddComponent<MeshRenderer>();
        visual.sharedMaterials = renderer.sharedMaterials;
        visual.shadowCastingMode = renderer.shadowCastingMode;
        visual.receiveShadows = renderer.receiveShadows;
        var collider = go.GetComponent<MeshCollider>();
        if (!collider) collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = floor;
        return visual;
    }

    static void DisableProxyCollisions(MeshFilter filter, Entry entry)
    {
        // The detailed frame owns building collision at every visual LOD. Coarse
        // meshes and shadow proxies can retain triangles across the doorway.
        if (entry.leaves != null && entry.leaves.Length > 0) return;
        foreach (var collider in filter.GetComponentsInChildren<MeshCollider>(true))
        {
            var marker = collider.GetComponent<GeneratedSceneCollision>();
            if (collider.transform == filter.transform || (marker && marker.source == filter))
                collider.enabled = false;
        }
    }

    static void EnsureDoorCollider(GameObject go)
    {
        var old = go.GetComponent<BoxCollider>();
        if (old) { old.enabled = false; if (Application.isPlaying) Destroy(old); else DestroyImmediate(old); }
        if (go.GetComponent<MeshCollider>()) return;
        var filter = go.GetComponent<MeshFilter>();
        if (!filter || !filter.sharedMesh) return;
        var mesh = DoorCollisionBox(filter.sharedMesh.bounds);
        var collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh; collider.convex = true;
        go.AddComponent<DoorCollisionMeshOwner>().mesh = mesh;
    }

    internal static void IncludeInLODs(MeshFilter source, Renderer renderer)
    {
        var group = source.GetComponentInParent<LODGroup>();
        if (!group) return;
        var lods = group.GetLODs();
        for (int i = 0; i < lods.Length; i++)
        {
            var list = new List<Renderer>(lods[i].renderers);
            if (!list.Contains(renderer)) list.Add(renderer);
            lods[i].renderers = list.ToArray();
        }
        group.SetLODs(lods); group.RecalculateBounds();
    }

    static Mesh DoorCollisionBox(Bounds bounds)
    {
        var size = bounds.size;
        bounds.size = new Vector3(Mathf.Max(.08f, size.x), Mathf.Max(.08f, size.y), Mathf.Max(.08f, size.z));
        var a = bounds.min; var b = bounds.max;
        var mesh = new Mesh { name = "DoorCollisionVolume" };
        mesh.vertices = new[] { new Vector3(a.x,a.y,a.z), new Vector3(b.x,a.y,a.z), new Vector3(b.x,b.y,a.z), new Vector3(a.x,b.y,a.z),
            new Vector3(a.x,a.y,b.z), new Vector3(b.x,a.y,b.z), new Vector3(b.x,b.y,b.z), new Vector3(a.x,b.y,b.z) };
        mesh.triangles = new[] {0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,0,4,7,0,7,3,1,2,6,1,6,5};
        mesh.RecalculateBounds(); return mesh;
    }
}

// Owns only the transient collision copy, never the generated catalog assets.
sealed class DoorCollisionMeshOwner : MonoBehaviour
{
    public Mesh mesh;
    void OnDestroy() { if (mesh) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } }
}
