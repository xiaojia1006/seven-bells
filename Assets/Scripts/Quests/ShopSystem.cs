using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FantasyKingdom.Quests
{
    public enum ShopCategory { Weapons, Armor, Potions, Goods }

    [Serializable]
    public sealed class ShopItem
    {
        public string id;
        public string itemName;
        public ShopCategory category;
        public string icon;
        [Min(1)] public int buyPrice = 10;
        [Min(0)] public int sellPrice = 5;
        [Min(0)] public int stock = 10;
        public string rarity = "COMMON";
        [TextArea] public string description;
    }

    [DefaultExecutionOrder(-90)]
    public sealed class ShopSystem : MonoBehaviour
    {
        public static ShopSystem Instance { get; private set; }
        [SerializeField] string shopName = "MILLBROOK MARKET";
        [SerializeField] List<ShopItem> items = new List<ShopItem>();
        public IReadOnlyList<ShopItem> Items => items;
        public string ShopName => shopName;
        const string StockKey = "FantasyKingdom.Shop.Stock.v1";
        ShopUI ui;

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            if (items.Count == 0) AddDefaults();
            LoadStock();
            ui = GetComponent<ShopUI>() ?? gameObject.AddComponent<ShopUI>();
        }
        void OnDestroy() { if (Instance == this) Instance = null; }
        public int Stock(ShopItem item) => Mathf.Max(0, item.stock);
        public bool Buy(ShopItem item, int amount)
        {
            if (item == null || !items.Contains(item) || item.buyPrice < 0 || amount <= 0 || Stock(item) < amount || !QuestSystem.Instance) return false;
            if (!InventorySystem.Ensure().CanAdd(item.itemName, amount)) return false;
            long total = (long)item.buyPrice * amount;
            if (total > int.MaxValue || !QuestSystem.Instance.TrySpendGold((int)total)) return false;
            if (!QuestSystem.Instance.TryAddItem(item.itemName, amount)) { QuestSystem.Instance.AddGold((int)total); return false; }
            item.stock -= amount;
            SaveStock(); return true;
        }
        public bool Sell(ShopItem item, int amount)
        {
            if (item == null || !items.Contains(item) || amount <= 0 || !QuestSystem.Instance || item.sellPrice <= 0) return false;
            long total = (long)item.sellPrice * amount;
            if (total > int.MaxValue || total > int.MaxValue - QuestSystem.Instance.Gold) return false;
            if (!QuestSystem.Instance.TryRemoveItem(item.itemName, amount)) return false;
            QuestSystem.Instance.AddGold((int)total);
            item.stock = (int)Math.Min(999L, (long)item.stock + amount); SaveStock(); return true;
        }
        void SaveStock() { var data = new StockData(); foreach (var item in items) { data.ids.Add(item.id); data.amounts.Add(item.stock); } PlayerPrefs.SetString(StockKey, JsonUtility.ToJson(data)); PlayerPrefs.Save(); }
        public string CaptureSave() { SaveStock(); return PlayerPrefs.GetString(StockKey); }
        public void RestoreSave(string json) { PlayerPrefs.SetString(StockKey, json); LoadStock(); PlayerPrefs.Save(); }
        void LoadStock()
        {
            if (!PlayerPrefs.HasKey(StockKey)) { SaveStock(); return; }
            try { var data = JsonUtility.FromJson<StockData>(PlayerPrefs.GetString(StockKey)); if (data == null) return; for (int i = 0; i < data.ids.Count && i < data.amounts.Count; i++) { var item = items.Find(x => x.id == data.ids[i]); if (item != null) item.stock = Mathf.Max(0, data.amounts[i]); } }
            catch (Exception e) { Debug.LogWarning("Shop stock save could not be read: " + e.Message); }
        }
        [Serializable] sealed class StockData { public List<string> ids = new List<string>(); public List<int> amounts = new List<int>(); }
        void AddDefaults()
        {
            Add("iron-sword", "Iron Sword", ShopCategory.Weapons, "icon_sword", 120, 60, 6, "COMMON", "A dependable blade from the village forge.");
            Add("steel-dagger", "Steel Dagger", ShopCategory.Weapons, "icon_dagger", 85, 42, 9, "COMMON", "Light, quick, and easy to carry.");
            Add("wood-bow", "Hunter's Bow", ShopCategory.Weapons, "icon_bow", 140, 70, 3, "RARE", "A balanced bow for the north road.");
            Add("oak-staff", "Oak Staff", ShopCategory.Weapons, "icon_staff", 95, 47, 4, "COMMON", "A sturdy walking staff tipped with iron.");
            Add("iron-helmet", "Iron Helmet", ShopCategory.Armor, "icon_helmet", 280, 140, 2, "RARE", "A well-fitted helmet with a bright crest.");
            Add("traveler-armor", "Traveler's Armor", ShopCategory.Armor, "icon_armor", 210, 105, 5, "COMMON", "Padded armor for the road ahead.");
            Add("leather-boots", "Leather Boots", ShopCategory.Armor, "icon_boots", 90, 45, 7, "COMMON", "Soft soles and sturdy stitching.");
            Add("leather-gloves", "Leather Gloves", ShopCategory.Armor, "icon_gloves", 60, 30, 8, "COMMON", "Keep your hands safe at work.");
            Add("health-potion", "Healing Potion", ShopCategory.Potions, "icon_potion_red", 45, 22, 12, "COMMON", "A bright red tonic for weary adventurers.");
            Add("mana-potion", "Mana Potion", ShopCategory.Potions, "icon_potion_blue", 60, 30, 9, "COMMON", "A cool blue draught for spellcasters.");
            Add("silver-ring", "Silver Ring", ShopCategory.Goods, "icon_ring", 780, 390, 1, "EPIC", "A finely worked ring from the old kingdom.");
            Add("royal-map", "Royal Map", ShopCategory.Goods, "icon_map", 190, 95, 2, "RARE", "Roads and crossings marked by royal surveyors.");
            Add("red-cloth", "Bolt of Red Cloth", ShopCategory.Goods, "icon_cloth", 150, 60, 4, "RARE", "Dyed in the village vats for festival finery.");
            Add("old-key", "Old Brass Key", ShopCategory.Goods, "icon_key", 40, 20, 1, "COMMON", "Its worn teeth may fit an equally old lock.");
            Add("bread", "Fresh Bread", ShopCategory.Goods, "icon_bread", 8, 4, 24, "COMMON", "Still warm from the baker's oven.");
            Add("iron-ore", "Iron Ore", ShopCategory.Goods, "icon_ore", 35, 17, 15, "COMMON", "Unrefined ore from the eastern mine.");
        }
        void Add(string id, string name, ShopCategory category, string icon, int buy, int sell, int stock, string rarity, string desc)
        { items.Add(new ShopItem { id = id, itemName = name, category = category, icon = icon, buyPrice = buy, sellPrice = sell, stock = stock, rarity = rarity, description = desc }); }
    }

    public static class ShopRuntimeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateService()
        {
            if(ShopSystem.Instance)return;
            var root=new GameObject("Shop System");root.AddComponent<ShopSystem>();
        }
    }
}



