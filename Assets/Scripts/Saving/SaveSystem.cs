using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using FantasyKingdom.Health;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Saving
{
    [Serializable]
    public sealed class SaveRecord
    {
        public int version = 1;
        public string savedAt, scene, pointId, location, inventory, quests, stock;
        public Vector3 position;
        public Quaternion rotation;
        public float playSeconds, questProgress;
        public int gold, experience;
        public List<string> names = new List<string>(), accepted = new List<string>(), bells = new List<string>();
        public List<int> counts = new List<int>();
    }

    public sealed class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }
        public const int SlotCount = 3;
        public string Error { get; private set; }
        public float PlaySeconds { get; private set; }
        public readonly List<string> Bells = new List<string>();
        public bool IsLoading { get; private set; }
        UnityEngine.SceneManagement.Scene spawnedScene;
        public string DirectoryPath => Path.Combine(Application.persistentDataPath, "SealedRecords");
        public string SlotPath(int slot)
        {
            if (slot < 0 || slot >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(DirectoryPath, "slot-" + (slot + 1) + ".json");
        }
        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<SaveUI>();
        }
        void Update()
        {
            if (!QuestJournal.IsAnyModalOpen && Time.timeScale > 0 && PlayerHealth.Active) PlaySeconds += Time.deltaTime;
            var player = PlayerHealth.Active;
            if (!player || spawnedScene == player.gameObject.scene) return;
            if (FindObjectsByType<SavePoint>().Length > 0) { spawnedScene = player.gameObject.scene; return; }
            SpawnPoint(player); spawnedScene = player.gameObject.scene;
        }
        void SpawnPoint(PlayerHealth player)
        {
            var root = new GameObject("火漆封存点（自动生成）");
            root.transform.SetPositionAndRotation(player.transform.position + player.transform.right * 2.2f, player.transform.rotation);
            var point = root.AddComponent<SavePoint>(); point.pointId = "spawn-seal-" + player.gameObject.scene.name; point.location = "磨坊村 · 火漆封存点";
            var basePart = GameObject.CreatePrimitive(PrimitiveType.Cylinder); basePart.name = "火漆台座"; basePart.transform.SetParent(root.transform, false);
            basePart.transform.localPosition = new Vector3(0,.17f,0); basePart.transform.localScale = new Vector3(.7f,.17f,.7f); Destroy(basePart.GetComponent<Collider>());
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rim.name = "金色封边"; rim.transform.SetParent(root.transform, false);
            rim.transform.localPosition = new Vector3(0,.37f,0); rim.transform.localScale = new Vector3(.54f,.05f,.54f); Destroy(rim.GetComponent<Collider>());
            var wax = GameObject.CreatePrimitive(PrimitiveType.Sphere); wax.name = "封印蜡章"; wax.transform.SetParent(root.transform, false);
            wax.transform.localPosition = new Vector3(0,.65f,0); wax.transform.localScale = Vector3.one*.35f; Destroy(wax.GetComponent<Collider>());
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var bronze = new Material(shader); bronze.color = new Color(.24f,.12f,.055f); basePart.GetComponent<Renderer>().material = bronze;
            var gold = new Material(shader); gold.color = new Color(.95f,.63f,.19f); rim.GetComponent<Renderer>().material = gold;
            var red = new Material(shader); red.color = new Color(.56f,.09f,.075f); wax.GetComponent<Renderer>().material = red;
        }
        void OnDestroy() { if (Instance == this) Instance = null; }
        public bool Exists(int slot) => File.Exists(SlotPath(slot));
        public SaveRecord Read(int slot)
        {
            Error = null;
            try
            {
                if (!Exists(slot)) return null;
                var record = JsonUtility.FromJson<SaveRecord>(File.ReadAllText(SlotPath(slot)));
                Validate(record); return record;
            }
            catch (Exception e) { Error = "封存记录损坏或版本不兼容：" + e.Message; return null; }
        }
        static void Validate(SaveRecord r)
        {
            if (r == null || r.version != 1 || string.IsNullOrEmpty(r.scene) || string.IsNullOrEmpty(r.inventory) || string.IsNullOrEmpty(r.quests) || string.IsNullOrEmpty(r.stock)
                || r.names == null || r.counts == null || r.names.Count != r.counts.Count || r.accepted == null || r.bells == null
                || !Finite(r.position.x) || !Finite(r.position.y) || !Finite(r.position.z) || !Finite(r.playSeconds)
                || !Finite(r.rotation.x) || !Finite(r.rotation.y) || !Finite(r.rotation.z) || !Finite(r.rotation.w)) throw new InvalidDataException("无效的数据结构");
            // Parse embedded state before touching the running session.
            if (JsonUtility.FromJson<Payload>(r.inventory) == null || JsonUtility.FromJson<Payload>(r.quests) == null
                || JsonUtility.FromJson<Payload>(r.stock) == null) throw new InvalidDataException("存档数据损坏");
        }
        [Serializable] class Payload { public int health; }
        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        public bool Seal(int slot, SavePoint point)
        {
            Error = null;
            if (!point || !point.InRange || !PlayerHealth.Active || PlayerHealth.IsPlayerDead || IsLoading) { Error = "请在火漆封存点附近封存。"; return false; }
            try
            {
                var bag = InventorySystem.Ensure(); var quests = QuestSystem.Instance;
                if (!quests || !ShopSystem.Instance) throw new InvalidOperationException("游戏系统尚未就绪");
                var player = PlayerHealth.Active;
                var r = new SaveRecord { savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), scene = player.gameObject.scene.path,
                    pointId = point.pointId, location = point.location, position = player.transform.position, rotation = player.transform.rotation,
                    playSeconds = PlaySeconds, gold = quests.Gold, experience = quests.Experience, inventory = bag.CaptureSave(), quests = quests.CaptureSave(),
                    stock = ShopSystem.Instance.CaptureSave(), bells = new List<string>(Bells) };
                foreach (var name in bag.Names) { r.names.Add(name); r.counts.Add(bag.Count(name)); }
                int complete = 0, total = 0;
                foreach (var q in quests.Quests)
                {
                    if (quests.IsAccepted(q.id)) r.accepted.Add(q.id);
                    foreach (var o in q.objectives) { total++; if (o.Complete || quests.IsClaimed(q.id)) complete++; }
                }
                r.questProgress = total == 0 ? 0 : (float)complete / total;
                Validate(r); Directory.CreateDirectory(DirectoryPath);
                string path = SlotPath(slot), temporary = path + ".tmp";
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream)) { writer.Write(JsonUtility.ToJson(r, true)); writer.Flush(); stream.Flush(true); }
                if (File.Exists(path)) File.Replace(temporary, path, path + ".bak"); else File.Move(temporary, path);
                return true;
            }
            catch (Exception e) { Error = "封存失败：" + e.Message; Debug.LogWarning(Error); return false; }
        }
        public bool Delete(int slot)
        {
            try { string path = SlotPath(slot); File.Delete(path); File.Delete(path + ".bak"); File.Delete(path + ".tmp"); Error = null; return true; }
            catch (Exception e) { Error = "删除失败：" + e.Message; return false; }
        }
        public bool Load(int slot)
        {
            if (IsLoading) return false;
            var r = Read(slot); if (r == null) return false;
            // Current prototype has one gameplay scene. Refuse other scenes before modifying state.
            if (!PlayerHealth.Active || PlayerHealth.Active.gameObject.scene.path != r.scene) { Error = "请先进入此存档对应的游戏场景。"; return false; }
            if (!QuestSystem.Instance || !ShopSystem.Instance) { Error = "游戏系统尚未就绪。"; return false; }
            IsLoading = true;
            try
            {
                InventoryUI.Close(); ShopUI.Close(); QuestJournal.Close(); SaveUI.Close();
                InventorySystem.Ensure().RestoreSave(r.inventory, r.names, r.counts);
                PlayerPrefs.SetInt("FKQuest.Gold", r.gold); PlayerPrefs.SetInt("FKQuest.XP", r.experience);
                QuestSystem.Instance.RestoreSave(r.quests, r.accepted); ShopSystem.Instance.RestoreSave(r.stock);
                PlayerHealth.Active.RestoreSavePosition(r.position, r.rotation);
                PlaySeconds = Mathf.Max(0, r.playSeconds); Bells.Clear(); Bells.AddRange(r.bells);
                FantasyKingdom.Combat.CombatBootstrap.ResetEncounters();
                Physics.SyncTransforms(); return true;
            }
            catch (Exception e) { Error = "读取失败：" + e.Message; Debug.LogError(Error); return false; }
            finally { IsLoading = false; }
        }
        public void RingBell(string stableId) { if (!string.IsNullOrWhiteSpace(stableId) && !Bells.Contains(stableId) && Bells.Count < 7) Bells.Add(stableId); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Install() { if (!Instance) new GameObject("Sealed Records").AddComponent<SaveSystem>(); }
    }
}
