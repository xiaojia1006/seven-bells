using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using FantasyKingdom.Health;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Combat
{
    public enum EnemyState { Patrol, Alert, Chase, Windup, Attack, Recovery, Stagger, Return, Dead, Guard }

    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class EnemyBrain : MonoBehaviour
    {
        public EnemyDefinition definition;
        public Transform[] patrolPoints;
        public bool showState, showPerception, logDecisions;
        public EnemyState State { get; private set; }
        public float StateTime => Time.time - entered;
        public float AlertRatio => State == EnemyState.Alert && definition ? Mathf.Clamp01(StateTime / definition.alertTime) : 0f;
        public Animator Animator { get; private set; }
        public bool IsDead => health && health.IsDead;
        public Vector3 Home { get; private set; }
        public EnemyHealth Health => health;
        static readonly List<EnemyBrain> Active = new List<EnemyBrain>();
        public static IReadOnlyList<EnemyBrain> All => Active;
        CharacterController capsule;
        NavMeshAgent agent;
        EnemyHealth health;
        EnemyAttack attack;
        EnemyGuard guard;
        PlayerHealth target;
        Vector3 impulse;
        Quaternion homeRotation;
        float entered, nextSense, lastSeen, stunDuration, lastHit, gravitySpeed, nextPath, patrolWait;
        int waypoint, patrolDirection = 1, hitChain, attackIndex;
        bool perceived, configured;
        float orbitSide;
        AttackDef CurrentAttack => definition.attackList[attackIndex % definition.attackList.Length];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active.Clear(); }
        void Awake()
        {
            if (!definition) definition = Resources.Load<EnemyDefinition>("Combat/Barbarian");
            if (!definition) { enabled = false; Debug.LogError("Enemy definition is missing.", this); return; }
            capsule = GetComponent<CharacterController>();
            Animator = GetComponentInChildren<Animator>(true);
            if (Animator)
            {
                if (definition.animatorController) Animator.runtimeAnimatorController = definition.animatorController;
                Animator.applyRootMotion = false; Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            Home = transform.position; homeRotation = transform.rotation;
            CombatBootstrap.ConfigureEquipment(gameObject, definition);
            health = GetComponent<EnemyHealth>();
            if (!health) health = gameObject.AddComponent<EnemyHealth>();
            health.definition = definition; health.ResetHealth(); health.Damaged += OnDamaged;
            attack = GetComponent<EnemyAttack>();
            if (!attack) attack = gameObject.AddComponent<EnemyAttack>();
            guard = GetComponent<EnemyGuard>();
            if (!guard) guard = gameObject.AddComponent<EnemyGuard>();
            agent = GetComponent<NavMeshAgent>();
            if (!agent) agent = gameObject.AddComponent<NavMeshAgent>();
            agent.enabled = false; agent.updatePosition = false; agent.updateRotation = false;
            agent.radius = capsule.radius; agent.height = capsule.height; agent.speed = definition.moveSpeed;
            agent.acceleration = 18f; agent.angularSpeed = 540f; agent.stoppingDistance = .15f;
            if (!GetComponent<EnemyPresentation>()) gameObject.AddComponent<EnemyPresentation>();
            configured = true; Change(EnemyState.Patrol, "spawn");
            nextSense = Time.time + Random.Range(0f, .15f);
            orbitSide = Random.value < .5f ? 1f : -1f;
        }
        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() { Active.Remove(this); EnemyAttackTokens.Release(this); if (attack) attack.Cancel(); }
        void OnDestroy() { if (health) health.Damaged -= OnDamaged; }
        void Update()
        {
            if (!configured || IsDead || Time.deltaTime <= 0f || QuestJournal.IsAnyModalOpen || CombatFeedback.IsStopped) return;
            if (PlayerHealth.IsPlayerDead)
            {
                if (State != EnemyState.Return && State != EnemyState.Patrol) Change(EnemyState.Return, "player dead");
                target = null; perceived = false;
            }
            if (Time.time >= nextSense)
            {
                nextSense = Time.time + .15f;
                target = PlayerHealth.Active;
                perceived = target && !target.IsDead && Sense(target);
                if (perceived) lastSeen = Time.time;
            }
            Vector3 velocity = Vector3.zero;
            float distance = target ? Vector3.Distance(transform.position, target.transform.position) : float.PositiveInfinity;
            switch (State)
            {
                case EnemyState.Patrol:
                    if (perceived) { Change(EnemyState.Alert, "detected"); break; }
                    Vector3 point = PatrolPoint();
                    if (Vector3.Distance(transform.position, point) < .5f)
                    {
                        if (patrolWait <= 0f) patrolWait = Time.time + 1f;
                        if (Time.time >= patrolWait) { AdvanceWaypoint(); patrolWait = 0f; }
                    }
                    else velocity = Navigate(point, definition.moveSpeed * .45f);
                    break;
                case EnemyState.Alert:
                    if (!perceived) { Change(EnemyState.Patrol, "lost during alert"); break; }
                    Face(target.transform.position);
                    if (StateTime >= definition.alertTime) { lastSeen = Time.time; Change(EnemyState.Chase, "alert filled"); }
                    break;
                case EnemyState.Chase:
                    if (!target || target.IsDead || (!perceived && Time.time - lastSeen >= definition.forgetTime)
                        || (distance > definition.forgetDistance && Time.time - lastSeen >= definition.forgetTime))
                    { Change(EnemyState.Return, "lost target"); break; }
                    if (guard && guard.TryRaise(target.transform)) break;
                    if (EnemyAttackTokens.TryAcquire(this, definition.tokenCost))
                    {
                        if (distance <= definition.attackDistance && CombatMath.ClearLine(transform, target.transform))
                        { Face(target.transform.position, true); Change(EnemyState.Windup, "in attack range"); }
                        else velocity = Navigate(target.transform.position, definition.moveSpeed);
                    }
                    else
                    {
                        Vector3 offset = Vector3.ProjectOnPlane(transform.position - target.transform.position, Vector3.up).normalized;
                        if (offset.sqrMagnitude < .01f) offset = transform.right;
                        Vector3 orbit = Quaternion.Euler(0f, orbitSide * 25f, 0f) * offset * 5f;
                        velocity = Navigate(target.transform.position + orbit, definition.moveSpeed * .65f);
                    }
                    break;
                case EnemyState.Guard:
                    // Commit to this facing so the player can flank the shield.
                    if (!target || target.IsDead || distance > definition.guardDistance + 1f
                        || StateTime >= Mathf.Max(definition.guardDuration, definition.guardRaiseTime + .1f))
                        Change(target && !target.IsDead ? EnemyState.Chase : EnemyState.Return, "shield lowered");
                    break;
                case EnemyState.Windup:
                case EnemyState.Attack:
                    if (!EnemyAttackTokens.Owns(this)) { Change(EnemyState.Recovery, "attack lease expired"); break; }
                    bool finished = attack.Tick();
                    if (State == EnemyState.Windup && attack.Progress >= CurrentAttack.hitWindow.x) Change(EnemyState.Attack, "swing");
                    if (finished) Change(EnemyState.Recovery, "swing finished");
                    break;
                case EnemyState.Recovery:
                    if (StateTime >= CurrentAttack.recovery) { stunDuration = .2f; Change(EnemyState.Stagger, "recovery finished"); }
                    break;
                case EnemyState.Stagger:
                    if (StateTime >= stunDuration) Change(target && !target.IsDead ? EnemyState.Chase : EnemyState.Return, "stagger finished");
                    break;
                case EnemyState.Return:
                    if (perceived && target && !target.IsDead) { Change(EnemyState.Alert, "reacquired"); break; }
                    if (Vector3.Distance(transform.position, Home) < .5f)
                    { transform.rotation = homeRotation; Change(EnemyState.Patrol, "home"); }
                    else velocity = Navigate(Home, definition.moveSpeed * .75f);
                    break;
            }
            if (velocity.sqrMagnitude > .001f) Face(transform.position + velocity);
            gravitySpeed = capsule.isGrounded && gravitySpeed < 0f ? -2f : Mathf.Max(-30f, gravitySpeed - 22f * Time.deltaTime);
            if (capsule.enabled) capsule.Move((velocity + impulse + Vector3.up * gravitySpeed) * Time.deltaTime);
            impulse = Vector3.MoveTowards(impulse, Vector3.zero, Time.deltaTime * 32f);
            if (agent && agent.enabled && agent.isOnNavMesh) agent.nextPosition = transform.position;
            if (Animator && State != EnemyState.Windup && State != EnemyState.Attack)
                Animator.SetFloat("Speed", velocity.magnitude, .1f, Time.deltaTime);
        }
        bool Sense(PlayerHealth player)
        {
            Vector3 delta = player.transform.position - transform.position;
            if (Mathf.Abs(delta.y) > 4f) return false;
            float distance = delta.magnitude;
            var movement = player.GetComponent<SimplePlayerController>();
            var controller = player.GetComponent<CharacterController>();
            float hearing = controller && Vector3.ProjectOnPlane(controller.velocity, Vector3.up).magnitude > 4f
                ? definition.runningHearingRange : definition.hearingRange;
            bool heard = movement && movement.IsMoving && distance <= hearing;
            bool seen = distance <= definition.sightRange && Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(delta, Vector3.up)) <= definition.sightAngle * .5f;
            return (heard || seen) && CombatMath.ClearLine(transform, player.transform);
        }
        Vector3 PatrolPoint()
        {
            if (patrolPoints != null && patrolPoints.Length > 0 && patrolPoints[waypoint % patrolPoints.Length]) return patrolPoints[waypoint % patrolPoints.Length].position;
            Vector3[] offsets = { Vector3.zero, Vector3.right, Vector3.right + Vector3.forward, Vector3.forward };
            return Home + offsets[waypoint % 4] * definition.patrolRadius;
        }
        void AdvanceWaypoint()
        {
            int count = patrolPoints != null && patrolPoints.Length > 0 ? patrolPoints.Length : 4;
            if (count <= 1) return;
            if (waypoint >= count - 1) patrolDirection = -1;
            else if (waypoint <= 0) patrolDirection = 1;
            waypoint += patrolDirection;
        }
        Vector3 Navigate(Vector3 destination, float speed)
        {
            if (!agent.enabled && NavMesh.SamplePosition(transform.position, out var near, 2f, NavMesh.AllAreas)
                && Mathf.Abs(near.position.y - transform.position.y) < 1f)
            { agent.enabled = true; agent.Warp(near.position); }
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.nextPosition = transform.position;
                if (Time.time >= nextPath)
                {
                    nextPath = Time.time + .2f;
                    if (NavMesh.SamplePosition(destination, out var goal, 2f, NavMesh.AllAreas)) agent.SetDestination(goal.position);
                }
                if (agent.pathPending || !agent.hasPath || agent.pathStatus == NavMeshPathStatus.PathInvalid) return Vector3.zero;
                Vector3 direction = Vector3.ProjectOnPlane(agent.steeringTarget - transform.position, Vector3.up);
                return direction.sqrMagnitude > .04f ? direction.normalized * speed : Vector3.zero;
            }
            // While the async local NavMesh is building, the capsule still prevents wall penetration.
            return Vector3.ProjectOnPlane(destination - transform.position, Vector3.up).normalized * speed;
        }
        void Face(Vector3 point, bool instant = false)
        {
            Vector3 direction = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (direction.sqrMagnitude < .001f) return;
            transform.rotation = instant ? Quaternion.LookRotation(direction)
                : Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 360f * Time.deltaTime);
        }
        void OnDamaged(DamageInfo hit, int amount)
        {
            if (Time.time - lastHit > 2.5f) hitChain = 0;
            lastHit = lastSeen = Time.time; hitChain++;
            target = PlayerHealth.Active;
            stunDuration = hitChain >= 3 ? definition.heavyStaggerTime : definition.staggerTime;
            if (guard && guard.IsBroken) stunDuration = Mathf.Max(stunDuration, guard.BrokenRemaining);
            if (hitChain >= 3) hitChain = 0;
            if (hit.source) impulse = Vector3.ProjectOnPlane(transform.position - hit.source.position, Vector3.up).normalized
                * Mathf.Sqrt(64f * Mathf.Max(0f, hit.knockback));
            Change(EnemyState.Stagger, "damaged");
            GetComponent<EnemyPresentation>()?.Flash();
        }
        public bool RaiseGuard(Vector3 targetPosition)
        {
            if (!configured || IsDead || State != EnemyState.Chase) return false;
            Face(targetPosition, true); impulse = Vector3.zero;
            Change(EnemyState.Guard, "raise shield"); return true;
        }
        public void StaggerFromGuardBreak(float duration)
        {
            stunDuration = Mathf.Max(.1f, duration); hitChain = 0;
            Change(EnemyState.Stagger, "shield broken"); Play("Hit");
        }
        public void Die()
        {
            Change(EnemyState.Dead, "health depleted");
            if (capsule) capsule.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (agent) agent.enabled = false;
        }
        public void ResetEncounter()
        {
            EnemyAttackTokens.Release(this); attack.Cancel();
            agent.enabled = false; capsule.enabled = false;
            transform.SetPositionAndRotation(Home, homeRotation); capsule.enabled = true;
            health.ResetHealth(); impulse = Vector3.zero; hitChain = waypoint = 0; patrolDirection = 1;
            target = null; perceived = false; lastSeen = 0f; gravitySpeed = 0f;
            Change(EnemyState.Patrol, "load reset");
            if (guard) guard.ResetGuard();
        }
        void Change(EnemyState next, string reason)
        {
            var previous = State;
            if (previous == EnemyState.Guard && next != EnemyState.Guard && guard) guard.Lower();
            if (next != EnemyState.Windup && next != EnemyState.Attack)
            { EnemyAttackTokens.Release(this); if (attack) attack.Cancel(); }
            State = next; entered = Time.time;
            if (agent && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
            if (next == EnemyState.Windup) attack.Begin(CurrentAttack, target);
            else if (next == EnemyState.Dead) Play("Death");
            else if (next == EnemyState.Stagger && reason == "damaged") Play("Hit");
            else if (next == EnemyState.Guard) Play("Guard");
            else if (next != EnemyState.Attack) Play("Locomotion");
#if UNITY_EDITOR
            if (logDecisions) Debug.Log($"{Time.time:F2} / {name} / {previous} -> {next} / {reason}", this);
#endif
        }
        public void Play(string state)
        {
            if (!Animator || !Animator.runtimeAnimatorController) return;
            int hash = UnityEngine.Animator.StringToHash("Base Layer." + state);
            if (Animator.HasState(0, hash)) Animator.Play(hash, 0, 0f);
        }
        void OnDrawGizmosSelected()
        {
            if (!showPerception || !definition) return;
            Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, definition.hearingRange);
            Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, definition.attackDistance);
            foreach (float sign in new[] { -1f, 1f })
                Gizmos.DrawRay(transform.position + Vector3.up, Quaternion.Euler(0f, sign * definition.sightAngle * .5f, 0f) * transform.forward * definition.sightRange);
        }
    }
}
