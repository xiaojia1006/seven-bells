using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FantasyKingdom.Combat;

/// <summary>Builds the enemy assets once, and binds the existing model in the gameplay scene.</summary>
[InitializeOnLoad]
public static class EnemySetup
{
    const string Root = "Assets/Resources/Combat";
    const string DefinitionPath = Root + "/Barbarian.asset";
    const string ControllerPath = Root + "/BarbarianEnemy.controller";
    const string PrefabPath = "Assets/KayKitAdventurers/Barbarian_Enemy.prefab";
    const string DemoPath = "Assets/Scenes/Demo.unity";
    const string ReportPath = "Temp/CodexValidation/enemy-setup.txt";
    static EnemySetup()
    {
        EditorApplication.delayCall += AutoSetup;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) CombatBootstrap.Install();
        };
    }
    static void AutoSetup()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += AutoSetup; return; }
        if (EditorApplication.isPlayingOrWillChangePlaymode) { CombatBootstrap.Install(); return; }
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        bool needsGuard = controller && !controller.layers[0].stateMachine.states.Any(s => s.state.name == "Guard");
        if (!File.Exists(DefinitionPath) || !File.Exists(PrefabPath) || needsGuard) Setup();
    }
    [MenuItem("Tools/Seven Bells/配置场景蛮族敌人")]
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var report = new StringBuilder();
        Directory.CreateDirectory("Temp/CodexValidation");
        try
        {
            Directory.CreateDirectory(Root); AssetDatabase.Refresh();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KayKitAdventurers/Barbarian.fbx");
            if (!model) throw new InvalidOperationException("Barbarian model missing.");
            var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/KayKitAdventurers/Barbarian.fbx").OfType<AnimationClip>().ToArray();
            AnimationClip Clip(string name) => clips.FirstOrDefault(c => c.name == name)
                ?? throw new InvalidOperationException("Missing enemy animation: " + name);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
                var machine = controller.layers[0].stateMachine;
                var locomotion = machine.AddState("Locomotion"); machine.defaultState = locomotion;
                var blend = new BlendTree { name = "EnemyLocomotion", blendParameter = "Speed", useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(blend, controller);
                blend.AddChild(Clip("Idle"), 0f); blend.AddChild(Clip("Walking_A"), 1.5f); blend.AddChild(Clip("Running_A"), 3.2f);
                locomotion.motion = blend;
                machine.AddState("Attack").motion = Clip("1H_Melee_Attack_Chop");
                machine.AddState("Hit").motion = Clip("Hit_A");
                var death = machine.AddState("Death"); death.motion = Clip("Death_A");
                // Hold the last death frame; never return a corpse to locomotion.
            }
            var enemyMachine = controller.layers[0].stateMachine;
            var guardState = enemyMachine.states.FirstOrDefault(s => s.state.name == "Guard").state;
            if (!guardState) guardState = enemyMachine.AddState("Guard");
            guardState.motion = Clip("Blocking");
            enemyMachine.states.First(s => s.state.name == "Attack").state.motion = Clip("1H_Melee_Attack_Chop");
            EditorUtility.SetDirty(controller);
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefinitionPath);
            if (!definition)
            {
                definition = ScriptableObject.CreateInstance<EnemyDefinition>();
                AssetDatabase.CreateAsset(definition, DefinitionPath);
            }
            definition.animatorController = controller; EditorUtility.SetDirty(definition);
            if (!File.Exists(PrefabPath))
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                try
                {
                    go.name = "Barbarian_Enemy";
                    CombatBootstrap.ConfigureBarbarian(go, definition);
                    go.AddComponent<EnemyHealth>().definition = definition;
                    PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
            else
            {
                var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                try { CombatBootstrap.ConfigureEquipment(contents, definition); PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath); }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            AssetDatabase.SaveAssets();
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(DemoPath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(DemoPath, OpenSceneMode.Additive);
            bool wasDirty = scene.isDirty;
            int bound = 0;
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                foreach (var animator in root.GetComponentsInChildren<Animator>(true))
                {
                    if (animator.name != "Barbarian" || animator.GetComponentInParent<SimplePlayerController>()) continue;
                    Undo.RegisterFullObjectHierarchyUndo(animator.gameObject, "Configure barbarian enemy");
                    CombatBootstrap.ConfigureBarbarian(animator.gameObject, definition);
                    var health = animator.GetComponent<EnemyHealth>();
                    if (!health) health = animator.gameObject.AddComponent<EnemyHealth>();
                    health.definition = definition;
                    EditorUtility.SetDirty(animator.gameObject); bound++;
                }
                if (bound > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!wasDirty) EditorSceneManager.SaveScene(scene);
                    else report.AppendLine("Scene had unsaved edits: enemy configured in memory; save the scene to persist all current edits.");
                }
                report.AppendLine("PASS enemy definition, dedicated controller, reusable prefab generated.");
                report.AppendLine("Bound existing scene barbarians: " + bound);
                report.AppendLine("Scene: " + scene.path + " dirty=" + scene.isDirty);
                report.AppendLine("Stats: HP 120 / DEF 4 / ATK 18. Controls: LMB or K; E potion.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            File.WriteAllText(ReportPath, report.ToString());
            Debug.Log(report.ToString());
        }
        catch (Exception e) { File.WriteAllText(ReportPath, report + "FAIL " + e); Debug.LogException(e); }
    }
}
