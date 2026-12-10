using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FantasyKingdom.Quests
{
    public enum QuestKind { Main, Side, Bounty }

    [Serializable]
    public sealed class QuestObjective
    {
        public string description;
        [Min(1)] public int required = 1;
        [NonSerialized] public int progress;
        public bool Complete => progress >= Mathf.Max(1, required);
    }

    [Serializable]
    public sealed class QuestDefinition
    {
        public string id;
        public string title;
        public QuestKind kind;
        public string location;
        [TextArea(2, 5)] public string description;
        public string giver;
        public int level = 1;
        public int goldReward;
        public int experienceReward;
        public string itemReward;
        public List<QuestObjective> objectives = new List<QuestObjective>();
    }

    [DefaultExecutionOrder(-100)]
    public sealed class QuestSystem : MonoBehaviour
    {
        public static QuestSystem Instance { get; private set; }
        [SerializeField] List<QuestDefinition> quests = new List<QuestDefinition>();
        [SerializeField] string trackedQuestId;
        readonly HashSet<string> claimed = new HashSet<string>();
        readonly HashSet<string> consumedEvents = new HashSet<string>();
        const string SaveKey = "FantasyKingdom.Quests.v1";

        [Serializable] class SaveData
        {
            public List<string> accepted = new List<string>();
            public List<string> claimed = new List<string>();
            public List<string> tracked = new List<string>();
            public List<string> objectiveKeys = new List<string>();
            public List<int> progress = new List<int>();
            public List<string> consumedEvents = new List<string>();
        }

        public IReadOnlyList<QuestDefinition> Quests => quests;
        public string TrackedQuestId => trackedQuestId;
        public int Gold => PlayerPrefs.GetInt("FKQuest.Gold");
        public int Experience => PlayerPrefs.GetInt("FKQuest.XP");
        public event Action Changed;
        public event Action<QuestDefinition> QuestAccepted;

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (quests.Count == 0) AddSampleQuests();
            Load();
            foreach (var q in quests) if (q.objectives != null) foreach (var o in q.objectives) o.progress = Mathf.Clamp(o.progress, 0, Mathf.Max(1, o.required));
            if (string.IsNullOrEmpty(trackedQuestId) || Find(trackedQuestId) == null || !IsAccepted(trackedQuestId)) trackedQuestId = FirstAcceptedId();
        }

        void Update()
        {
            if (!Application.isFocused) return;
            bool journal = false, escape = false;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null) { journal = keyboard.jKey.wasPressedThisFrame; escape = keyboard.escapeKey.wasPressedThisFrame; }
#elif ENABLE_LEGACY_INPUT_MANAGER
            journal = Input.GetKeyDown(KeyCode.J); escape = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (journal && !InventoryUI.IsTyping) QuestJournal.Toggle();
            if (escape && QuestJournal.IsOpen) QuestJournal.Close();
        }

        public QuestDefinition Find(string id) => quests.Find(q => q != null && q.id == id);
        public bool IsAccepted(string id) => PlayerPrefs.GetInt("FKQuest.Accepted." + id, 0) != 0;
        public bool IsClaimed(string id) => claimed.Contains(id);
        public int GetItemCount(string itemName) => PlayerPrefs.GetInt("FKQuest.Item." + itemName, 0);
        public bool TrySpendGold(int amount)
        {
            if (amount < 0 || Gold < amount) return false;
            PlayerPrefs.SetInt("FKQuest.Gold", Gold - amount); PlayerPrefs.Save(); Notify(); return true;
        }
        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            PlayerPrefs.SetInt("FKQuest.Gold", (int)Math.Min(int.MaxValue, (long)Gold + amount)); PlayerPrefs.Save(); Notify();
        }
        public bool TryAddItem(string itemName, int amount = 1)
        {
            if (string.IsNullOrWhiteSpace(itemName) || amount <= 0) return false;
            if (!InventorySystem.Ensure().TryAdd(itemName, amount)) return false;
            Notify(); return true;
        }
        public bool TryRemoveItem(string itemName, int amount = 1)
        {
            if (string.IsNullOrWhiteSpace(itemName) || amount <= 0 || GetItemCount(itemName) < amount) return false;
            if (!InventorySystem.Ensure().TryRemove(itemName, amount)) return false;
            Notify(); return true;
        }
        public bool IsComplete(QuestDefinition q) => q != null && q.objectives != null && q.objectives.Count > 0 && q.objectives.TrueForAll(o => o.Complete);

        public bool Accept(string id)
        {
            var q = Find(id); if (q == null || IsAccepted(id) || IsClaimed(id)) return false;
            foreach (var objective in q.objectives) objective.progress = 0;
            consumedEvents.RemoveWhere(key => key.StartsWith(id + "|", StringComparison.Ordinal));
            PlayerPrefs.SetInt("FKQuest.Accepted." + id, 1);
            if (string.IsNullOrEmpty(trackedQuestId)) trackedQuestId = id;
            Save(); Notify(); QuestAccepted?.Invoke(q); return true;
        }

        public bool Abandon(string id)
        {
            if (Find(id) == null || !IsAccepted(id) || IsClaimed(id)) return false;
            PlayerPrefs.DeleteKey("FKQuest.Accepted." + id);
            if (trackedQuestId == id) trackedQuestId = FirstAcceptedId(id);
            Save(); Notify(); return true;
        }

        public bool Track(string id)
        {
            if (Find(id) == null || !IsAccepted(id) || IsClaimed(id)) return false;
            trackedQuestId = id; Save(); Notify(); return true;
        }

        public bool Claim(string id)
        {
            var q = Find(id); if (q == null || !IsAccepted(id) || !IsComplete(q) || IsClaimed(id)) return false;
            if (!AwardItem(q.itemReward)) return false;
            claimed.Add(id); PlayerPrefs.SetInt("FKQuest.Accepted." + id, 0);
            PlayerPrefs.SetInt("FKQuest.Gold", PlayerPrefs.GetInt("FKQuest.Gold") + q.goldReward);
            PlayerPrefs.SetInt("FKQuest.XP", PlayerPrefs.GetInt("FKQuest.XP") + q.experienceReward);
            if (trackedQuestId == id) trackedQuestId = FirstAcceptedId(id);
            Save(); Notify(); return true;
        }

        public bool CanReceiveReward(QuestDefinition q)
        {
            if (q == null) return false;
            ParseReward(q.itemReward, out var name, out var amount);
            return name.Length == 0 || InventorySystem.Ensure().CanAdd(name, amount);
        }

        static bool AwardItem(string reward)
        {
            ParseReward(reward, out var name, out var amount);
            return name.Length == 0 || InventorySystem.Ensure().TryAdd(name, amount);
        }

        static void ParseReward(string reward, out string name, out int amount)
        {
            name = reward == null ? "" : reward.Trim(); amount = 1;
            if (name.Length == 0) return;
            int marker = name.LastIndexOf(" x", StringComparison.OrdinalIgnoreCase);
            if (marker >= 0 && int.TryParse(name.Substring(marker + 2), out int parsed) && parsed > 0)
            { amount = parsed; name = name.Substring(0, marker).Trim(); }
        }

        public int GetProgress(string id, int objectiveIndex)
        {
            var q = Find(id); return q != null && objectiveIndex >= 0 && objectiveIndex < q.objectives.Count ? q.objectives[objectiveIndex].progress : 0;
        }

        public bool AddProgress(string id, int objectiveIndex, int amount = 1)
        {
            var q = Find(id);
            if (q == null || !IsAccepted(id) || IsClaimed(id) || objectiveIndex < 0 || objectiveIndex >= q.objectives.Count || amount <= 0) return false;
            var o = q.objectives[objectiveIndex]; int old = o.progress;
            o.progress = (int)Math.Min(Mathf.Max(1, o.required), (long)o.progress + amount);
            if (old == o.progress) return false;
            Save(); Notify(); return true;
        }

        public bool AddProgress(string id, string objectiveDescription, int amount = 1)
        {
            var q = Find(id); if (q == null) return false;
            int index = q.objectives.FindIndex(o => string.Equals(o.description, objectiveDescription, StringComparison.OrdinalIgnoreCase));
            return AddProgress(id, index, amount);
        }

        public bool AddProgressOnce(string id, string objective, string sourceId, int amount = 1)
        {
            if (string.IsNullOrEmpty(sourceId)) return false;
            string key = id + "|" + objective + "|" + sourceId;
            if (consumedEvents.Contains(key)) return false;
            // Record before saving/dispatching to prevent duplicate nested callbacks.
            consumedEvents.Add(key);
            if (AddProgress(id, objective, amount)) return true;
            consumedEvents.Remove(key); return false;
        }

        void Notify() { Changed?.Invoke(); }
        public string CaptureSave() { Save(); return PlayerPrefs.GetString(SaveKey); }
        public void RestoreSave(string json, List<string> accepted)
        {
            foreach (var q in quests)
            {
                PlayerPrefs.SetInt("FKQuest.Accepted." + q.id, accepted.Contains(q.id) ? 1 : 0);
                foreach (var o in q.objectives) o.progress = 0;
            }
            claimed.Clear(); consumedEvents.Clear(); trackedQuestId = null;
            PlayerPrefs.SetString(SaveKey, json); Load(); PlayerPrefs.Save(); Notify();
        }
        string FirstAcceptedId(string except = null) { foreach (var q in quests) if (q != null && q.id != except && IsAccepted(q.id) && !IsClaimed(q.id)) return q.id; return null; }

        void Save()
        {
            var data = new SaveData { tracked = new List<string> { trackedQuestId ?? "" }, claimed = new List<string>(claimed), consumedEvents = new List<string>(consumedEvents) };
            foreach (var q in quests) if (q != null) for (int i = 0; i < q.objectives.Count; i++) { data.objectiveKeys.Add(q.id + "|" + i); data.progress.Add(q.objectives[i].progress); }
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data)); PlayerPrefs.Save();
        }

        void Load()
        {
            if (!PlayerPrefs.HasKey(SaveKey))
            {
                // First run: seed the journal with the sample quest set.
                foreach (var q in quests) if (q != null) PlayerPrefs.SetInt("FKQuest.Accepted." + q.id, 1);
                trackedQuestId = quests.Count > 0 ? quests[0].id : null; Save(); return;
            }
            try
            {
                var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
                if (data == null) return;
                if (data.consumedEvents != null) foreach (var key in data.consumedEvents) consumedEvents.Add(key);
                claimed.Clear(); if (data.claimed != null) foreach (var id in data.claimed) claimed.Add(id);
                if (data.tracked != null && data.tracked.Count > 0) trackedQuestId = data.tracked[0];
                if (data.objectiveKeys == null || data.progress == null) return;
                for (int i = 0; i < data.objectiveKeys.Count && i < data.progress.Count; i++)
                {
                    var parts = data.objectiveKeys[i].Split('|'); if (parts.Length != 2) continue;
                    var q = Find(parts[0]); int index;
                    if (q != null && int.TryParse(parts[1], out index) && index >= 0 && index < q.objectives.Count) q.objectives[index].progress = Mathf.Max(0, data.progress[i]);
                }
            }
            catch (Exception e) { Debug.LogWarning("Quest save data could not be read: " + e.Message); }
        }

        void AddSampleQuests()
        {
            quests.Add(Make("millers-ledger", "The Miller's Ledger", QuestKind.Main, "Millbrook Village", "Aldric's ledger and coin box vanished three nights past. A goblin trail runs north from the old mill, and the village cannot pay the King's tithe until both are back in his hands.", "Aldric the Miller", 8, 240, 1200, "Silver Thread x2", "Search the abandoned mill", "Recover the miller's ledger", "Drive the goblins from the mill yard"));
            quests.Add(Make("broken-well", "The Broken Well", QuestKind.Main, "Market Square", "The market well has run dry. Find out what is blocking the waterway and restore the village supply.", "Mara, Market Keeper", 6, 180, 900, "Wellkeeper's Token", "Inspect the dry well", "Clear the blocked channel", "Report back to Mara"));
            quests.Add(Make("herbs-healer", "Herbs for the Healer", QuestKind.Side, "Chapel of Saint Aldric", "Sister Elowen needs healing herbs before nightfall.", "Sister Elowen", 3, 90, 450, "Healing Potion x2", "Gather moonleaf", "Deliver herbs to the chapel"));
            quests.Add(Make("north-gate", "Wolves at the North Gate", QuestKind.Side, "North Gate", "Wolves have been stalking travelers near the north road.", "Gate Warden", 9, 210, 1050, "Wolf Fang Charm", "Defeat the wolves", "Return to the gate warden"));
            quests.Add(Make("kings-road", "Bandits on the King's Road", QuestKind.Bounty, "King's Road", "A bounty has been posted for the bandits disrupting trade.", "Royal Bounty Board", 12, 400, 1800, "Royal Seal", "Defeat road bandits", "Collect the bounty"));
        }

        static QuestDefinition Make(string id, string title, QuestKind kind, string location, string description, string giver, int level, int gold, int xp, string item, params string[] objectives)
        {
            var q = new QuestDefinition { id = id, title = title, kind = kind, location = location, description = description, giver = giver, level = level, goldReward = gold, experienceReward = xp, itemReward = item };
            foreach (var text in objectives) q.objectives.Add(new QuestObjective { description = text, required = 1 });
            return q;
        }
    }

    public static class QuestRuntimeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateServices()
        {
            if (QuestSystem.Instance) return;
            var root = new GameObject("Quest System");
            root.AddComponent<QuestSystem>();
            root.AddComponent<QuestJournal>();
        }
    }
}
