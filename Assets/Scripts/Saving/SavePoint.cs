using UnityEngine;
using FantasyKingdom.Health;

namespace FantasyKingdom.Saving
{
    public sealed class SavePoint : MonoBehaviour
    {
        public string pointId = "millbrook-seal";
        public string location = "磨坊村 · 火漆封存点";
        [Min(1f)] public float interactionRange = 3.5f;
        public bool InRange => PlayerHealth.Active && !PlayerHealth.IsPlayerDead && Vector3.Distance(PlayerHealth.Active.transform.position, transform.position) <= interactionRange;
        public static SavePoint Nearest()
        {
            SavePoint nearest = null; float distance = float.PositiveInfinity;
            foreach (var point in FindObjectsByType<SavePoint>())
            {
                if (!point.isActiveAndEnabled || !point.InRange) continue;
                float d = Vector3.Distance(PlayerHealth.Active.transform.position, point.transform.position);
                if (d < distance) { distance = d; nearest = point; }
            }
            return nearest;
        }
        void OnDrawGizmosSelected() { Gizmos.color = new Color(1f,.7f,.2f); Gizmos.DrawWireSphere(transform.position, interactionRange); }
    }
}
