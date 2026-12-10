using UnityEngine;

namespace FantasyKingdom.Quests
{
    /// <summary>Call Activate from a UnityEvent for pickup, death or interaction. Automatic entry is optional.</summary>
    public sealed class QuestObjectiveTrigger : MonoBehaviour
    {
        public string questId;
        public string objectiveDescription;
        [Min(1)] public int amount = 1;
        public bool triggerOnce = true;
        public bool activateOnPlayerEntry;
        [Tooltip("Give spawned targets a stable unique ID when progress must survive reloads.")]
        public string sourceId;

        public void Activate()
        {
            var system = QuestSystem.Instance;
            if (!system) return;
            if (triggerOnce) system.AddProgressOnce(questId, objectiveDescription, StableSourceId(), amount);
            else system.AddProgress(questId, objectiveDescription, amount);
        }

        string StableSourceId()
        {
            if (!string.IsNullOrEmpty(sourceId)) return sourceId;
            string path = "";
            for (var t = transform; t; t = t.parent) path = "/" + t.GetSiblingIndex() + ":" + t.name + path;
            return gameObject.scene.path + path;
        }

        void OnTriggerEnter(Collider other)
        {
            if (activateOnPlayerEntry && other.GetComponentInParent<SimplePlayerController>()) Activate();
        }
    }
}
