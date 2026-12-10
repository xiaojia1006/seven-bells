using System;
using UnityEngine;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Combat
{
    [DisallowMultipleComponent]
    public sealed class EnemyHealth : MonoBehaviour, IDamageable
    {
        public EnemyDefinition definition;
        [Tooltip("Optional quest wiring. Leave empty when this enemy has no assigned objective.")]
        public string questId, objective, sourceId;
        public int wave;
        public int Current { get; private set; }
        public int Maximum => definition ? definition.maxHealth : 120;
        public bool IsDead => Current <= 0;
        public float VisibleUntil { get; private set; }
        public event Action<DamageInfo, int> Damaged;
        public event Action Died;
        bool rewarded;
        EnemyBrain brain;

        void Awake() { brain = GetComponent<EnemyBrain>(); ResetHealth(); }
        public void ResetHealth() { Current = Maximum; rewarded = false; VisibleUntil = -1f; }
        public int ReceiveDamage(DamageInfo hit)
        {
            if (IsDead || hit.attack <= 0 || QuestJournal.IsAnyModalOpen || Time.timeScale <= 0f) return 0;
            var guard = GetComponent<EnemyGuard>();
            GuardHit result = guard ? guard.Resolve(hit) : GuardHit.Unprotected;
            float coefficient = result == GuardHit.Blocked ? definition.guardedDamageMultiplier
                : result == GuardHit.Unprotected && guard && guard.IsBroken ? definition.guardBrokenDamageMultiplier : 1f;
            int amount = Mathf.Min(Current, CombatMath.Damage(hit.attack, hit.multiplier, definition ? definition.defense : 4, coefficient));
            Current -= amount; VisibleUntil = Time.time + 3f;
            // Feedback belongs to successful damage, including lethal hits and damage from other sources.
            CombatFeedback.Ensure().Impact(hit.source, transform, amount);
            if (result != GuardHit.Unprotected)
                GetComponent<EnemyPresentation>()?.ShieldImpact(result == GuardHit.Broken);
            if (IsDead)
            {
                if (!brain) brain = GetComponent<EnemyBrain>();
                if (brain) brain.Die();
                Reward(); Died?.Invoke();
            }
            else if (result != GuardHit.Blocked) Damaged?.Invoke(hit, amount);
            return amount;
        }
        void Reward()
        {
            if (rewarded) return;
            rewarded = true;
            var quests = QuestSystem.Instance;
            if (quests && definition) quests.AddGold(UnityEngine.Random.Range(definition.goldMin, definition.goldMax + 1));
            if (definition && definition.drops != null)
                foreach (var drop in definition.drops)
                    if (drop != null && !string.IsNullOrWhiteSpace(drop.itemName) && UnityEngine.Random.value < drop.chance)
                        EnemyLoot.GiveOrDrop(drop.itemName, Mathf.Max(1, drop.amount), transform.position);
            if (quests && !string.IsNullOrWhiteSpace(questId) && !string.IsNullOrWhiteSpace(objective))
                quests.AddProgressOnce(questId, objective, StableId + ":wave:" + wave);
        }
        public string StableId
        {
            get
            {
                if (!string.IsNullOrEmpty(sourceId)) return sourceId;
                string path = transform.name;
                for (var t = transform; t; t = t.parent) path = t.GetSiblingIndex() + "/" + path;
                return gameObject.scene.path + ":" + path;
            }
        }
    }
}
