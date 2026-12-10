using UnityEngine;
using FantasyKingdom.Health;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Combat
{
    // A full backpack leaves the reward in the world instead of silently deleting it.
    public sealed class EnemyLoot : MonoBehaviour
    {
        public string itemName;
        public int amount = 1;
        float nextTry;
        public static void GiveOrDrop(string item, int count, Vector3 position)
        {
            if (InventorySystem.Ensure().TryAdd(item, count)) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "战利品 · " + item; go.transform.position = position + Vector3.up * .35f;
            go.transform.localScale = Vector3.one * .3f;
            go.GetComponent<Collider>().isTrigger = true;
            var loot = go.AddComponent<EnemyLoot>(); loot.itemName = item; loot.amount = count;
        }
        void Update()
        {
            if (QuestJournal.IsAnyModalOpen || PlayerHealth.IsPlayerDead || Time.time < nextTry) return;
            nextTry = Time.time + .5f;
            if (PlayerHealth.Active && Vector3.Distance(transform.position, PlayerHealth.Active.transform.position) < 2f
                && InventorySystem.Ensure().TryAdd(itemName, amount)) Destroy(gameObject);
        }
    }
}
