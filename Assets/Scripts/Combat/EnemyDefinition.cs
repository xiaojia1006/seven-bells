using System;
using UnityEngine;

namespace FantasyKingdom.Combat
{
    [Serializable]
    public sealed class AttackDef
    {
        public string animationState = "Attack";
        [Min(1)] public int damage = 18;
        [Min(.4f)] public float windup = .5f;
        [Min(.1f)] public float duration = .75f;
        public Vector2 hitWindow = new Vector2(.35f, .55f);
        [Min(.1f)] public float range = 2.2f;
        [Range(1f, 360f)] public float angle = 100f;
        [Min(0f)] public float knockback = .6f;
        [Min(0f)] public float recovery = .8f;
    }

    [Serializable]
    public sealed class DropEntry
    {
        public string itemName = "Healing Potion";
        [Range(0f, 1f)] public float chance = .15f;
        [Min(1)] public int amount = 1;
    }

    [CreateAssetMenu(menuName = "Seven Bells/Enemy Definition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public string displayName = "蛮族守卫";
        [Min(1)] public int maxHealth = 120;
        [Min(0)] public int defense = 4;
        [Min(.1f)] public float moveSpeed = 3.2f;
        public float sightRange = 12f, sightAngle = 60f;
        public float hearingRange = 6f, runningHearingRange = 10f;
        public float alertTime = .6f, forgetDistance = 18f, forgetTime = 6f;
        public float attackDistance = 2f, stoppingDistance = 1.8f;
        public float staggerTime = .25f, heavyStaggerTime = 1.2f, knockback = .8f;
        public float aggroRadius = 10f, patrolRadius = 3f;
        [Min(1)] public int tokenCost = 1;
        public int goldMin = 8, goldMax = 12;
        public AttackDef[] attackList = { new AttackDef() };
        public DropEntry[] drops = { new DropEntry(), new DropEntry { itemName = "Iron Sword", chance = .02f } };
        public RuntimeAnimatorController animatorController;
        [Header("Shield Defense")]
        public bool canGuard = true;
        [Range(1f, 180f)] public float guardAngle = 120f;
        [Range(0f, 1f)] public float guardedDamageMultiplier = .2f;
        [Min(.1f)] public float guardRaiseTime = .25f;
        [Min(.3f)] public float guardDuration = 1.8f;
        [Min(.1f)] public float guardCooldown = 4f;
        [Min(.1f)] public float guardDistance = 3.2f;
        [Min(1)] public int guardBlockLimit = 3;
        [Min(.1f)] public float guardBreakStun = 1.2f;
        [Min(1f)] public float guardBrokenDamageMultiplier = 1.5f;
    }
}
