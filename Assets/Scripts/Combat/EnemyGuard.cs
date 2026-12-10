using UnityEngine;

namespace FantasyKingdom.Combat
{
    public enum GuardHit { Unprotected, Blocked, Broken }

    /// <summary>Only an equipped, raised shield protects the forward arc. It never protects the back or an attack animation.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EnemyBrain))]
    public sealed class EnemyGuard : MonoBehaviour
    {
        EnemyBrain brain;
        Transform shield;
        float readyAt, brokenUntil;
        int blocks;
        EnemyDefinition Definition => brain ? brain.definition : null;
        public bool IsBroken => brain && !brain.IsDead && Time.time < brokenUntil;
        public float BrokenRemaining => Mathf.Max(0f, brokenUntil - Time.time);
        public bool IsBlocking => isActiveAndEnabled && brain && brain.isActiveAndEnabled && !brain.IsDead && Definition && Definition.canGuard
            && shield && shield.gameObject.activeInHierarchy && brain.State == EnemyState.Guard
            && brain.StateTime >= Definition.guardRaiseTime && brain.Animator && brain.Animator.isActiveAndEnabled
            && brain.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash("Guard");

        void Awake()
        {
            brain = GetComponent<EnemyBrain>();
            foreach (var part in GetComponentsInChildren<Transform>(true))
                if (part.name.EndsWith("Round_Shield", System.StringComparison.Ordinal)) { shield = part; break; }
        }
        public bool TryRaise(Transform target)
        {
            if (!isActiveAndEnabled || !Definition || !Definition.canGuard || !target || !brain || brain.IsDead
                || brain.State != EnemyState.Chase || Time.time < readyAt || IsBroken
                || !shield || !shield.gameObject.activeInHierarchy || !brain.Animator
                || !brain.Animator.HasState(0, Animator.StringToHash("Base Layer.Guard"))) return false;
            if (Vector3.Distance(transform.position, target.position) > Definition.guardDistance
                || !CombatMath.ClearLine(transform, target)) return false;
            blocks = 0;
            return brain.RaiseGuard(target.position);
        }
        public GuardHit Resolve(DamageInfo hit)
        {
            if (!IsBlocking || !hit.source || hit.source == transform) return GuardHit.Unprotected;
            Vector3 direction = Vector3.ProjectOnPlane(hit.source.position - transform.position, Vector3.up);
            if (direction.sqrMagnitude < .0001f || Vector3.Angle(transform.forward, direction) > Definition.guardAngle * .5f)
                return GuardHit.Unprotected;
            if (hit.breaksGuard || ++blocks >= Mathf.Max(1, Definition.guardBlockLimit))
            {
                brokenUntil = Time.time + Definition.guardBreakStun;
                brain.StaggerFromGuardBreak(Definition.guardBreakStun);
                return GuardHit.Broken;
            }
            return GuardHit.Blocked;
        }
        public void Lower() { readyAt = Time.time + Mathf.Max(.1f, Definition ? Definition.guardCooldown : 4f); }
        public void ResetGuard() { readyAt = brokenUntil = 0f; blocks = 0; }
    }
}
