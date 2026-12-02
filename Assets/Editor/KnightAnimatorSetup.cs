using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 一键给 KayKit 这类角色建动画控制器：
/// 一个 Locomotion 状态 + 1D 混合树（Speed 0 = Idle，3.5 = Walk，7 = Run）。
/// 用法：Project 面板里选中角色的 FBX → 菜单 Tools/生成角色动画控制器。
/// 放在 Assets/Editor 文件夹下才会出现菜单。
/// </summary>
public static class KnightAnimatorSetup
{
    [MenuItem("Tools/生成角色动画控制器")]
    public static void CreateForSelectedModel()
    {
        var obj = Selection.activeObject;
        string path = AssetDatabase.GetAssetPath(obj);

        if (string.IsNullOrEmpty(path) || !path.ToLower().EndsWith(".fbx"))
        {
            EditorUtility.DisplayDialog("选错对象了",
                "请在 Project 面板里选中角色的 FBX 文件（比如 Knight.fbx），不是场景里的物体。", "好");
            return;
        }

        KnightAnimationRepair.EnsureLoopingClips(path);
        var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToList();

        AnimationClip Find(params string[] names)
        {
            foreach (var n in names)
            {
                var c = clips.FirstOrDefault(x => x.name.Equals(n, System.StringComparison.OrdinalIgnoreCase));
                if (c != null) return c;
            }
            foreach (var n in names)
            {
                var c = clips.FirstOrDefault(x => x.name.IndexOf(n, System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (c != null) return c;
            }
            return null;
        }

        var idle = Find("Idle");
        var walk = Find("Walking_A", "Walk");
        var run = Find("Running_A", "Run");

        if (idle == null || walk == null || run == null)
        {
            EditorUtility.DisplayDialog("缺少动画片段",
                $"只找到 {clips.Count} 个片段，但 Idle / Walking_A / Running_A 没凑齐。\n" +
                "常见原因：Rig 的 Animation Type 不是 Humanoid，或 Model 页签里 Clip 被裁掉了。", "好");
            return;
        }

        string dir = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
        string ctrlPath = AssetDatabase.GenerateUniqueAssetPath(
            $"{dir}/{System.IO.Path.GetFileNameWithoutExtension(path)}_Animator.controller");

        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

        var sm = ctrl.layers[0].stateMachine;
        var state = sm.AddState("Locomotion");

        var tree = new BlendTree
        {
            name = "SpeedBlend",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "Speed",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(tree, ctrl);
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 3.5f);
        tree.AddChild(run, 7f);
        state.motion = tree;
        sm.defaultState = state;
        KnightAnimationRepair.ConfigureAttacks(ctrl, path);

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        // 自动挂到场景里对应角色的 Animator 上
        string modelName = System.IO.Path.GetFileNameWithoutExtension(path);
        int assigned = 0;
        foreach (var anim in Object.FindObjectsByType<Animator>())
        {
            if (anim.avatar != null && anim.avatar.name.StartsWith(modelName))
            {
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                EditorUtility.SetDirty(anim);
                var player = anim.GetComponentInParent<SimplePlayerController>();
                if (player != null)
                {
                    player.animator = anim;
                    EditorUtility.SetDirty(player);
                }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(anim.gameObject.scene);
                assigned++;
            }
        }

        Selection.activeObject = ctrl;
        EditorGUIUtility.PingObject(ctrl);

        Debug.Log($"[Animator] 已生成 {ctrlPath}，自动挂到 {assigned} 个 Animator 上。");
    }
}
