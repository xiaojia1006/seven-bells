using UnityEngine;
using FantasyKingdom.Health;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Combat
{
    [DisallowMultipleComponent]
    public sealed class EnemyAttack : MonoBehaviour
    {
        EnemyBrain brain;
        AttackDef attack;
        PlayerHealth target;
        float previous, started, duration;
        bool attempted;
        public float Progress { get; private set; }
        void Awake() { brain = GetComponent<EnemyBrain>(); }
        public void Begin(AttackDef definition, PlayerHealth victim)
        {
            attack = definition; target = victim; previous = Progress = 0f; attempted = false; started = Time.time;
            float start = Mathf.Clamp(attack.hitWindow.x, .05f, .9f);
            duration = Mathf.Max(attack.duration, Mathf.Max(.4f, attack.windup) / start);
            brain.Play(attack.animationState);
            var animator = brain.Animator;
            if (animator && animator.runtimeAnimatorController)
            {
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    if (clip.name == "2H_Melee_Attack_Chop" || clip.name == "1H_Melee_Attack_Chop")
                    { animator.speed = clip.length / duration; break; }
            }
        }
        public bool Tick()
        {
            if (attack == null) return true;
            var animator = brain.Animator;
            if (!animator || !animator.runtimeAnimatorController) return true;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != Animator.StringToHash(attack.animationState))
                return Time.time - started > .3f;
            Progress = state.normalizedTime;
            float windowStart = Mathf.Clamp01(attack.hitWindow.x);
            float windowEnd = Mathf.Max(windowStart, Mathf.Clamp01(attack.hitWindow.y));
            if (!attempted && Progress >= windowStart && previous <= windowEnd)
            {
                attempted = true;
                if (target && target.isActiveAndEnabled && !target.IsDead
                    && CombatMath.InArc(transform, target.transform.position, attack.range, attack.angle)
                    && CombatMath.ClearLine(transform, target.transform))
                {
                    int damage = target.TakeCombatDamage(CombatMath.Damage(attack.damage, 1f, InventorySystem.Ensure().Defense),
                        transform.position, out bool blocked);
                    if (blocked) CombatFeedback.Ensure().Block(transform, target.transform);
                    if (damage > 0)
                    {
                        target.GetComponent<SimplePlayerController>()?.ReceiveCombatHit(transform.position, attack.knockback);
                        CombatFeedback.Ensure().Impact(transform, target.transform, damage);
                    }
                }
            }
            previous = Progress;
            return Progress >= .98f || Time.time - started > duration + .5f;
        }
        public void Cancel()
        {
            attack = null; target = null;
            if (brain && brain.Animator) brain.Animator.speed = 1f;
        }
    }
}
