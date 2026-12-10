using UnityEngine;

namespace FantasyKingdom.Quests
{
    /// <summary>Put on an NPC or board, then wire Offer() to its interaction UnityEvent.</summary>
    public sealed class QuestOffer : MonoBehaviour
    {
        public string questId;
        public bool trackWhenAccepted = true;

        public void Offer()
        {
            var system = QuestSystem.Instance;
            if (!system || !system.Accept(questId)) return;
            if (trackWhenAccepted) system.Track(questId);
        }
    }
}
