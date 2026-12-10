using System.Collections.Generic;
using UnityEngine;
using FantasyKingdom.Health;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Combat
{
    [DefaultExecutionOrder(20), DisallowMultipleComponent]
    [RequireComponent(typeof(SimplePlayerController))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        SimplePlayerController player;
        readonly HashSet<EnemyHealth> hitTargets = new HashSet<EnemyHealth>();
        readonly Collider[] overlaps = new Collider[128];
        int strike = -1, sequence = -1;
        float previousTime;
        static readonly float[] Start = { .28f, .30f, .34f };
        static readonly float[] End = { .42f, .45f, .50f };
        static readonly float[] Range = { 2f, 2.15f, 2.4f };
        static readonly float[] Angle = { 120f, 120f, 90f };
        static readonly float[] Multiplier = { 1f, 1.1f, 1.4f };
        void Awake() { player = GetComponent<SimplePlayerController>(); }
        public Transform FindAttackTarget(Vector3 direction)
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, 3.4f,
                overlaps, ~0, QueryTriggerInteraction.Ignore);
            Transform best = null;
            float bestScore = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var enemy = overlaps[i].GetComponentInParent<EnemyHealth>();
                if (!enemy || enemy.IsDead || !enemy.isActiveAndEnabled) continue;
                Vector3 delta = enemy.transform.position - transform.position;
                if (Mathf.Abs(delta.y) > 1.35f) continue;
                delta.y = 0f;
                float angle = Vector3.Angle(direction, delta);
                if (delta.sqrMagnitude > 3.1f * 3.1f || angle > 65f || !CombatMath.ClearLine(transform, enemy.transform)) continue;
                float score = delta.magnitude + angle * .025f;
                if (score < bestScore) { best = enemy.transform; bestScore = score; }
            }
            return best;
        }
        void LateUpdate()
        {
            if (!player || !player.isActiveAndEnabled || PlayerHealth.IsPlayerDead)
            { ResetStrike(); return; }
            if (QuestJournal.IsAnyModalOpen || Time.deltaTime <= 0f) return;
            if (!player.TryGetAttackProgress(out int index, out float progress, out int serial))
            { ResetStrike(); return; }
            SampleStrike(index, progress, serial);
        }
        void ResetStrike() { strike = sequence = -1; previousTime = 0f; hitTargets.Clear(); }

        // A serial distinguishes two successive first strikes even when no idle frame is sampled.
        public void SampleStrike(int index, float progress, int serial)
        {
            if (index < 0 || index >= 3 || PlayerHealth.IsPlayerDead || QuestJournal.IsAnyModalOpen || Time.timeScale <= 0f) return;
            if (sequence != serial || strike != index)
            { sequence = serial; strike = index; previousTime = 0f; hitTargets.Clear(); }
            float before = previousTime; previousTime = progress;
            // Crossing the entire window during a long frame still produces one hit query.
            if (progress < Start[index] || before > End[index]) return;
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, Range[index] + .6f,
                overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var enemy = overlaps[i].GetComponentInParent<EnemyHealth>();
                if (!enemy || !enemy.isActiveAndEnabled || enemy.IsDead || hitTargets.Contains(enemy)
                    || !InWeaponReach(enemy, overlaps[i], index)
                    || !CombatMath.ClearLine(transform, enemy.transform)) continue;
                hitTargets.Add(enemy);
                enemy.ReceiveDamage(new DamageInfo(InventorySystem.Ensure().Attack, Multiplier[index], transform,
                    index == 2 ? .55f : .18f, breaksGuard: index == 2));
            }
        }
        bool InWeaponReach(EnemyHealth enemy, Collider body, int index)
        {
            // Measure reach to the body surface, so large enemies do not require overlapping their pivot.
            Vector3 point = body.ClosestPoint(transform.position + Vector3.up);
            point.y = enemy.transform.position.y;
            return CombatMath.InArc(transform, point, Range[index], Angle[index]);
        }
        public void Cancel() { ResetStrike(); }
        void OnDisable() { ResetStrike(); }
    }
}
