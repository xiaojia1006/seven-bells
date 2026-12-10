using UnityEngine;

namespace FantasyKingdom.Health
{
    [RequireComponent(typeof(Collider))]
    public sealed class HealthCheckpoint : MonoBehaviour
    {
        [Tooltip("Safe standing position. Keep outside hazards and above solid ground.")]
        public Transform respawnPoint;
        void Reset() { GetComponent<Collider>().isTrigger = true; }
        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<PlayerHealth>();
            if (player && player == PlayerHealth.Active) player.SetCheckpoint(respawnPoint ? respawnPoint : transform);
        }
    }
}
