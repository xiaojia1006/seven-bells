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

    [Header("Grounding")]
    [Min(0f)] public float groundSnapDistance = 0.3f;
    [Min(1f)] public float terminalFallSpeed = 40f;

    [Header("Attack")]
    [Range(0f, 1f)] public float comboWindowStart = 0.65f;
    [Min(0f)] public float attackBlendTime = 0.08f;
    [Range(0f, 1f)] public float attackMoveMultiplier = .22f;
    [Min(0f)] public float attackStepSpeed = 2.1f;

    [Header("Shield Defense")]
    [Range(0f, 1f)] public float guardMoveMultiplier = .4f;
    [Range(0f, 180f)] public float guardAngle = 120f;

    [Header("References")]
    public Transform cameraTransform;
    public Animator animator;

    CharacterController cc;
    PlayerDoorInteractor doorInteractor;
    float verticalSpeed;
    float turnVelocity;
    Vector3 horizontalVelocity;
    float fallApex;
    Vector3 fallSamplePosition;
    bool trackingFall;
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
    int attackSerial;
    float combatStunUntil;
    Vector3 combatImpulse;
    FantasyKingdom.Combat.PlayerCombat combat;
    Transform attackTarget;
    bool recoveryCancelled;
    bool guardHeld;
    Transform shield;
    static readonly int GuardState = Animator.StringToHash("Base Layer.ShieldBlock");

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (!GetComponent<FantasyKingdom.Health.PlayerHealth>()) gameObject.AddComponent<FantasyKingdom.Health.PlayerHealth>();
        doorInteractor = GetComponent<PlayerDoorInteractor>();
        if (!doorInteractor) doorInteractor = gameObject.AddComponent<PlayerDoorInteractor>();
        doorInteractor.enabled = isActiveAndEnabled;
        var body = GetComponent<Rigidbody>();
        if (body)
        {
            body.isKinematic = true;
            body.useGravity = false;
        }
        ResolveReferences();
    }

    void OnEnable()
    {
        if (doorInteractor) doorInteractor.enabled = true;
        verticalSpeed = 0f;
        turnVelocity = 0f;
        horizontalVelocity = Vector3.zero;
        attackPending = comboBuffered = false;
        attackIndex = 0;
        recoveryCancelled = false;
        guardHeld = false;
        ResetFallTracking();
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
            if (!shield)
            {
                foreach (var part in animator.GetComponentsInChildren<Transform>(true))
                {
                    if (!part.name.EndsWith("_Shield", System.StringComparison.Ordinal)) continue;
                    if (!shield || part.gameObject.activeInHierarchy) shield = part;
                    if (part.gameObject.activeInHierarchy) break;
                }
            }
            if (cachedController)
                foreach (var parameter in animator.parameters)
                    if (parameter.nameHash == SpeedId && parameter.type == AnimatorControllerParameterType.Float)
                        hasSpeedParameter = true;
        }
    }

    void Update()
    {
        if (FantasyKingdom.Quests.QuestJournal.IsAnyModalOpen || FantasyKingdom.Health.PlayerHealth.IsPlayerDead
            || !cc.enabled || Time.deltaTime <= 0f)
        { SetGuarding(false); return; }
        if (!cameraTransform || !animator || animator.runtimeAnimatorController != cachedController)
            ResolveReferences();

        Vector2 input = Vector2.zero;
        bool run = false, jump = false, attack = false, guard = false;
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
            attack = kb.kKey.wasPressedThisFrame;
        }
        if (Application.isFocused && Cursor.lockState == CursorLockMode.Locked && Mouse.current != null
            && Mouse.current.leftButton.wasPressedThisFrame
            && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) attack = true;
        guard = Application.isFocused && Cursor.lockState == CursorLockMode.Locked && Mouse.current != null
            && Mouse.current.rightButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Application.isFocused)
        {
            input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            jump = Input.GetButtonDown("Jump");
            attack = Input.GetKeyDown(KeyCode.K) || (Cursor.lockState == CursorLockMode.Locked
                && Input.GetMouseButtonDown(0)
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()));
            guard = Cursor.lockState == CursorLockMode.Locked && Input.GetMouseButton(1);
        }
