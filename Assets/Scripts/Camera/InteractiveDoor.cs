using System.Collections.Generic;
using UnityEngine;

/// <summary>A hinged door. Keep the frame outside this object's moving hierarchy.</summary>
[DisallowMultipleComponent]
public sealed class InteractiveDoor : MonoBehaviour
{
    public Transform doorLeaf;
    public Vector3 hingeLocalPosition;
    public float openAngle = 100f;
    [Min(0f)] public float liftDistance;
    public bool useInteractionBounds;
    public Bounds interactionBounds;
    [Min(1f)] public float degreesPerSecond = 180f;
    [Min(0.1f)] public float interactionDistance = 2.2f;

    static readonly List<InteractiveDoor> Doors = new List<InteractiveDoor>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDoors() { Doors.Clear(); }

    public static void RegisterLoadedDoors()
    {
        Doors.Clear();
        foreach (var door in Object.FindObjectsByType<InteractiveDoor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (door.isActiveAndEnabled) Doors.Add(door);
    }
    Quaternion closedRotation;
    Vector3 closedPosition;
    Bounds localBounds;
    float angle;
    bool initialized;
    public bool IsOpen { get; private set; }
    public bool IsMoving => !Mathf.Approximately(angle, IsOpen ? (liftDistance > 0f ? 100f : openAngle) : 0f);
    public Vector3 DoorwayCenter
    {
        get
        {
            Initialize();
            Vector3 center = closedPosition + closedRotation * Vector3.Scale(
                useInteractionBounds ? interactionBounds.center : localBounds.center, doorLeaf.localScale);
            return doorLeaf.parent ? doorLeaf.parent.TransformPoint(center) : center;
        }
    }

    void Awake() { Initialize(); }
    void OnEnable() { if (!Doors.Contains(this)) Doors.Add(this); }
    void OnDisable() { Doors.Remove(this); }

    void Initialize()
    {
        if (initialized) return;
        if (!doorLeaf) doorLeaf = transform;
        closedPosition = doorLeaf.localPosition;
        closedRotation = doorLeaf.localRotation;
        var filter = doorLeaf.GetComponent<MeshFilter>();
        localBounds = filter && filter.sharedMesh ? filter.sharedMesh.bounds : new Bounds(Vector3.up, new Vector3(1f, 2f, 0.2f));
        initialized = true;
    }

    public void Toggle() { Initialize(); IsOpen = !IsOpen; }

    public void RefreshClosedPose()
    {
        initialized = false;
        angle = 0f;
        IsOpen = false;
        Initialize();
    }

    void Update() { Advance(Time.deltaTime); }

    public void Advance(float deltaTime)
    {
        Initialize();
        float targetAngle = liftDistance > 0f ? 100f : openAngle;
        float next = Mathf.MoveTowards(angle, IsOpen ? targetAngle : 0f, degreesPerSecond * Mathf.Max(0f, deltaTime));
        if (Mathf.Approximately(next, angle)) return;
        Quaternion rotation = Quaternion.AngleAxis(next, Vector3.up);
        Vector3 pivot = closedPosition + closedRotation * Vector3.Scale(hingeLocalPosition, doorLeaf.localScale);
        Vector3 position = pivot + rotation * (closedPosition - pivot);
        Quaternion orientation = rotation * closedRotation;
        if (liftDistance > 0f)
        {
            position = closedPosition + Vector3.up * (liftDistance * next / 100f);
            orientation = closedRotation;
        }
        // A closing leaf waits for the player to leave its next occupied volume.
        if (!IsOpen && WouldOverlapPlayer(position, orientation)) return;
        angle = next;
        doorLeaf.SetLocalPositionAndRotation(position, orientation);
    }

    bool WouldOverlapPlayer(Vector3 position, Quaternion rotation)
    {
        var parent = doorLeaf.parent;
        Vector3 center = position + rotation * Vector3.Scale(localBounds.center, doorLeaf.localScale);
        if (parent) center = parent.TransformPoint(center);
        Vector3 scale = doorLeaf.lossyScale;
        Vector3 extents = Vector3.Scale(localBounds.extents, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        Quaternion worldRotation = parent ? parent.rotation * rotation : rotation;
        foreach (var collider in Physics.OverlapBox(center, extents + Vector3.one * 0.03f, worldRotation, ~0, QueryTriggerInteraction.Ignore))
            if (collider is CharacterController && collider.enabled) return true;
        return false;
    }

    public static InteractiveDoor FindNearest(CharacterController player)
    {
        Vector3 origin = player.bounds.center;
        InteractiveDoor best = null;
        float nearest = float.PositiveInfinity;
        foreach (var door in Doors)
        {
            if (!door || !door.isActiveAndEnabled) continue;
            door.Initialize();
            Bounds bounds = door.useInteractionBounds ? door.interactionBounds : door.localBounds;
            // Interaction belongs to the fixed doorway for both hinged and lifted
            // leaves. A rotated leaf can otherwise put the ray behind its doorjamb.
            var parent = door.doorLeaf.parent;
            Vector3 localOrigin = parent ? parent.InverseTransformPoint(origin) : origin;
            localOrigin = Quaternion.Inverse(door.closedRotation) * (localOrigin - door.closedPosition);
            Vector3 scale = door.doorLeaf.localScale;
            localOrigin = new Vector3(localOrigin.x / scale.x, localOrigin.y / scale.y, localOrigin.z / scale.z);
            Vector3 point = door.closedPosition + door.closedRotation * Vector3.Scale(bounds.ClosestPoint(localOrigin), scale);
            if (parent) point = parent.TransformPoint(point);
            float distance = Vector3.Distance(origin, point);
            if (distance > door.interactionDistance || distance >= nearest) continue;
            bool blocked = false;
            foreach (var hit in Physics.RaycastAll(origin, point - origin, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(player.transform) || hit.collider.transform == player.transform
                    || hit.collider.transform.IsChildOf(door.doorLeaf) || hit.collider.transform == door.doorLeaf) continue;
                blocked = true;
                break;
            }
            if (!blocked) { best = door; nearest = distance; }
        }
        return best;
    }
}
