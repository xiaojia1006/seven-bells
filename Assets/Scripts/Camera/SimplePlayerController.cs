using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Camera-relative movement with animation driven by actual horizontal velocity.</summary>
[RequireComponent(typeof(CharacterController))]
public class SimplePlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 3.5f;
    public float runSpeed = 7f;
    public float rotationSmooth = 0.08f;

    [Header("Jump / Gravity")]
    public float jumpHeight = 1.2f;
    public float gravity = -22f;

    [Header("Attack")]
    [Range(0f, 1f)] public float comboWindowStart = 0.65f;
    [Min(0f)] public float attackBlendTime = 0.08f;

    [Header("References")]
    public Transform cameraTransform;
    public Animator animator;

    CharacterController cc;
    float verticalSpeed;
    float turnVelocity;
    Vector3 horizontalVelocity;
    RuntimeAnimatorController cachedController;
    bool hasSpeedParameter;
    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int AttackTag = Animator.StringToHash("Attack");
    static readonly int[] AttackStates =
    {
        Animator.StringToHash("Base Layer.Attack_1"),
        Animator.StringToHash("Base Layer.Attack_2"),
        Animator.StringToHash("Base Layer.Attack_3")
    };
    int attackIndex;
    bool attackPending, comboBuffered;
    float attackRequestedAt;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        var body = GetComponent<Rigidbody>();
        if (body && !body.isKinematic)
        {
            body.isKinematic = true;
            body.useGravity = false;
        }
        ResolveReferences();
    }

    void OnEnable()
    {
        verticalSpeed = 0f;
        turnVelocity = 0f;
        horizontalVelocity = Vector3.zero;
        attackPending = comboBuffered = false;
        attackIndex = 0;
        ResolveReferences();
    }

    void ResolveReferences()
    {
        if (!cameraTransform && Camera.main) cameraTransform = Camera.main.transform;
        if (!animator) animator = GetComponentInChildren<Animator>(true);
        if (animator)
        {
            // CharacterController owns movement; root motion would move the mesh twice.
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            cachedController = animator.runtimeAnimatorController;
            hasSpeedParameter = false;
            if (cachedController)
                foreach (var parameter in animator.parameters)
                    if (parameter.nameHash == SpeedId && parameter.type == AnimatorControllerParameterType.Float)
                        hasSpeedParameter = true;
        }
    }

    void Update()
    {
        if (!cc.enabled || Time.deltaTime <= 0f) return;
        if (!cameraTransform || !animator || animator.runtimeAnimatorController != cachedController)
            ResolveReferences();

        Vector2 input = Vector2.zero;
        bool run = false, jump = false, attack = false;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && Application.isFocused)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
            run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            jump = kb.spaceKey.wasPressedThisFrame;
            attack = kb.jKey.wasPressedThisFrame;
        }
        if (Application.isFocused && Cursor.lockState == CursorLockMode.Locked && Mouse.current != null
            && Mouse.current.leftButton.wasPressedThisFrame
            && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) attack = true;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Application.isFocused)
        {
            input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            jump = Input.GetButtonDown("Jump");
            attack = Input.GetKeyDown(KeyCode.J) || (Cursor.lockState == CursorLockMode.Locked
                && Input.GetMouseButtonDown(0)
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()));
        }
#endif
        UpdateAttack();
        if (attack) Attack();
        if (IsAttacking) { input = Vector2.zero; jump = false; }
        input = Vector2.ClampMagnitude(input, 1f);
        float cameraYaw = cameraTransform ? cameraTransform.eulerAngles.y : 0f;
        Vector3 moveDir = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);
        if (moveDir.sqrMagnitude > 0.001f)
        {
            float targetAngle = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle,
                ref turnVelocity, Mathf.Max(0.001f, rotationSmooth));
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        bool grounded = cc.isGrounded;
        if (grounded && verticalSpeed < 0f) verticalSpeed = -2f;
        if (jump && grounded) verticalSpeed = Mathf.Sqrt(Mathf.Max(0f, jumpHeight * -2f * gravity));
        verticalSpeed += gravity * Time.deltaTime;
        Vector3 before = transform.position;
        CollisionFlags flags = cc.Move((moveDir * (run ? runSpeed : walkSpeed)
            + Vector3.up * verticalSpeed) * Time.deltaTime);
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
        horizontalVelocity = Vector3.ProjectOnPlane((transform.position - before) / Time.deltaTime, Vector3.up);
        if (animator && hasSpeedParameter)
            animator.SetFloat(SpeedId, horizontalVelocity.magnitude, 0.1f, Time.deltaTime);
    }

    void OnDisable()
    {
        horizontalVelocity = Vector3.zero;
        attackPending = comboBuffered = false;
        attackIndex = 0;
        if (animator && hasSpeedParameter && animator.isActiveAndEnabled) animator.SetFloat(SpeedId, 0f);
    }

    public bool IsMoving => horizontalVelocity.sqrMagnitude > 0.01f;

    public bool IsAttacking => animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController
        && (attackPending || animator.GetCurrentAnimatorStateInfo(0).tagHash == AttackTag
            || (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).tagHash == AttackTag));

    /// <summary>Starts a grounded attack or buffers one next strike. Also usable by UI buttons.</summary>
    public void Attack()
    {
        if (!isActiveAndEnabled || !cc || !cc.enabled || !cc.isGrounded || Time.timeScale <= 0f
            || !animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController) return;
        if (IsAttacking)
        {
            if (attackIndex < AttackStates.Length - 1) comboBuffered = true;
            return;
        }
        BeginAttack(0);
    }

    void BeginAttack(int index)
    {
        if (!animator.HasState(0, AttackStates[index])) return;
        attackIndex = index;
        comboBuffered = false;
        attackPending = true;
        attackRequestedAt = Time.time;
        animator.CrossFadeInFixedTime(AttackStates[index], attackBlendTime, 0, 0f);
    }

    void UpdateAttack()
    {
        if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController)
        {
            attackPending = comboBuffered = false;
            return;
        }
        var state = animator.GetCurrentAnimatorStateInfo(0);
        bool transitioning = animator.IsInTransition(0);
        bool inAttack = state.tagHash == AttackTag;
        bool nextAttack = transitioning && animator.GetNextAnimatorStateInfo(0).tagHash == AttackTag;
        if (inAttack || nextAttack || Time.time - attackRequestedAt > 0.5f) attackPending = false;
        if (!inAttack && !nextAttack && !attackPending)
        {
            comboBuffered = false;
            attackIndex = 0;
        }
        if (inAttack && !transitioning && comboBuffered && state.normalizedTime >= comboWindowStart
            && state.normalizedTime < 0.95f && attackIndex < AttackStates.Length - 1)
            BeginAttack(attackIndex + 1);
    }
}
