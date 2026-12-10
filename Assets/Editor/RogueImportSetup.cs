using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Builds and validates the Rogue without changing the existing demo player.</summary>
[InitializeOnLoad]
public static class RogueImportSetup
{
    const string Root = "Assets/KayKitAdventurers";
    static string CurrentName = "Rogue";
    static string Model => Root + "/" + CurrentName + ".fbx";
    static string Controller => Root + "/" + CurrentName + ".controller";
    static string Prefab => Root + "/" + CurrentName + "_Player.prefab";
    static string Report => "Temp/CodexValidation/" + CurrentName.ToLowerInvariant() + "-report.txt";
    static string PreviewPath => "Temp/CodexValidation/" + CurrentName.ToLowerInvariant() + "-preview.png";
    static string Complete => Root + "/" + CurrentName + "-import-complete.txt";
    static readonly string[] Characters = { "Rogue", "RogueHooded" };
    static RogueImportSetup() { EditorApplication.delayCall += AutoSetup; }
    static void AutoSetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        { EditorApplication.delayCall += AutoSetup; return; }
        foreach (string name in Characters)
        {
            CurrentName = name;
            if (File.Exists(Complete) && File.ReadAllText(Complete).Contains("Rogue equipment v1"))
            {
                if (!File.Exists(PreviewPath)) RenderPreview();
                continue;
            }
            SetupCurrent();
        }
    }

    [MenuItem("Tools/KayKit/配置并验证盗贼与兜帽盗贼")]
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (string name in Characters) { CurrentName = name; SetupCurrent(); }
    }

    [MenuItem("Tools/KayKit/生成盗贼与兜帽盗贼预览")]
    public static void RenderPreviews()
    {
        foreach (string name in Characters) { CurrentName = name; RenderPreview(); }
    }

    static void SetupCurrent()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Directory.CreateDirectory("Temp/CodexValidation");
        var report = new StringBuilder(CurrentName + " import validation\n" + DateTime.Now.ToString("s") + "\n");
        try
        {
            var importer = AssetImporter.GetAtPath(Model) as ModelImporter;
            if (!importer) throw new Exception("Rogue FBX has not been imported.");
            var reference = AssetImporter.GetAtPath("Assets/导入Unity-骑士/Knight.fbx") as ModelImporter;
            if (!reference) throw new Exception("Existing knight rig mapping is missing.");
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = reference.humanDescription;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            var settings = importer.defaultClipAnimations;
            foreach (var clip in settings)
            {
                clip.loopTime = clip.name == "Idle" || clip.name.StartsWith("Walking_")
                    || clip.name.StartsWith("Running_") || clip.name == "Jump_Idle";
                clip.loopPose = clip.loopTime;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
            }
            importer.clipAnimations = settings;
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Clip(string name) => clips.FirstOrDefault(c => c.name == name)
                ?? throw new Exception("Missing animation: " + name);
            var avatar = model.GetComponentInChildren<Animator>().avatar;
            if (!avatar || !avatar.isValid || !avatar.isHuman) throw new Exception("Invalid Humanoid avatar.");
            report.AppendLine($"Avatar: valid Humanoid; imported clips: {clips.Length}");

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new Exception("URP Lit shader missing.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/" + CurrentName + ".mat");
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, Root + "/" + CurrentName + ".mat"); }
            material.shader = shader;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/rogue_texture.png");
            if (!texture) throw new Exception("Rogue texture missing.");
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(material);
            foreach (var source in model.GetComponentsInChildren<Renderer>(true)
                .SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).Distinct())
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source), material);
            importer.SaveAndReimport();
            model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!controller)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
                controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
                controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
                var parameters = controller.parameters;
                parameters.First(p => p.name == "Grounded").defaultBool = true;
                controller.parameters = parameters;
                var machine = controller.layers[0].stateMachine;
                var locomotion = machine.AddState("Locomotion");
                machine.defaultState = locomotion;
                var tree = new BlendTree { name = "SpeedBlend", blendType = BlendTreeType.Simple1D,
                    blendParameter = "Speed", useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(tree, controller);
                tree.AddChild(Clip("Idle"), 0f);
                tree.AddChild(Clip("Walking_A"), 3.5f);
                tree.AddChild(Clip("Running_A"), 7f);
                locomotion.motion = tree;
                string[] attacks = { "Dualwield_Melee_Attack_Slice", "Dualwield_Melee_Attack_Chop", "Dualwield_Melee_Attack_Stab" };
                for (int i = 0; i < attacks.Length; i++)
                {
                    var state = machine.AddState("Attack_" + (i + 1));
                    state.motion = Clip(attacks[i]); state.tag = "Attack";
                    var exit = state.AddTransition(locomotion);
                    exit.hasExitTime = true; exit.exitTime = 0.95f; exit.hasFixedDuration = true; exit.duration = 0.1f;
                }
                var airborne = machine.AddState("Airborne"); airborne.motion = Clip("Jump_Idle");
                var land = machine.AddState("Landing"); land.motion = Clip("Jump_Land");
                var takeoff = locomotion.AddTransition(airborne);
                takeoff.hasExitTime = false; takeoff.duration = 0.08f;
                takeoff.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
                var landing = airborne.AddTransition(land);
                landing.hasExitTime = false; landing.duration = 0.08f;
                landing.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
                var landed = land.AddTransition(locomotion);
                landed.hasExitTime = true; landed.exitTime = 0.8f; landed.duration = 0.1f;
                // All original actions remain individually accessible for animation previews and future gameplay.
                var library = machine.AddStateMachine("AnimationLibrary");
                foreach (var clip in clips) library.AddState(clip.name).motion = clip;
            }
            AssetDatabase.SaveAssets();
            var player = new GameObject(CurrentName + "_Player");
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                visual.transform.SetParent(player.transform, false);
                // The source includes several alternative weapons, all visible by default.
                // Equip both knives for the dual-wield melee actions.
                foreach (var item in visual.GetComponentsInChildren<Transform>(true))
                    if (item.name == "1H_Crossbow" || item.name == "2H_Crossbow" || item.name == "Throwable")
                        item.gameObject.SetActive(false);
                var animator = visual.GetComponentInChildren<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                animator.Rebind(); animator.Play("Locomotion"); animator.Update(0f);
                var renderers = visual.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) throw new Exception("Model has no renderers.");
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                float height = bounds.size.y;
                if (height < 0.5f || height > 4f) throw new Exception("Unexpected character height: " + height);
                visual.transform.localPosition -= Vector3.up * (bounds.min.y - player.transform.position.y);
                var capsule = player.AddComponent<CharacterController>();
                capsule.height = height;
                capsule.radius = Mathf.Clamp(height * 0.16f, 0.15f, 0.4f);
                capsule.center = Vector3.up * height * 0.5f;
                capsule.stepOffset = Mathf.Min(0.3f, height * 0.18f);
                capsule.skinWidth = 0.025f;
                var movement = player.AddComponent<SimplePlayerController>(); movement.animator = animator;
                player.AddComponent<KayKitGroundedAnimation>();
                PrefabUtility.SaveAsPrefabAsset(player, Prefab);
                report.AppendLine($"Renderers: {renderers.Length}; dedicated texture: {texture.width}x{texture.height}; height: {height:F3}m");
                Validate(animator, clips, report);
            }
            finally { UnityEngine.Object.DestroyImmediate(player); }
            CreateTestScene();
            ValidateMovement(report);
            RenderPreview();
            report.AppendLine("Rogue equipment v1: Knife + Knife_Offhand; alternative weapons hidden.");
            report.AppendLine("PASS: import, material, avatar, all animation samples, locomotion, attacks and landing transitions.");
            File.WriteAllText(Report, report.ToString());
            File.WriteAllText(Complete, report.ToString());
            AssetDatabase.ImportAsset(Complete);
            Debug.Log("[" + CurrentName + "] Setup and validation passed. " + Report);
        }
        catch (Exception error)
        { report.AppendLine("FAIL: " + error); File.WriteAllText(Report, report.ToString()); Debug.LogException(error); }
    }

    static void Validate(Animator animator, AnimationClip[] clips, StringBuilder report)
    {
        var bones = animator.GetComponentsInChildren<Transform>(true);
        foreach (var clip in clips)
        {
            if (clip.length <= 0f) throw new Exception("Empty clip: " + clip.name);
            animator.Play("Base Layer.AnimationLibrary." + clip.name, 0, 0f); animator.Update(0f);
            var rotations = bones.Select(b => b.localRotation).ToArray();
            animator.Update(Mathf.Min(clip.length * 0.4f, 0.23f));
            int moving = bones.Where((b, i) => Quaternion.Angle(rotations[i], b.localRotation) > 0.01f).Count();
            report.AppendLine($"Clip {clip.name}: {clip.length:F3}s; moving bones={moving}");
        }
        foreach (float speed in new[] { 0f, 3.5f, 7f })
        {
            animator.SetBool("Grounded", true); animator.SetFloat("Speed", speed);
            animator.Play("Locomotion", 0, 0f); animator.Update(0f);
            var rotations = bones.Select(b => b.localRotation).ToArray(); animator.Update(0.23f);
            int moving = bones.Where((b, i) => Quaternion.Angle(rotations[i], b.localRotation) > 0.01f).Count();
            if (moving == 0) throw new Exception("Locomotion is static at speed " + speed);
            report.AppendLine($"Locomotion speed={speed}: moving bones={moving}");
        }
        for (int i = 1; i <= 3; i++)
        {
            animator.Play("Attack_" + i, 0, 0f); animator.Update(0f);
            var opening = bones.Select(b => b.localRotation).ToArray();
            animator.Update(0.23f);
            int moving = bones.Where((b, bIndex) => Quaternion.Angle(opening[bIndex], b.localRotation) > 0.01f).Count();
            if (moving == 0) throw new Exception("Melee animation is static: " + i);
            for (int f = 0; f < 240; f++) animator.Update(1f / 60f);
            if (!animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion")) throw new Exception("Attack exit failed: " + i);
            report.AppendLine("Melee Attack_" + i + $": moving bones={moving}; returned to Locomotion");
        }
        animator.Play("Locomotion", 0, 0f); animator.SetBool("Grounded", false);
        for (int f = 0; f < 30; f++) animator.Update(1f / 60f);
        if (!animator.GetCurrentAnimatorStateInfo(0).IsName("Airborne")) throw new Exception("Airborne transition failed.");
        animator.SetBool("Grounded", true);
        for (int f = 0; f < 180; f++) animator.Update(1f / 60f);
        if (!animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion")) throw new Exception("Landing exit failed.");
        report.AppendLine("Airborne -> Landing -> Locomotion: passed");
    }

    static void CreateTestScene()
    {
        string path = Root + "/" + CurrentName + "_Test.unity";
        if (File.Exists(path)) return;
        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Test Ground";
            ground.transform.localScale = Vector3.one * 3f;
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), scene);
            player.transform.position = Vector3.up * 0.05f;
            var cameraObject = new GameObject("Player Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 2.1f, -4f);
            cameraObject.transform.LookAt(player.transform.position + Vector3.up);
            cameraObject.GetComponent<Camera>().backgroundColor = new Color(0.12f, 0.16f, 0.22f);
            var follow = cameraObject.AddComponent<ThirdPersonCamera>(); follow.target = player.transform;
            player.GetComponent<SimplePlayerController>().cameraTransform = cameraObject.transform;
            var light = new GameObject("Sun", typeof(Light)); light.GetComponent<Light>().type = LightType.Directional;
            light.GetComponent<Light>().intensity = 2f; light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.6f);
            EditorSceneManager.SaveScene(scene, path);
        }
        finally { SceneManager.SetActiveScene(previous); EditorSceneManager.CloseScene(scene, true); }
    }

    static void ValidateMovement(StringBuilder report)
    {
        var clone = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            clone.transform.position = new Vector3(1000f, 0.08f, 1000f);
            floor.transform.position = new Vector3(1000f, -0.5f, 1000f);
            floor.transform.localScale = new Vector3(30f, 1f, 30f);
            wall.transform.position = new Vector3(1005f, 2f, 1000f);
            wall.transform.localScale = new Vector3(1f, 4f, 10f);
            Physics.SyncTransforms();
            var movement = clone.GetComponent<SimplePlayerController>();
            var capsule = clone.GetComponent<CharacterController>();
            typeof(SimplePlayerController).GetMethod("Awake", System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic).Invoke(movement, null);
            var method = typeof(SimplePlayerController).GetMethod("MoveWithCollisions",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            void Move(Vector3 velocity, bool jump) => method.Invoke(movement, new object[] { velocity, jump, 1f / 60f });
            for (int f = 0; f < 60; f++) Move(Vector3.zero, false);
            if (!capsule.isGrounded) throw new Exception("Character did not settle on the ground.");
            float startX = clone.transform.position.x;
            for (int f = 0; f < 30; f++) Move(Vector3.right * 3.5f, false);
            float travel = clone.transform.position.x - startX;
            if (Mathf.Abs(travel - 1.75f) > 0.15f) throw new Exception("Walking movement distance failed: " + travel);
            float startY = clone.transform.position.y, maxY = startY;
            Move(Vector3.zero, true);
            for (int f = 0; f < 120; f++) { Move(Vector3.zero, false); maxY = Mathf.Max(maxY, clone.transform.position.y); }
            if (maxY - startY < 0.7f || !capsule.isGrounded) throw new Exception("Jump or landing failed.");
            for (int f = 0; f < 120; f++) Move(Vector3.right * 7f, false);
            if (clone.transform.position.x > 1004.5f) throw new Exception("Character passed through the test wall.");
            var animator = clone.GetComponentInChildren<Animator>();
            animator.Rebind(); animator.Update(0f); movement.Attack();
            for (int f = 0; f < 12; f++) animator.Update(1f / 60f);
            if (!movement.IsAttacking) throw new Exception("Player attack input API did not enter Attack state.");
            var updateAttack = typeof(SimplePlayerController).GetMethod("UpdateAttack",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            updateAttack.Invoke(movement, null);
            for (int next = 2; next <= 3; next++)
            {
                movement.Attack();
                bool reached = false;
                for (int f = 0; f < 240; f++)
                {
                    animator.Update(1f / 60f);
                    updateAttack.Invoke(movement, null);
                    if (animator.GetCurrentAnimatorStateInfo(0).IsName("Attack_" + next))
                    { reached = true; break; }
                }
                if (!reached) throw new Exception("Buffered melee combo failed at stage " + next);
            }
            for (int f = 0; f < 240; f++) { animator.Update(1f / 60f); updateAttack.Invoke(movement, null); }
            if (movement.IsAttacking || !animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"))
                throw new Exception("Melee combo did not release movement after completion.");
            report.AppendLine("Buffered melee combo: Attack_1 -> Attack_2 -> Attack_3 -> Locomotion; movement released.");
            report.AppendLine($"Movement integration: walk {travel:F3}m/0.5s; jump height {maxY-startY:F3}m; grounded after landing; wall blocks running; Attack() starts attack.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clone);
            UnityEngine.Object.DestroyImmediate(floor);
            UnityEngine.Object.DestroyImmediate(wall);
        }
    }


    static void RenderPreview()
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var clone = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            clone.GetComponent<SimplePlayerController>().enabled = false;
            clone.GetComponent<KayKitGroundedAnimation>().enabled = false;
            preview.AddSingleGO(clone);
            var animator = clone.GetComponentInChildren<Animator>();
            animator.Rebind(); animator.SetFloat("Speed", 0f); animator.SetBool("Grounded", true);
            animator.Play("Locomotion", 0, 0f); animator.Update(0.1f);
            var bounds = new Bounds(Vector3.up * 1.2f, new Vector3(2f, 2.4f, 2f));
            var renderers = clone.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            { bounds = renderers[0].bounds; foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds); }
            preview.camera.transform.position = bounds.center + new Vector3(3f, 1.3f, 5f).normalized * bounds.size.magnitude * 1.35f;
            preview.camera.transform.LookAt(bounds.center);
            preview.camera.fieldOfView = 30f;
            preview.camera.nearClipPlane = 0.01f; preview.camera.farClipPlane = 100f;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(0.16f, 0.19f, 0.24f);
            preview.lights[0].intensity = 1.3f;
            preview.lights[0].transform.rotation = Quaternion.Euler(35f, -30f, 0f);
            preview.lights[1].intensity = 0.8f;
            preview.ambientColor = new Color(0.5f, 0.5f, 0.5f);
            preview.BeginStaticPreview(new Rect(0f, 0f, 800f, 800f));
            preview.Render(true);
            var image = preview.EndStaticPreview();
            File.WriteAllBytes(PreviewPath, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
        }
        finally { preview.Cleanup(); }
    }
}



