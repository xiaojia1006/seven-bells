using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Third-person orbit camera with collision and exclusive camera ownership.</summary>
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(100)]
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Follow")]
    public Transform target;
    public float height = 1.55f;
    public float followSmooth = 12f;
    public float distance = 4f;
    public float minDistance = 1.2f;
    public float maxDistance = 8f;

    [Header("Orbit")]
    public float yawSensitivity = 3f;
    public float pitchSensitivity = 2.5f;
    public float minPitch = -30f;
    public float maxPitch = 65f;
    public float fieldOfView = 60f;
    public float initialPitch = 15f;

    [Header("Collision")]
    public LayerMask collisionMask = ~0;
    public float collisionRadius = 0.25f;
    public float collisionRecoveryTime = 0.12f;

    [Header("Cursor")]
    public bool lockCursorOnStart = true;

    float yaw, pitch, actualDistance, distanceVelocity;
    Vector3 smoothPivot, pivotVelocity;
    Transform previousTarget;
    Transform playerRoot;
    Camera viewCamera;
    CinemachineBrain brain;
    bool ownsCamera, brainWasEnabled;
    float previousNearClip, previousFieldOfView;
    bool previousPhysicalCamera;
    CursorLockMode previousCursorLock;
    bool previousCursorVisible;
    UniversalAdditionalCameraData cameraData;
    AntialiasingMode previousAntialiasing;

    Vector3 Pivot => target.position + Vector3.up * height;

    void OnEnable()
    {
        viewCamera = GetComponent<Camera>();
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousTarget = null;
    }

    void AcquireCamera()
    {
        previousNearClip = viewCamera.nearClipPlane;
        previousFieldOfView = viewCamera.fieldOfView;
        previousPhysicalCamera = viewCamera.usePhysicalProperties;
        viewCamera.usePhysicalProperties = false;
        viewCamera.nearClipPlane = 0.1f;
        viewCamera.fieldOfView = Mathf.Clamp(fieldOfView, 20f, 100f);
        brain = GetComponent<CinemachineBrain>();
        if (brain)
        {
            brainWasEnabled = brain.enabled;
            brain.enabled = false; // Only one controller may write the physical camera.
        }
        cameraData = GetComponent<UniversalAdditionalCameraData>();
        if (cameraData)
        {
            previousAntialiasing = cameraData.antialiasing;
            // Fantasy Kingdom's HDR lighting requires its exposure and tonemapping volumes.
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }
        ownsCamera = true;
        if (lockCursorOnStart) SetCursorLocked(true);
    }

    void ReleaseCamera()
    {
        if (!ownsCamera) return;
        if (brain) brain.enabled = brainWasEnabled;
        viewCamera.usePhysicalProperties = previousPhysicalCamera;
        viewCamera.fieldOfView = previousFieldOfView;
        viewCamera.nearClipPlane = previousNearClip;
        if (cameraData) cameraData.antialiasing = previousAntialiasing;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        ownsCamera = false;
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void LateUpdate()
    {
        if (!target)
        {
            ReleaseCamera();
            previousTarget = null;
            return;
        }
        if (!ownsCamera) AcquireCamera();
        float minimum = Mathf.Max(0.1f, minDistance);
        distance = Mathf.Clamp(distance, minimum, Mathf.Max(minimum, maxDistance));
        if (previousTarget != target)
        {
            previousTarget = target;
            var player = target.GetComponentInParent<SimplePlayerController>();
            playerRoot = player ? player.transform : target;
            yaw = target.eulerAngles.y;
            pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);
            smoothPivot = Pivot;
            pivotVelocity = Vector3.zero;
            actualDistance = distance;
            distanceVelocity = 0f;
        }

        Vector2 look = Vector2.zero;
        float scroll = 0f;
#if ENABLE_INPUT_SYSTEM
        if (Application.isFocused)
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
            if (Mouse.current != null)
            {
                if (Mouse.current.rightButton.wasPressedThisFrame) SetCursorLocked(true);
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    look = Mouse.current.delta.ReadValue() * 0.1f;
                    scroll = Mouse.current.scroll.ReadValue().y * 0.002f;
                }
            }
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Application.isFocused)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) SetCursorLocked(false);
            if (Input.GetMouseButtonDown(1)) SetCursorLocked(true);
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
                scroll = Input.mouseScrollDelta.y * 0.24f;
            }
        }
#endif
        yaw = Mathf.Repeat(yaw + look.x * yawSensitivity, 360f);
        pitch = Mathf.Clamp(pitch - look.y * pitchSensitivity, minPitch, maxPitch);
        distance = Mathf.Clamp(distance - scroll, minimum, Mathf.Max(minimum, maxDistance));
        smoothPivot = Vector3.SmoothDamp(smoothPivot, Pivot, ref pivotVelocity, 1f / Mathf.Max(0.01f, followSmooth));
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 direction = -(rotation * Vector3.forward);
        float safeDistance = distance;
        float radius = Mathf.Max(0.01f, collisionRadius);
        // Inspect all hits so the player's own capsule cannot hide a wall hit.
        foreach (var hit in Physics.SphereCastAll(smoothPivot, radius, direction, distance, collisionMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform == playerRoot || hit.collider.transform.IsChildOf(playerRoot)) continue;
            safeDistance = Mathf.Min(safeDistance, Mathf.Max(0f, hit.distance - 0.05f));
        }
        // Retract immediately, recover smoothly after leaving an obstruction.
        actualDistance = safeDistance < actualDistance ? safeDistance :
            Mathf.SmoothDamp(actualDistance, safeDistance, ref distanceVelocity, Mathf.Max(0.01f, collisionRecoveryTime));
        if (safeDistance <= actualDistance) distanceVelocity = 0f;
        transform.SetPositionAndRotation(smoothPivot + direction * actualDistance, rotation);
    }

    void OnDisable() => ReleaseCamera();
    void OnApplicationFocus(bool focused)
    {
        if (!focused && ownsCamera) SetCursorLocked(false);
    }
    public float Yaw => yaw;
}
