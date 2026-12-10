using UnityEngine;

namespace FantasyKingdom.Combat
{
    public readonly struct DamageInfo
    {
        public readonly int attack;
        public readonly float multiplier, knockback;
        public readonly Transform source;
        public readonly bool breaksGuard;
        public DamageInfo(int attack, float multiplier, Transform source, float knockback = .8f, bool breaksGuard = false)
        { this.attack = attack; this.multiplier = multiplier; this.source = source; this.knockback = knockback; this.breaksGuard = breaksGuard; }
    }

    public interface IDamageable
    {
        bool IsDead { get; }
        int ReceiveDamage(DamageInfo hit);
    }

    public static class CombatMath
    {
        public static int Damage(int attack, float multiplier, int defense, float state = 1f)
            => Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(1f, attack * multiplier - defense * .5f) * state));

        public static bool InArc(Transform origin, Vector3 feet, float range, float angle)
        {
            Vector3 delta = feet - origin.position;
            // Separate floors and a jumping target cannot be struck by a ground sweep.
            if (Mathf.Abs(delta.y) > 1.35f) return false;
            delta.y = 0f;
            return delta.sqrMagnitude <= range * range
                && (delta.sqrMagnitude < .001f || Vector3.Angle(origin.forward, delta) <= angle * .5f);
        }

        public static bool ClearLine(Transform source, Transform target)
        {
            Vector3 from = source.position + Vector3.up;
            Vector3 delta = target.position + Vector3.up - from;
            foreach (var hit in Physics.RaycastAll(from, delta, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                var t = hit.collider.transform;
                if (t == source || t.IsChildOf(source) || t == target || t.IsChildOf(target)) continue;
                // Other combatants are handled by the shape query, not treated as walls.
                if (hit.collider.GetComponentInParent<EnemyBrain>() || hit.collider.GetComponentInParent<SimplePlayerController>()) continue;
                return false;
            }
            return true;
        }
    }
}
