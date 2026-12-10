using System;
using System.Collections.Generic;
using UnityEngine;

namespace FantasyKingdom.Quests
{
    public enum EquipmentSlot { None, Head, Chest, Legs, Feet, Hands, Weapon, Shield, Ring, Amulet }

    public sealed class InventoryItem
    {
        public string Name, Icon, Rarity, Description;
        public ShopCategory Category;
        public EquipmentSlot Slot;
        public int Power, RestoreHealth, RestoreMana;
        public float Weight;
        public bool QuestItem;
        public bool Consumable => RestoreHealth > 0 || RestoreMana > 0;
    }

    /// <summary>Shared inventory for shop purchases, rewards and equipment. Legacy count keys remain compatible.</summary>
    public sealed class InventorySystem : MonoBehaviour
    {
        public const int Capacity = 40;
        const string SaveKey = "FantasyKingdom.Inventory.v1";
        public static InventorySystem Instance { get; private set; }
        readonly Dictionary<string, InventoryItem> catalog = new Dictionary<string, InventoryItem>(StringComparer.Ordinal);
        [Serializable] sealed class State
        {
            public List<string> names = new List<string>();
            public List<string> locked = new List<string>();
            public List<string> equipped = new List<string>();
            public int health = 100, mana = 100;
        }
        State state = new State();
        public event Action Changed;
        public event Action<int, int> HealthChanged;
        public const int MaxHealth = 100;
        public bool IsDead => Health <= 0;
        public int Health => state.health;
        public int Mana => state.mana;
        public IReadOnlyList<string> Names => state.names;
        public int UsedSlots { get { int n = 0; foreach (var name in state.names) if (Count(name) > 0) n++; return n; } }
        public float Weight { get { float n = 0; foreach (var name in state.names) n += Find(name).Weight * Count(name); return n; } }
        public int Attack => 10 + TotalPower(true);
        public int Defense => TotalPower(false);
        int TotalPower(bool weapon) { int n = 0; foreach (var name in state.equipped) { var item = Find(name); if ((item.Slot == EquipmentSlot.Weapon) == weapon) n += item.Power; } return n; }

