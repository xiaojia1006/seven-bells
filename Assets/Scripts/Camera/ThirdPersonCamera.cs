using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.Rendering.Universal;
using Unity.FantasyKingdom;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Third-person orbit camera with collision and exclusive camera ownership.</summary>
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(100)]
public class ThirdPersonCamera : MonoBehaviour
{
    public enum ViewMode
    {
        ThirdPerson,
        FirstPerson,
        God
    }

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

    [Header("View Modes")]
    [Tooltip("Eye height used by first-person view, measured from the player root.")]
    public float firstPersonEyeHeight = 1.55f;
    [Tooltip("F5 toggles the scene's RTS camera. V toggles first-person view.")]
    public bool enableViewModeHotkeys = true;
    [Tooltip("Hide the player mesh while looking from inside the player.")]
    public bool hideTargetInFirstPerson = true;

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
    bool cursorLockRequested;
    UniversalAdditionalCameraData cameraData;
    AntialiasingMode previousAntialiasing;
    RTSCameraController rtsCameraController;
    CinemachineBrain rtsBrain;
    Transform godCameraTarget;
    bool godMode;
    bool firstPerson;
    bool previousFirstPerson;
    Renderer[] hiddenRenderers;
    bool[] hiddenRendererStates;

    Vector3 Pivot => target.position + Vector3.up * (firstPerson ? firstPersonEyeHeight : height);

    void OnEnable()
    {
        viewCamera = GetComponent<Camera>();
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        cursorLockRequested = lockCursorOnStart;
        previousTarget = null;
        rtsCameraController = FindFirstObjectByType<RTSCameraController>(FindObjectsInactive.Include);
        firstPerson = false;
        godMode = false;
    }

    void HandleViewModeHotkeys()
    {
        if (!enableViewModeHotkeys || !Application.isFocused) return;
        bool toggleGod = false;
        bool toggleFirstPerson = false;
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            toggleGod = keyboard.f5Key.wasPressedThisFrame;
            toggleFirstPerson = keyboard.vKey.wasPressedThisFrame;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        toggleGod = Input.GetKeyDown(KeyCode.F5);
        toggleFirstPerson = Input.GetKeyDown(KeyCode.V);
#endif
        if (toggleGod) ToggleGodMode();
        if (toggleFirstPerson) ToggleFirstPersonMode();
    }

    public ViewMode CurrentViewMode => godMode ? ViewMode.God : (firstPerson ? ViewMode.FirstPerson : ViewMode.ThirdPerson);

    public void ToggleFirstPersonMode()
    {
        if (godMode)
        {
            ExitGodMode();
            SetFirstPerson(true);
            SetCursorLocked(true);
            return;
        }
        SetFirstPerson(!firstPerson);
        SetCursorLocked(true);
    }

    public void SetFirstPerson(bool enabled)
    {
        if (firstPerson == enabled) return;
        firstPerson = enabled;
        ApplyFirstPersonVisibility();
        if (firstPerson)
        {
            pitch = Mathf.Clamp(pitch, -80f, 80f);
            actualDistance = 0f;
        }
    }

    public void ToggleGodMode()
    {
        if (godMode) ExitGodMode();
        else EnterGodMode();
    }

    void EnterGodMode()
    {
        if (!rtsCameraController)
            rtsCameraController = FindFirstObjectByType<RTSCameraController>(FindObjectsInactive.Include);
        if (!rtsCameraController)
        {
            Debug.LogWarning("[Camera] F5 was pressed, but no RTSCameraController exists in the active scene.", this);
            return;
        }

        previousFirstPerson = firstPerson;
        SetFirstPerson(false);
        ReleaseCamera();
        ApplyCursorLock(false);
        previousTarget = null;

        godCameraTarget = rtsCameraController.CameraTarget;
        if (!godCameraTarget)
        {
            var targetObject = new GameObject("GodCameraTarget");
            godCameraTarget = targetObject.transform;
            targetObject.hideFlags = HideFlags.DontSave;
        }
        if (target) godCameraTarget.position = target.position;
        rtsCameraController.CameraTarget = godCameraTarget;

        if (!rtsBrain) rtsBrain = GetComponent<CinemachineBrain>();
        if (!rtsBrain) rtsBrain = gameObject.AddComponent<CinemachineBrain>();
        rtsBrain.enabled = false;
        rtsCameraController.gameObject.SetActive(true);
        if (rtsCameraController.VirtualCamera)
            rtsCameraController.VirtualCamera.gameObject.SetActive(true);
        rtsBrain.enabled = true;
        godMode = true;
    }

