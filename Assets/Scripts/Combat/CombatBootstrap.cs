using UnityEngine;
using UnityEngine.SceneManagement;

namespace FantasyKingdom.Combat
{
    public static class CombatBootstrap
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
                if (!player.GetComponent<EnemyBrain>() && !player.GetComponent<PlayerCombat>()) player.gameObject.AddComponent<PlayerCombat>();
            var definition = Resources.Load<EnemyDefinition>("Combat/Barbarian");
            if (!definition) return;
            foreach (var animator in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude))
            {
                if (animator.name != "Barbarian" || animator.GetComponentInParent<SimplePlayerController>() || animator.GetComponentInParent<EnemyBrain>()) continue;
                ConfigureBarbarian(animator.gameObject, definition);
            }
            if (EnemyBrain.All.Count > 0)
            {
                CombatFeedback.Ensure();
                if (!Object.FindAnyObjectByType<EnemyNavigation>()) new GameObject("Enemy Navigation").AddComponent<EnemyNavigation>();
            }
        }
        public static void ConfigureBarbarian(GameObject go, EnemyDefinition definition)
        {
            var animator = go.GetComponentInChildren<Animator>();
            if (animator && definition.animatorController) animator.runtimeAnimatorController = definition.animatorController;
            ConfigureEquipment(go, definition);
            var body = go.GetComponent<Rigidbody>(); if (body) { body.isKinematic = true; body.useGravity = false; }
            var capsule = go.GetComponent<CharacterController>();
            if (!capsule)
            {
                capsule = go.AddComponent<CharacterController>();
                capsule.height = 2.6f; capsule.center = Vector3.up * 1.3f; capsule.radius = .4f;
                capsule.skinWidth = .025f; capsule.stepOffset = .3f;
            }
            var brain = go.GetComponent<EnemyBrain>();
            if (!brain) brain = go.AddComponent<EnemyBrain>();
            brain.definition = definition;
        }
        public static void ConfigureEquipment(GameObject go, EnemyDefinition definition)
        {
            bool shield = definition && definition.canGuard;
            foreach (var item in go.GetComponentsInChildren<Transform>(true))
                if (item.name == "2H_Axe" || item.name == "Mug" || item.name == "1H_Axe_Offhand" || item.name == "1H_Axe"
                    || item.name.EndsWith("Round_Shield", System.StringComparison.Ordinal))
                    item.gameObject.SetActive(shield ? item.name == "1H_Axe" || item.name.EndsWith("Round_Shield", System.StringComparison.Ordinal) : item.name == "2H_Axe");
        }
        public static void ResetEncounters()
        {
            EnemyAttackTokens.Reset();
            foreach (var enemy in Object.FindObjectsByType<EnemyBrain>(FindObjectsInactive.Exclude)) enemy.ResetEncounter();
            foreach (var loot in Object.FindObjectsByType<EnemyLoot>()) Object.Destroy(loot.gameObject);
        }
    }
}