#endif
        SetGuarding(guard);
        // Read attack presses during hit stop so a successful hit never eats the next combo input.
        if (FantasyKingdom.Combat.CombatFeedback.IsStopped)
        {
            if (attack && !IsGuarding && IsAttacking && attackIndex < AttackStates.Length - 1) comboBuffered = true;
            return;
        }
        if (!combat) combat = GetComponent<FantasyKingdom.Combat.PlayerCombat>();
        if (combat && TryGetAttackProgress(out int sampledIndex, out float sampledProgress, out int sampledSerial))
            combat.SampleStrike(sampledIndex, sampledProgress, sampledSerial);
        UpdateAttack();
        input = Vector2.ClampMagnitude(input, 1f);
        float cameraYaw = cameraTransform ? cameraTransform.eulerAngles.y : 0f;
        Vector3 moveDir = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);
        if (attack && !IsGuarding && Time.time >= combatStunUntil)
        {
            if (!IsAttacking && moveDir.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(moveDir);
            Attack();
        }
        if (Time.time < combatStunUntil) { input = Vector2.zero; jump = false; }
        bool attacking = IsAttacking;
        float attackProgress = 0f;
        if (attacking) TryGetAttackProgress(out _, out attackProgress, out _);
        if (attacking && attackProgress >= .68f && !comboBuffered && (input.sqrMagnitude > .01f || jump))
        {
            CancelAttackRecovery();
            attacking = false;
        }
        moveDir = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);
        if (attacking)
        {
            jump = false;
            if (attackProgress < .24f && attackTarget)
            {
                Vector3 toward = Vector3.ProjectOnPlane(attackTarget.position - transform.position, Vector3.up);
                if (toward.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toward), 540f * Time.deltaTime);
            }
            moveDir *= attackMoveMultiplier;
        }
        bool guarding = IsGuarding;
        if (guarding)
        {
            jump = false; run = false;
            moveDir *= guardMoveMultiplier;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, cameraYaw, 0f), 540f * Time.deltaTime);
        }
        if (!attacking && !guarding && moveDir.sqrMagnitude > 0.001f)
        {
            float targetAngle = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle,
                ref turnVelocity, Mathf.Max(0.001f, rotationSmooth));
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        Vector3 before = transform.position;
        Vector3 step = Vector3.zero;
        if (attacking && attackProgress >= .08f && attackProgress < .42f && cc.isGrounded)
        {
            float speed = attackStepSpeed;
            if (attackTarget)
            {
                float gap = Vector3.ProjectOnPlane(attackTarget.position - transform.position, Vector3.up).magnitude;
                speed *= Mathf.Clamp01((gap - 1.15f) / .65f);
            }
            step = transform.forward * speed;
        }
        MoveWithCollisions(moveDir * (run && !attacking ? runSpeed : walkSpeed) + step + combatImpulse, jump, Time.deltaTime);
        combatImpulse = Vector3.MoveTowards(combatImpulse, Vector3.zero, Time.deltaTime * 32f);
        horizontalVelocity = Vector3.ProjectOnPlane((transform.position - before) / Time.deltaTime, Vector3.up);
        if (animator && hasSpeedParameter)
            animator.SetFloat(SpeedId, attacking || guarding ? 0f : horizontalVelocity.magnitude, 0.1f, Time.deltaTime);
    }

    void MoveWithCollisions(Vector3 horizontalMove, bool jump, float deltaTime)
    {
        if (deltaTime <= 0f || !cc || !cc.enabled) return;
        // An external transform change is a teleport, not distance travelled by gravity.
        if ((transform.position - fallSamplePosition).sqrMagnitude > .01f) ResetFallTracking();
        bool grounded = cc.isGrounded;
        if (grounded) { trackingFall = false; fallApex = transform.position.y; }
        if (grounded && verticalSpeed < 0f) verticalSpeed = -2f;
        bool jumping = jump && grounded;
        if (jumping) verticalSpeed = Mathf.Sqrt(Mathf.Max(0f, jumpHeight * -2f * gravity));
        // Keep long frames and fast falls from becoming one large capsule move.
        float radius = cc.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
        float maxStepTime = Mathf.Min(1f / 60f, Mathf.Max(0.01f, radius * 0.5f)
            / Mathf.Max(1f, horizontalMove.magnitude + Mathf.Abs(verticalSpeed) + Mathf.Abs(gravity) * deltaTime));
        int steps = Mathf.Clamp(Mathf.CeilToInt(deltaTime / maxStepTime), 1, 128);
        float dt = deltaTime / steps;
        for (int i = 0; i < steps; i++)
        {
            if (!trackingFall) { fallApex = transform.position.y; trackingFall = true; }
            fallApex = Mathf.Max(fallApex, transform.position.y);
            verticalSpeed = Mathf.Max(verticalSpeed + gravity * dt, -Mathf.Max(1f, terminalFallSpeed));
            CollisionFlags flags = cc.Move((horizontalMove + Vector3.up * verticalSpeed) * dt);
            fallApex = Mathf.Max(fallApex, transform.position.y);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
            if ((flags & CollisionFlags.Below) != 0 && verticalSpeed < 0f)
            {
                float distance = Mathf.Max(0f, fallApex - transform.position.y);
                trackingFall = false; fallApex = transform.position.y; verticalSpeed = -2f;
                var health = GetComponent<FantasyKingdom.Health.PlayerHealth>();
                if (health && health.isActiveAndEnabled) health.ApplyFallDamage(distance);
                if (health && health.IsDead) break;
            }
        }
        if (grounded && !jumping && verticalSpeed <= 0f && !cc.isGrounded) SnapToGround();
        fallSamplePosition = transform.position;
    }

    public void ResetFallTracking()
    {
        fallApex = transform.position.y; fallSamplePosition = transform.position; trackingFall = false;
    }

    void SnapToGround()
    {
        float snap = Mathf.Min(groundSnapDistance, cc.stepOffset);
        if (snap <= 0f) return;
        Vector3 scale = transform.lossyScale;
        float radius = cc.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float halfHeight = Mathf.Max(radius, cc.height * Mathf.Abs(scale.y) * 0.5f);
        float probeRadius = Mathf.Max(0.01f, radius * 0.9f);
        const float lift = 0.05f;
        float margin = lift + radius - probeRadius;
        Vector3 origin = transform.TransformPoint(cc.center) - Vector3.up * (halfHeight - radius) + Vector3.up * lift;
        int mask = 0;
        for (int layer = 0; layer < 32; layer++)
            if (!Physics.GetIgnoreLayerCollision(gameObject.layer, layer)) mask |= 1 << layer;
        float nearest = float.PositiveInfinity;
        foreach (var hit in Physics.SphereCastAll(origin, probeRadius, Vector3.down, snap + margin,
            mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform)
                || Physics.GetIgnoreCollision(cc, hit.collider)) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > cc.slopeLimit) continue;
            nearest = Mathf.Min(nearest, hit.distance);
        }
        if (float.IsPositiveInfinity(nearest)) return;
        float drop = nearest - margin;
        if (drop <= 0f || drop > snap) return;
        CollisionFlags flags = cc.Move(Vector3.down * (drop + 0.02f));
        if ((flags & CollisionFlags.Below) != 0) verticalSpeed = -2f;
    }

    void OnDisable()
    {
        SetGuarding(false);
        if (doorInteractor) doorInteractor.enabled = false;
        horizontalVelocity = Vector3.zero;
        attackPending = comboBuffered = false;
        attackIndex = 0;
        if (animator && hasSpeedParameter && animator.isActiveAndEnabled) animator.SetFloat(SpeedId, 0f);
    }

    public bool IsMoving => horizontalVelocity.sqrMagnitude > 0.01f;

    public bool IsGuarding => guardHeld && isActiveAndEnabled && cc && cc.enabled && cc.isGrounded
        && Time.time >= combatStunUntil && Time.timeScale > 0f
        && !FantasyKingdom.Health.PlayerHealth.IsPlayerDead && !FantasyKingdom.Quests.QuestJournal.IsAnyModalOpen;

    public void SetGuarding(bool held)
    {
        held = held && isActiveAndEnabled && cc && cc.enabled && cc.isGrounded && Time.time >= combatStunUntil
            && Time.timeScale > 0f && !FantasyKingdom.Health.PlayerHealth.IsPlayerDead
            && !FantasyKingdom.Quests.QuestJournal.IsAnyModalOpen && animator && animator.isActiveAndEnabled
            && animator.runtimeAnimatorController && animator.HasState(0, GuardState);
        if (guardHeld == held) return;
        guardHeld = held;
        if (held)
        {
            attackPending = comboBuffered = false; recoveryCancelled = true; attackTarget = null;
            if (!combat) combat = GetComponent<FantasyKingdom.Combat.PlayerCombat>();
            if (combat) combat.Cancel();
            if (shield) shield.gameObject.SetActive(true);
            animator.CrossFadeInFixedTime(GuardState, .08f, 0, 0f);
        }
        else if (animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController
            && !FantasyKingdom.Health.PlayerHealth.IsPlayerDead && Time.time >= combatStunUntil)
        {
            int idle = Animator.StringToHash("Base Layer.Locomotion");
            if (animator.HasState(0, idle)) animator.CrossFadeInFixedTime(idle, .1f, 0);
        }
    }

    public bool BlocksAttackFrom(Vector3 source)
    {
        if (!IsGuarding) return false;
        Vector3 direction = Vector3.ProjectOnPlane(source - transform.position, Vector3.up);
        return direction.sqrMagnitude > .0001f && Vector3.Angle(transform.forward, direction) <= guardAngle * .5f;
    }

    public bool IsAttacking => !recoveryCancelled && animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController
        && (attackPending || animator.GetCurrentAnimatorStateInfo(0).tagHash == AttackTag
            || (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).tagHash == AttackTag));

    /// <summary>Starts a grounded attack or buffers one next strike. Also usable by UI buttons.</summary>
    public void Attack()
    {
        if (IsGuarding || FantasyKingdom.Health.PlayerHealth.IsPlayerDead || Time.time < combatStunUntil
            || FantasyKingdom.Quests.QuestJournal.IsAnyModalOpen || !isActiveAndEnabled || !cc || !cc.enabled || !cc.isGrounded || Time.timeScale <= 0f
            || !animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController) return;
        if (IsAttacking)
        {
            if (attackIndex < AttackStates.Length - 1) comboBuffered = true;
            return;
        }
        BeginAttack(0);
    }

    public void ResetAfterRespawn()
    {
        guardHeld = false;
        combatImpulse = Vector3.zero; combatStunUntil = 0f;
        var combat = GetComponent<FantasyKingdom.Combat.PlayerCombat>();
        if (combat) combat.Cancel();
        ResetFallTracking();
        verticalSpeed = turnVelocity = 0f; horizontalVelocity = Vector3.zero;
        attackPending = comboBuffered = false; attackIndex = 0;
        recoveryCancelled = false;
        ResolveReferences();
        if (animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController)
        {
            if (hasSpeedParameter) animator.SetFloat(SpeedId, 0f);
            int idle = Animator.StringToHash("Base Layer.Locomotion");
            if (animator.HasState(0, idle)) animator.Play(idle, 0, 0f);
        }
    }

    void BeginAttack(int index)
    {
        if (!animator.HasState(0, AttackStates[index])) return;
        attackIndex = index;
        recoveryCancelled = false;
        comboBuffered = false;
        attackPending = true;
        attackRequestedAt = Time.time;
        attackSerial++;
        if (!combat) combat = GetComponent<FantasyKingdom.Combat.PlayerCombat>();
        attackTarget = combat ? combat.FindAttackTarget(transform.forward) : null;
        animator.CrossFadeInFixedTime(AttackStates[index], attackBlendTime, 0, 0f);
    }

    void CancelAttackRecovery()
    {
        int idle = Animator.StringToHash("Base Layer.Locomotion");
        if (!animator.HasState(0, idle)) return;
        attackPending = comboBuffered = false;
        recoveryCancelled = true;
        attackTarget = null;
        if (combat) combat.Cancel();
        animator.CrossFadeInFixedTime(idle, .1f, 0);
    }

    public bool TryGetAttackProgress(out int index, out float progress, out int serial)
    {
        index = attackIndex; progress = 0f; serial = attackSerial;
        if (recoveryCancelled) return false;
        if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController) return false;
        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (next.fullPathHash == AttackStates[index]) state = next;
            // Keep sampling the outgoing strike while it blends back to locomotion.
        }
        if (state.fullPathHash != AttackStates[index]) return false;
        progress = state.normalizedTime; return true;
    }

    public void ReceiveCombatHit(Vector3 source, float distance)
    {
        if (FantasyKingdom.Health.PlayerHealth.IsPlayerDead) return;
        combatStunUntil = Time.time + .25f;
        SetGuarding(false);
        Vector3 away = Vector3.ProjectOnPlane(transform.position - source, Vector3.up).normalized;
        combatImpulse = away * Mathf.Sqrt(64f * Mathf.Max(0f, distance));
        attackPending = comboBuffered = false;
        recoveryCancelled = true;
        if (animator && animator.runtimeAnimatorController)
        {
            int idle = Animator.StringToHash("Base Layer.Locomotion");
            if (animator.HasState(0, idle)) animator.CrossFadeInFixedTime(idle, .05f);
        }
        var combat = GetComponent<FantasyKingdom.Combat.PlayerCombat>();
        if (combat) combat.Cancel();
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
        if (inAttack && !transitioning && comboBuffered && state.normalizedTime >= Mathf.Min(comboWindowStart, .58f)
            && state.normalizedTime < 0.95f && attackIndex < AttackStates.Length - 1)
            BeginAttack(attackIndex + 1);
    }
}


