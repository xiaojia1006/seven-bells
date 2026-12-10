using UnityEngine;

namespace FantasyKingdom.Health
{
    /// <summary>Add to a world trigger. Tick timing is per player, never per capsule contact.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class HealthHazard : MonoBehaviour
    {
        [Min(1)] public int damage = 10;
        [Min(.1f)] public float interval = 1f;
        float nextTick;
        void Reset() { GetComponent<Collider>().isTrigger = true; }
        void OnTriggerStay(Collider other)
        {
            var player = other.GetComponentInParent<PlayerHealth>();
            if (!player || player != PlayerHealth.Active || Time.time < nextTick) return;
            if (player.TakeDamage(damage) > 0) nextTick = Time.time + Mathf.Max(.1f, interval);
        }
    }
}