    void ExitGodMode()
    {
        if (!godMode) return;
        if (rtsBrain) rtsBrain.enabled = false;
        if (rtsCameraController && rtsCameraController.VirtualCamera)
            rtsCameraController.VirtualCamera.gameObject.SetActive(false);
        if (rtsCameraController) rtsCameraController.gameObject.SetActive(false);
        godMode = false;
        previousTarget = null;
        SetFirstPerson(previousFirstPerson);
    }

    void ApplyFirstPersonVisibility()
    {
        if (firstPerson && hideTargetInFirstPerson && playerRoot)
        {
            if (hiddenRenderers != null) return;
            hiddenRenderers = playerRoot.GetComponentsInChildren<Renderer>(true);
            hiddenRendererStates = new bool[hiddenRenderers.Length];
            for (int i = 0; i < hiddenRenderers.Length; i++)
            {
                hiddenRendererStates[i] = hiddenRenderers[i].enabled;
                hiddenRenderers[i].enabled = false;
            }
        }
        else RestoreTargetVisibility();
    }

    void RestoreTargetVisibility()
    {
        if (hiddenRenderers != null)
        {
            for (int i = 0; i < hiddenRenderers.Length; i++)
                if (hiddenRenderers[i]) hiddenRenderers[i].enabled = hiddenRendererStates[i];
            hiddenRenderers = null;
            hiddenRendererStates = null;
        }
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
        ApplyCursorLock(cursorLockRequested && Application.isFocused);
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

    void SetCursorLocked(bool locked)
    {
        cursorLockRequested = locked;
        ApplyCursorLock(locked && Application.isFocused);
    }

    static void ApplyCursorLock(bool locked)
    {
        var mode = locked ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != mode) Cursor.lockState = mode;
        if (Cursor.visible == locked) Cursor.visible = !locked;
    }

    void UpdateCursorLock(bool releasePressed, bool capturePressed, Vector2 mousePosition)
    {
        // Keep the player's intent through focus loss and temporary menu unlocks.
        if (releasePressed) cursorLockRequested = false;
        else if (capturePressed && mousePosition.x >= 0f && mousePosition.x < Screen.width
            && mousePosition.y >= 0f && mousePosition.y < Screen.height
            && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            cursorLockRequested = true;
        ApplyCursorLock(cursorLockRequested && Application.isFocused);
    }

    void LateUpdate()
    {
        if (FantasyKingdom.Quests.QuestJournal.IsAnyModalOpen) return;
        HandleViewModeHotkeys();
        if (godMode) return;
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
            RestoreTargetVisibility();
            var player = target.GetComponentInParent<SimplePlayerController>();
            playerRoot = player ? player.transform : target;
            ApplyFirstPersonVisibility();
            yaw = target.eulerAngles.y;
            pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);
            smoothPivot = Pivot;
            pivotVelocity = Vector3.zero;
            actualDistance = distance;
            distanceVelocity = 0f;
        }

        Vector2 look = Vector2.zero;
        float scroll = 0f;
        bool cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
#if ENABLE_INPUT_SYSTEM
        if (Application.isFocused)
        {
            bool releasePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool capturePressed = Mouse.current != null
                && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame);
            UpdateCursorLock(releasePressed, capturePressed,
                Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero);
            if (Mouse.current != null)
            {
                if (cursorWasLocked && Cursor.lockState == CursorLockMode.Locked)
                {
                    look = Mouse.current.delta.ReadValue() * 0.1f;
                    scroll = Mouse.current.scroll.ReadValue().y * 0.002f;
                }
            }
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Application.isFocused)
        {
            UpdateCursorLock(Input.GetKeyDown(KeyCode.Escape),
                Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1), Input.mousePosition);
            if (cursorWasLocked && Cursor.lockState == CursorLockMode.Locked)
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
        if (firstPerson)
        {
            transform.SetPositionAndRotation(smoothPivot, rotation);
            return;
        }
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

    void OnDisable()
    {
        ExitGodMode();
        SetFirstPerson(false);
        RestoreTargetVisibility();
        ReleaseCamera();
    }
    void OnApplicationFocus(bool focused)
    {
        if (!ownsCamera || godMode) return;
        if (!focused) ApplyCursorLock(false);
        else if (!FantasyKingdom.Quests.QuestJournal.IsAnyModalOpen)
            ApplyCursorLock(cursorLockRequested);
    }
    public float Yaw => yaw;
}
