using UnityEngine;
using FantasyKingdom.Quests;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FantasyKingdom.Health
{
    /// <summary>Player lifetime and world integration. Inventory owns the persisted health value.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerHealth : MonoBehaviour
    {
        public static PlayerHealth Active { get; private set; }
        public static bool IsPlayerDead => Active && Active.IsDead;
        [Range(0f, 1f)] public float lowHealthThreshold = .4f;
        [Min(0f)] public float hitInvulnerability = .6f;
        [Min(0f)] public float potionCooldown = 1.5f;
        [Tooltip("Distance below the checkpoint that counts as falling out of the world.")]
        [Min(10f)] public float fallLimit = 60f;
        [Header("Fall Damage")]
        [Min(0f)] public float safeFallHeight = 5f;
        [Min(.1f)] public float lethalFallHeight = 20f;
        InventorySystem bag;
        SimplePlayerController movement;
        CharacterController capsule;
        Vector3 checkpoint;
        Quaternion checkpointRotation;
        float nextHit, nextPotion, animatorSpeed = 1f;
        bool deadPresentation;
        CursorLockMode previousLock;
        bool previousVisible;
        public int Current => bag ? bag.Health : 0;
        public bool IsDead => bag && bag.IsDead;
        public bool IsLow => !IsDead && Current <= InventorySystem.MaxHealth * lowHealthThreshold;
        public float PotionRemaining => Mathf.Max(0f, nextPotion - Time.time);
        public string Message { get; private set; }
        public float MessageUntil { get; private set; }

        void Awake()
        {
            capsule = GetComponent<CharacterController>();
            movement = GetComponent<SimplePlayerController>();
            checkpoint = transform.position; checkpointRotation = transform.rotation;
        }
        void OnEnable()
        {
            if (Active && Active != this) { enabled = false; return; }
            Active = this;
            bag = InventorySystem.Ensure(); bag.HealthChanged += OnHealthChanged;
            if (!GetComponent<PlayerHealthHUD>()) gameObject.AddComponent<PlayerHealthHUD>();
            if (IsDead) PresentDeath();
        }
        void OnDisable()
        {
            if (bag) bag.HealthChanged -= OnHealthChanged;
            RestorePresentation();
            if (Active == this) Active = null;
        }
        void Update()
        {
            if (IsDead) { if (!deadPresentation) PresentDeath(); return; }
            if (QuestJournal.IsAnyModalOpen || Time.timeScale <= 0f) return;
            if (transform.position.y < checkpoint.y - fallLimit) { TakeDamage(int.MaxValue, true); return; }
            if (!Application.isFocused) return;
            bool heal = false;
#if ENABLE_INPUT_SYSTEM
            heal = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            heal = Input.GetKeyDown(KeyCode.E);
#endif
            if (heal) QuickHeal();
        }
        public int TakeDamage(int amount, bool bypassInvulnerability = false)
        {
            if (amount <= 0 || IsDead || QuestJournal.IsAnyModalOpen || Time.timeScale <= 0f
                || (!bypassInvulnerability && Time.time < nextHit)) return 0;
            // Publish the cooldown before notifying listeners, so reentrant damage cannot bypass it.
            nextHit = Time.time + hitInvulnerability;
            return bag.DamageDirect(amount);
        }
        public int Heal(int amount) => bag ? bag.Heal(amount) : 0;
        public int TakeCombatDamage(int amount, Vector3 source, out bool blocked)
        {
            blocked = false;
            if (amount <= 0 || IsDead || QuestJournal.IsAnyModalOpen || Time.timeScale <= 0f
                || Time.time < nextHit) return 0;
            if (movement && movement.BlocksAttackFrom(source))
            {
                blocked = true;
                return 0;
            }
            return TakeDamage(amount);
        }
        public int CalculateFallDamage(float distance)
        {
            float safe = Mathf.Max(0f, safeFallHeight);
            if (float.IsNaN(distance) || distance <= safe) return 0;
            float lethal = Mathf.Max(safe + .1f, lethalFallHeight);
            float severity = Mathf.Clamp01((distance - safe) / (lethal - safe));
            // Ease in the impact: short accidental drops chip health, while only very high falls are lethal.
            return Mathf.CeilToInt(severity * severity * InventorySystem.MaxHealth);
        }
        public int ApplyFallDamage(float distance)
        {
            // Landing is a separate impact: combat/respawn invulnerability must not erase it.
            return TakeDamage(CalculateFallDamage(distance), true);
        }
        public bool QuickHeal()
        {
            if (FantasyKingdom.Saving.SavePoint.Nearest()) return false;
            if (IsDead || QuestJournal.IsAnyModalOpen || Time.timeScale <= 0f) return false;
            if (PotionRemaining > 0f) { Say("Potion is cooling down."); return false; }
            if (Current >= InventorySystem.MaxHealth) { Say("Health is already full."); return false; }
            if (!bag.Use("Healing Potion")) { Say(bag.IsLocked("Healing Potion") ? "Unlock your healing potions in the backpack." : "No healing potions. Visit the market [Q]."); return false; }
            nextPotion = Time.time + potionCooldown; Say("Health restored."); return true;
        }
        void Say(string value) { Message = value; MessageUntil = Time.unscaledTime + 3f; }
        void OnHealthChanged(int before, int after) { if (after <= 0) PresentDeath(); }
        void PresentDeath()
        {
            if (deadPresentation) return;
            InventoryUI.Close(); ShopUI.Close(); QuestJournal.Close();
            deadPresentation = true;
            previousLock = Cursor.lockState; previousVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (movement && movement.animator)
            {
                animatorSpeed = movement.animator.speed;
                movement.ResetAfterRespawn(); movement.animator.speed = 0f;
            }
        }
        void RestorePresentation()
        {
            if (!deadPresentation) return;
            deadPresentation = false;
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
            if (movement && movement.animator) movement.animator.speed = animatorSpeed;
        }
        public void SetCheckpoint(Transform point)
        {
            if (!point || IsDead) return;
            checkpoint = point.position; checkpointRotation = point.rotation; Say("Checkpoint reached.");
        }
        public bool Respawn()
        {
            if (!IsDead) return false;
            bool wasEnabled = capsule.enabled; capsule.enabled = false;
            transform.SetPositionAndRotation(checkpoint, checkpointRotation);
            capsule.enabled = wasEnabled;
            if (movement) movement.ResetAfterRespawn();
            bag.Revive(); RestorePresentation();
            nextHit = Time.time + 2f; nextPotion = 0f;
            return true;
        }
        public void RestoreSavePosition(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = capsule.enabled; capsule.enabled = false;
            transform.SetPositionAndRotation(position, rotation); capsule.enabled = wasEnabled;
            checkpoint = position; checkpointRotation = rotation;
            RestorePresentation(); if (movement) movement.ResetAfterRespawn();
            nextHit = Time.time + 2f; nextPotion = 0f;
        }
        [ContextMenu("Debug / Damage 20")] void DebugDamage() { if (Application.isPlaying) TakeDamage(20, true); }
        [ContextMenu("Debug / Set Low Health")] void DebugLow() { if (Application.isPlaying && Current > 18) TakeDamage(Current - 18, true); }
        [ContextMenu("Debug / Kill")] void DebugKill() { if (Application.isPlaying) TakeDamage(int.MaxValue, true); }
        [ContextMenu("Debug / Respawn")] void DebugRespawn() { if (Application.isPlaying) Respawn(); }
    }
}