        public static InventorySystem Ensure()
        {
            if (!Instance) new GameObject("Inventory System").AddComponent<InventorySystem>();
            return Instance;
        }
        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            if (PlayerPrefs.HasKey(SaveKey))
                try { state = JsonUtility.FromJson<State>(PlayerPrefs.GetString(SaveKey)) ?? new State(); }
                catch (Exception e) { Debug.LogWarning("Inventory save could not be read: " + e.Message); }
            state.names = state.names ?? new List<string>(); state.locked = state.locked ?? new List<string>(); state.equipped = state.equipped ?? new List<string>();
            state.names.RemoveAll(string.IsNullOrWhiteSpace);
            var seen = new HashSet<string>(); state.names.RemoveAll(n => !seen.Add(n));
            state.health = Mathf.Clamp(state.health, 0, 100); state.mana = Mathf.Clamp(state.mana, 0, 100);
            // Known pre-inventory rewards and wares are discovered without changing their counts.
            foreach (var name in new[] { "Silver Thread", "Wellkeeper's Token", "Healing Potion", "Wolf Fang Charm", "Royal Seal" }) Register(name);
            gameObject.AddComponent<InventoryUI>();
        }
        void Start() { SyncCatalog(); ReconcileEquipment(); Save(); }
        void OnDestroy() { if (Instance == this) Instance = null; }
        public void SyncCatalog()
        {
            if (!ShopSystem.Instance) return;
            foreach (var item in ShopSystem.Instance.Items) { catalog.Remove(item.itemName); Register(item.itemName); }
        }
        void Register(string name) { if (!state.names.Contains(name)) state.names.Add(name); }
        public int Count(string name) => string.IsNullOrEmpty(name) ? 0 : Mathf.Max(0, PlayerPrefs.GetInt("FKQuest.Item." + name, 0));
        public bool IsLocked(string name) => state.locked.Contains(name);
        public bool IsEquipped(string name) => state.equipped.Contains(name);
        public string Equipped(EquipmentSlot slot) => state.equipped.Find(n => Find(n).Slot == slot);
        public int Available(string name) => IsLocked(name) ? 0 : Mathf.Max(0, Count(name) - (IsEquipped(name) ? 1 : 0));
        public bool CanAdd(string name, int amount = 1) => !string.IsNullOrWhiteSpace(name) && amount > 0 && (long)Count(name) + amount <= int.MaxValue && (Count(name) > 0 || UsedSlots < Capacity);
        public bool TryAdd(string name, int amount = 1)
        {
            if (!CanAdd(name, amount)) return false;
            Register(name); PlayerPrefs.SetInt("FKQuest.Item." + name, Count(name) + amount); Save(); return true;
        }
        public bool TryRemove(string name, int amount = 1)
        {
            if (amount <= 0 || Available(name) < amount) return false;
            PlayerPrefs.SetInt("FKQuest.Item." + name, Count(name) - amount); Save(); return true;
        }
        public bool ToggleLock(string name)
        {
            if (Count(name) == 0) return false;
            if (!state.locked.Remove(name)) state.locked.Add(name); Save(); return true;
        }
        public bool Equip(string name, EquipmentSlot target = EquipmentSlot.None)
        {
            var item = Find(name);
            if (Count(name) == 0 || item.Slot == EquipmentSlot.None || (target != EquipmentSlot.None && target != item.Slot)) return false;
            state.equipped.RemoveAll(n => Find(n).Slot == item.Slot); state.equipped.Add(name); Save(); return true;
        }
        public bool Unequip(string name) { if (!state.equipped.Remove(name)) return false; Save(); return true; }
        public bool Use(string name)
        {
            var item = Find(name);
            if (IsDead || !item.Consumable || Available(name) < 1 || !((item.RestoreHealth > 0 && Health < MaxHealth) || (item.RestoreMana > 0 && Mana < 100))) return false;
            int before = Health;
            PlayerPrefs.SetInt("FKQuest.Item." + name, Count(name) - 1);
            state.health = (int)Math.Min(MaxHealth, (long)Health + Math.Max(0, item.RestoreHealth));
            state.mana = (int)Math.Min(100, (long)Mana + Math.Max(0, item.RestoreMana));
            Save(); if (before != Health) HealthChanged?.Invoke(before, Health); return true;
        }
        public void ApplyDamage(int amount)
        {
            if (FantasyKingdom.Health.PlayerHealth.Active) FantasyKingdom.Health.PlayerHealth.Active.TakeDamage(amount);
            else DamageDirect(amount);
        }
        internal int DamageDirect(int amount)
        {
            if (amount <= 0 || IsDead) return 0;
            int before = Health; state.health = (int)Math.Max(0L, (long)Health - amount);
            Save(); HealthChanged?.Invoke(before, Health); return before - Health;
        }
        public int Heal(int amount)
        {
            if (amount <= 0 || IsDead || Health == MaxHealth) return 0;
            int before = Health; state.health = (int)Math.Min(MaxHealth, (long)Health + amount);
            Save(); HealthChanged?.Invoke(before, Health); return Health - before;
        }
        internal void Revive()
        {
            int before = Health; state.health = MaxHealth; Save();
            if (before != Health) HealthChanged?.Invoke(before, Health);
        }
        public bool SpendMana(int amount) { if (amount < 0 || Mana < amount) return false; state.mana -= amount; Save(); return true; }
        public bool Discard(string name, int amount) => !Find(name).QuestItem && TryRemove(name, amount);
        public void Sort()
        {
            state.names.Sort((a, b) => { int c = Find(a).Category.CompareTo(Find(b).Category); return c == 0 ? string.Compare(a, b, StringComparison.Ordinal) : c; }); Save();
        }
        public void Swap(string a, string b)
        {
            int x = state.names.IndexOf(a), y = state.names.IndexOf(b);
            if (x < 0 || y < 0 || x == y) return;
            state.names[x] = b; state.names[y] = a; Save();
        }
        void ReconcileEquipment()
        {
            var slots = new HashSet<EquipmentSlot>();
            state.equipped.RemoveAll(n => string.IsNullOrEmpty(n) || Count(n) == 0 || Find(n).Slot == EquipmentSlot.None || !slots.Add(Find(n).Slot));
        }
        void Save() { PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(state)); PlayerPrefs.Save(); Changed?.Invoke(); }
        public string CaptureSave() => JsonUtility.ToJson(state);
        public void RestoreSave(string json, List<string> names, List<int> counts)
        {
            int before = Health;
            foreach (var name in state.names) PlayerPrefs.DeleteKey("FKQuest.Item." + name);
            state = JsonUtility.FromJson<State>(json) ?? new State();
            state.names = state.names ?? new List<string>(); state.locked = state.locked ?? new List<string>(); state.equipped = state.equipped ?? new List<string>();
            state.health = Mathf.Clamp(state.health, 1, MaxHealth); state.mana = Mathf.Clamp(state.mana, 0, 100);
            for (int i = 0; i < names.Count; i++) PlayerPrefs.SetInt("FKQuest.Item." + names[i], Mathf.Max(0, counts[i]));
            ReconcileEquipment(); Save(); HealthChanged?.Invoke(before, Health);
        }
        public InventoryItem Find(string name)
        {
            if (name == null) return null;
            if (catalog.TryGetValue(name, out var found)) return found;
            ShopItem ware = null;
            if (ShopSystem.Instance) foreach (var item in ShopSystem.Instance.Items) if (item.itemName == name) { ware = item; break; }
            var result = new InventoryItem { Name = name, Icon = ware?.icon ?? "icon_scroll", Rarity = ware?.rarity ?? "RARE", Category = ware?.category ?? ShopCategory.Goods, Description = ware?.description ?? "A keepsake earned on your adventures.", Weight = .2f };
            switch (result.Icon)
            {
                case "icon_sword": result.Slot = EquipmentSlot.Weapon; result.Power = 18; result.Weight = 3; break;
                case "icon_dagger": result.Slot = EquipmentSlot.Weapon; result.Power = 12; result.Weight = 1; break;
                case "icon_bow": result.Slot = EquipmentSlot.Weapon; result.Power = 22; result.Weight = 2; break;
                case "icon_staff": result.Slot = EquipmentSlot.Weapon; result.Power = 15; result.Weight = 2; break;
                case "icon_axe": result.Slot = EquipmentSlot.Weapon; result.Power = 24; result.Weight = 4; break;
                case "icon_helmet": result.Slot = EquipmentSlot.Head; result.Power = 8; result.Weight = 2; break;
                case "icon_armor": result.Slot = EquipmentSlot.Chest; result.Power = 15; result.Weight = 5; break;
                case "icon_boots": result.Slot = EquipmentSlot.Feet; result.Power = 4; result.Weight = 1; break;
                case "icon_gloves": result.Slot = EquipmentSlot.Hands; result.Power = 3; break;
                case "icon_shield": result.Slot = EquipmentSlot.Shield; result.Power = 12; result.Weight = 4; break;
                case "icon_ring": result.Slot = EquipmentSlot.Ring; result.Power = 5; break;
                case "icon_amulet": result.Slot = EquipmentSlot.Amulet; result.Power = 4; break;
            }
            if (name == "Healing Potion") { result.Icon = "icon_potion_red"; result.Category = ShopCategory.Potions; result.RestoreHealth = 40; }
            if (name == "Mana Potion") result.RestoreMana = 35;
            if (name == "Fresh Bread") result.RestoreHealth = 15;
            if (name == "Silver Thread") result.Icon = "icon_cloth";
            if (name == "Wolf Fang Charm") { result.Icon = "icon_amulet"; result.Slot = EquipmentSlot.Amulet; result.Power = 6; }
            if (name == "Wellkeeper's Token" || name == "Royal Seal") { result.Icon = "icon_coin"; result.QuestItem = true; }
            catalog[name] = result; return result;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap() { Ensure(); }
    }
}

