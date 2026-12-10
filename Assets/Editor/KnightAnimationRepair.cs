using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Repair only the project's knight locomotion assets and existing player components.</summary>
[InitializeOnLoad]
public static class KnightAnimationRepair
{
    const string ModelPath = "Assets/导入Unity-骑士/Knight.fbx";
    const string ControllerPath = "Assets/导入Unity-骑士/Knight_Animator.controller";

    static KnightAnimationRepair()
    {
        EditorApplication.delayCall += Repair;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static void OnSceneOpened(Scene scene, OpenSceneMode mode) => Repair();
    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) RepairPlayerReferences();
    }

    [MenuItem("Tools/修复玩家动画与绑定")]
    public static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        EnsureLoopingClips(ModelPath);
        RepairControllerMotions();
        var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
        ConfigureAttacks(controller, ModelPath);
        RepairPlayerReferences();
        WriteDiagnostics();
    }

    public static void EnsureLoopingClips(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null || !importer.importAnimation) return;
        var clips = importer.clipAnimations;
        if (clips.Length == 0) clips = importer.defaultClipAnimations;
        bool changed = false;
        foreach (var clip in clips)
        {
            string name = clip.name;
            bool locomotion = name.Equals("Idle", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Idle_", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Walk", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Walking_A", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Run", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Running_A", StringComparison.OrdinalIgnoreCase);
            locomotion |= name.Equals("Blocking", StringComparison.OrdinalIgnoreCase);
            if (!locomotion) continue;
            if (clip.loopTime && clip.loopPose && clip.lockRootRotation && clip.lockRootHeightY && clip.lockRootPositionXZ) continue;
            clip.loopTime = true;
            clip.loopPose = true;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
            changed = true;
        }
        if (!changed) return;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        Debug.Log("[Knight] Repaired looping and in-place locomotion clips.");
    }

    static void RepairPlayerReferences()
    {
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        foreach (var player in UnityEngine.Object.FindObjectsByType<SimplePlayerController>(FindObjectsInactive.Include))
        {
            if (EditorUtility.IsPersistent(player) || !player.gameObject.scene.IsValid()) continue;
            var animator = player.animator ? player.animator : player.GetComponentInChildren<Animator>(true);
            bool playerChanged = false, animatorChanged = false;
            if (animator && animator.runtimeAnimatorController == controller && (!animator.enabled || animator.speed == 0f))
            {
                Undo.RecordObject(animator, "Enable knight playback");
                animator.enabled = true;
                animator.speed = 1f;
                animatorChanged = true;
            }
            var body = player.GetComponent<Rigidbody>();
            if (body && (!body.isKinematic || body.useGravity))
            {
                Undo.RecordObject(body, "Prevent duplicate player physics");
                body.isKinematic = true;
                body.useGravity = false;
                EditorUtility.SetDirty(body);
                PrefabUtility.RecordPrefabInstancePropertyModifications(body);
                playerChanged = true;
            }
            if (animator && animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            {
                Undo.RecordObject(animator, "Keep player animation active");
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animatorChanged = true;
            }
            if (animator && player.animator != animator)
            {
                Undo.RecordObject(player, "Bind player animator");
                player.animator = animator;
                playerChanged = true;
            }
            if (!player.cameraTransform && Camera.main)
            {
                Undo.RecordObject(player, "Bind player camera");
                player.cameraTransform = Camera.main.transform;
                playerChanged = true;
            }
            // Leave custom animator controllers in place.
            if (animator && !animator.runtimeAnimatorController && controller && animator.avatar
                && AssetDatabase.GetAssetPath(animator.avatar) == ModelPath)
            {
                Undo.RecordObject(animator, "Bind knight controller");
                animator.runtimeAnimatorController = controller;
                animatorChanged = true;
            }
            if (animator && animator.applyRootMotion)
            {
                Undo.RecordObject(animator, "Use controller-owned movement");
                animator.applyRootMotion = false;
                animatorChanged = true;
            }
            if (playerChanged)
            {
                EditorUtility.SetDirty(player);
                PrefabUtility.RecordPrefabInstancePropertyModifications(player);
            }
            if (animatorChanged)
            {
                EditorUtility.SetDirty(animator);
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            }
            if (playerChanged || animatorChanged) EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        }
        foreach (var orbit in UnityEngine.Object.FindObjectsByType<ThirdPersonCamera>(FindObjectsInactive.Include))
        {
            var data = orbit.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (!data) data = Undo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(orbit.gameObject);
            if (data.renderPostProcessing) continue;
            Undo.RecordObject(data, "Match scene camera color grading");
            data.renderPostProcessing = true;
            data.volumeLayerMask |= 1;
            EditorUtility.SetDirty(data);
            PrefabUtility.RecordPrefabInstancePropertyModifications(data);
            EditorSceneManager.MarkSceneDirty(orbit.gameObject.scene);
        }
    }

    static void RepairControllerMotions()
    {
        var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
        if (!controller) return;
        var assets = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
        AnimationClip Find(string name) => Array.Find(assets, asset => asset is AnimationClip && asset.name == name) as AnimationClip;
        var idle = Find("Idle");
        var walk = Find("Walking_A");
        var run = Find("Running_A");
        if (!idle || !walk || !run)
        {
            Debug.LogError("[Knight] Missing imported Idle / Walking_A / Running_A clips.");
            return;
        }
        bool changed = false;
        foreach (var state in controller.layers[0].stateMachine.states)
        {
            var tree = state.state.motion as UnityEditor.Animations.BlendTree;
            if (!tree || tree.blendParameter != "Speed") continue;
            var children = tree.children;
            if (children.Length != 3) continue;
            var expected = new[] { idle, walk, run };
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].motion == expected[i]) continue;
                children[i].motion = expected[i];
                changed = true;
            }
            if (changed)
            {
                tree.children = children;
                EditorUtility.SetDirty(tree);
            }
        }
        if (changed) AssetDatabase.SaveAssets();
    }

    public static void ConfigureAttacks(UnityEditor.Animations.AnimatorController controller, string modelPath)
    {
        if (!controller || controller.layers.Length == 0) return;
        var machine = controller.layers[0].stateMachine;
        var locomotion = Array.Find(machine.states, entry => entry.state.name == "Locomotion").state;
        if (!locomotion) return;
        var assets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
        string[] clips = { "1H_Melee_Attack_Slice_Horizontal", "1H_Melee_Attack_Slice_Diagonal", "1H_Melee_Attack_Chop" };
        bool changed = false;
        var blocking = Array.Find(assets, asset => asset is AnimationClip && asset.name == "Blocking") as AnimationClip;
        if (blocking)
        {
            var guard = Array.Find(machine.states, entry => entry.state.name == "ShieldBlock").state;
            if (!guard) { guard = machine.AddState("ShieldBlock", new Vector3(720f, 0)); changed = true; }
            if (guard.motion != blocking || guard.tag != "Guard")
            {
                guard.motion = blocking; guard.tag = "Guard";
                EditorUtility.SetDirty(guard); changed = true;
            }
        }
        for (int i = 0; i < clips.Length; i++)
        {
            var clip = Array.Find(assets, asset => asset is AnimationClip && asset.name == clips[i]) as AnimationClip;
            if (!clip) { Debug.LogWarning($"[Knight] Missing attack clip: {clips[i]}"); continue; }
            clip = CreateEnhancedAttackClip(clip, modelPath, i + 1);
            string name = "Attack_" + (i + 1);
            var state = Array.Find(machine.states, entry => entry.state.name == name).state;
            if (!state) { state = machine.AddState(name, new Vector3(480f, i * 80f)); changed = true; }
            float attackSpeed = i == 2 ? 1.3f : 1.4f;
            if (!Mathf.Approximately(state.speed, attackSpeed))
            {
                state.speed = attackSpeed;
                EditorUtility.SetDirty(state);
                changed = true;
            }
            if (state.motion != clip || state.tag != "Attack")
            {
                state.motion = clip;
                state.tag = "Attack";
                EditorUtility.SetDirty(state);
                changed = true;
            }
            var exit = Array.Find(state.transitions, transition => transition.destinationState == locomotion);
            if (!exit) { exit = state.AddTransition(locomotion); changed = true; }
            if (!exit.hasExitTime || exit.exitTime != 0.95f || !exit.hasFixedDuration || exit.duration != 0.1f)
            {
                exit.hasExitTime = true;
                exit.exitTime = 0.95f;
                exit.hasFixedDuration = true;
                exit.duration = 0.1f;
                exit.interruptionSource = UnityEditor.Animations.TransitionInterruptionSource.None;
                EditorUtility.SetDirty(exit);
                changed = true;
            }
        }
        if (changed) { EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets(); }
    }

    // Create editable copies so FBX reimports never destroy the original animation.
    static AnimationClip CreateEnhancedAttackClip(AnimationClip source, string modelPath, int attack)
    {
        const float armAmplitude = 1.22f;
        const float torsoAmplitude = 1.15f;
        string directory = System.IO.Path.GetDirectoryName(modelPath).Replace('\\', '/');
        string path = $"{directory}/Attack_{attack}_Enhanced.anim";
        string signature = $"KnightAttackAmplitude_v1:{AssetDatabase.GetAssetDependencyHash(modelPath)}:{source.name}";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        var importer = AssetImporter.GetAtPath(path);
        if (existing && importer != null && importer.userData == signature) return existing;

        var enhanced = UnityEngine.Object.Instantiate(source);
        enhanced.name = $"Attack_{attack}_Enhanced";
        enhanced.hideFlags = HideFlags.None;
        int enhancedCurves = 0;
        foreach (var binding in AnimationUtility.GetCurveBindings(enhanced))
        {
            if (binding.type != typeof(Animator) || !string.IsNullOrEmpty(binding.path)) continue;
            string muscle = binding.propertyName;
            bool arm = muscle.StartsWith("Left Arm", StringComparison.Ordinal)
                || muscle.StartsWith("Right Arm", StringComparison.Ordinal)
                || muscle.StartsWith("Left Forearm", StringComparison.Ordinal)
                || muscle.StartsWith("Right Forearm", StringComparison.Ordinal)
                || muscle.StartsWith("Left Shoulder", StringComparison.Ordinal)
                || muscle.StartsWith("Right Shoulder", StringComparison.Ordinal);
            bool torso = muscle.StartsWith("Spine", StringComparison.Ordinal)
                || muscle.StartsWith("Chest", StringComparison.Ordinal)
                || muscle.StartsWith("UpperChest", StringComparison.Ordinal);
            if (!arm && !torso) continue;
            var curve = AnimationUtility.GetEditorCurve(enhanced, binding);
            if (curve == null || curve.length < 2) continue;
            float amplitude = arm ? armAmplitude : torsoAmplitude;
            // Anchor the change at the original opening pose to retain clean blends.
            float baseline = curve.Evaluate(0f);
            var keys = curve.keys;
            for (int key = 0; key < keys.Length; key++)
            {
                keys[key].value = baseline + (keys[key].value - baseline) * amplitude;
                keys[key].inTangent *= amplitude;
                keys[key].outTangent *= amplitude;
            }
            curve.keys = keys;
            AnimationUtility.SetEditorCurve(enhanced, binding, curve);
            enhancedCurves++;
        }
        // Keep timing, events, root translation and leg curves exactly as imported.
        if (enhancedCurves == 0)
        {
            UnityEngine.Object.DestroyImmediate(enhanced);
            Debug.LogError($"[Knight] No editable arm/torso muscle curves found in {source.name}.");
            return source;
        }
        if (existing)
        {
            EditorUtility.CopySerialized(enhanced, existing);
            UnityEngine.Object.DestroyImmediate(enhanced);
            EditorUtility.SetDirty(existing);
        }
        else
        {
            AssetDatabase.CreateAsset(enhanced, path);
            existing = enhanced;
        }
        AssetDatabase.SaveAssets();
        importer = AssetImporter.GetAtPath(path);
        if (importer != null)
        {
            importer.userData = signature;
            importer.SaveAndReimport();
        }
        Debug.Log($"[Knight] {existing.name}: enhanced {enhancedCurves} curves, arms +22%, torso +15%.");
        return existing;
    }

    static void WriteDiagnostics()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine("Player and camera diagnostics: " + DateTime.Now.ToString("s"));
        ValidateModelAnimation(report);
        foreach (var player in UnityEngine.Object.FindObjectsByType<SimplePlayerController>(FindObjectsInactive.Include))
        {
            var anim = player.animator;
            report.AppendLine($"Player={player.name}, enabled={player.enabled}, active={player.gameObject.activeInHierarchy}");
            if (!anim) { report.AppendLine("ERROR: No Animator"); continue; }
            report.AppendLine($"Animator={anim.name}, enabled={anim.enabled}, active={anim.gameObject.activeInHierarchy}, speed={anim.speed}, culling={anim.cullingMode}");
            report.AppendLine($"Avatar={anim.avatar}, valid={anim.avatar && anim.avatar.isValid}, human={anim.avatar && anim.avatar.isHuman}, controller={anim.runtimeAnimatorController}");
            if (anim.runtimeAnimatorController)
                foreach (var clip in anim.runtimeAnimatorController.animationClips)
                    report.AppendLine($"Clip={clip.name}, length={clip.length}, human={clip.humanMotion}, empty={clip.empty}, loop={clip.isLooping}");
        }
        foreach (var orbit in UnityEngine.Object.FindObjectsByType<ThirdPersonCamera>(FindObjectsInactive.Include))
        {
            var data = orbit.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            report.AppendLine($"Camera={orbit.name}, postProcessing={data && data.renderPostProcessing}, target={orbit.target}");
        }
        System.IO.Directory.CreateDirectory("Temp/CodexValidation");
        System.IO.File.WriteAllText("Temp/CodexValidation/player-camera-report.txt", report.ToString());
    }

    static void ValidateModelAnimation(System.Text.StringBuilder report)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (!model || !controller) { report.AppendLine("ERROR: Missing knight model or controller"); return; }
        var clone = UnityEngine.Object.Instantiate(model);
        clone.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            foreach (var renderer in clone.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            var animator = clone.GetComponentInChildren<Animator>(true);
            if (!animator || !animator.avatar || !animator.avatar.isValid)
            {
                report.AppendLine("ERROR: Imported knight has no valid Animator / Avatar");
                return;
            }
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.Rebind();
            var bones = clone.GetComponentsInChildren<Transform>(true);
            foreach (float speed in new[] { 0f, 3.5f, 7f })
            {
                animator.SetFloat("Speed", speed);
                animator.Play("Locomotion", 0, 0f);
                animator.Update(0f);
                var rotations = Array.ConvertAll(bones, bone => bone.localRotation);
                animator.Update(0.23f);
                int movingBones = 0;
                for (int i = 0; i < bones.Length; i++)
                    if (Quaternion.Angle(rotations[i], bones[i].localRotation) > 0.01f) movingBones++;
                report.AppendLine($"Bone playback test: Speed={speed}, moving transforms={movingBones}");
                if (movingBones == 0) Debug.LogError($"[Knight] Bone playback test failed at Speed={speed}; see Temp/CodexValidation/player-camera-report.txt");
            }
            for (int attack = 1; attack <= 3; attack++)
            {
                string stateName = "Base Layer.Attack_" + attack;
                int stateHash = Animator.StringToHash(stateName);
                if (!animator.HasState(0, stateHash)) { report.AppendLine("ERROR: Missing " + stateName); continue; }
                animator.Play(stateHash, 0, 0f);
                animator.Update(0f);
                var rotations = Array.ConvertAll(bones, bone => bone.localRotation);
                animator.Update(0.23f);
                int moving = 0;
                for (int i = 0; i < bones.Length; i++)
                    if (Quaternion.Angle(rotations[i], bones[i].localRotation) > 0.01f) moving++;
                report.AppendLine($"Attack playback test: {stateName}, moving transforms={moving}");
                for (int frame = 0; frame < 180; frame++) animator.Update(1f / 60f);
                bool returned = animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion");
                report.AppendLine($"Attack exit test: {stateName}, returned to locomotion={returned}");
                if (moving == 0 || !returned) Debug.LogError($"[Knight] Attack validation failed: {stateName}");
            }
        }
        catch (Exception error) { report.AppendLine("ERROR during bone playback test: " + error); }
        finally { UnityEngine.Object.DestroyImmediate(clone); }
    }
}
