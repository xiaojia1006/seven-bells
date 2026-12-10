using UnityEngine;
using UnityEngine.SceneManagement;

namespace FantasyKingdom.Health
{
    public static class PlayerHealthBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { SceneManager.sceneLoaded -= Loaded; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Install()
        {
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
            Configure();
        }
        static void Loaded(Scene scene, LoadSceneMode mode) { Configure(); }
        public static void Configure()
        {
            foreach (var player in Object.FindObjectsByType<SimplePlayerController>(FindObjectsInactive.Include))
                if (!player.GetComponent<PlayerHealth>()) player.gameObject.AddComponent<PlayerHealth>();
        }
    }
}

