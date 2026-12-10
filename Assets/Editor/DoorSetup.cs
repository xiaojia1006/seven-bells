using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DoorSetup
{
    [MenuItem("Tools/Doors/配置选中的独立门板（左侧门轴）")]
    public static void ConfigureSelected()
    {
        var selected = Selection.activeGameObject;
        var filter = selected ? selected.GetComponent<MeshFilter>() : null;
        if (EditorApplication.isPlayingOrWillChangePlaymode || !selected || !selected.scene.IsValid()
            || !filter || !filter.sharedMesh)
        {
            Debug.LogWarning("请在编辑模式选中场景中独立门板的 MeshFilter 对象；不能选整个房屋或门框。");
            return;
        }
        Undo.RecordObject(selected, "Configure door");
        GameObjectUtility.SetStaticEditorFlags(selected, 0);
        var door = selected.GetComponent<InteractiveDoor>();
        if (!door) door = Undo.AddComponent<InteractiveDoor>(selected);
        Undo.RecordObject(door, "Configure hinge");
        door.doorLeaf = selected.transform;
        var bounds = filter.sharedMesh.bounds;
        bool widthAlongX = bounds.size.x >= bounds.size.z;
        door.hingeLocalPosition = widthAlongX
            ? new Vector3(bounds.min.x, bounds.min.y, bounds.center.z)
            : new Vector3(bounds.center.x, bounds.min.y, bounds.min.z);
        if (selected.GetComponentsInChildren<Collider>(true).Length == 0)
        {
            var collider = Undo.AddComponent<BoxCollider>(selected);
            collider.center = bounds.center;
            collider.size = bounds.size;
        }
        foreach (var child in selected.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(child.gameObject, "Make door movable");
            GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(door);
        EditorSceneManager.MarkSceneDirty(selected.scene);
        Debug.Log("门板已配置：靠近按 F 开关。请检查门轴位置、旋转方向，并确保门框不在该对象下面。", selected);
    }

    [MenuItem("Tools/Doors/Inspect")]
    public static void Inspect()
    {
        var report = new StringBuilder();
        report.AppendLine("Scene=" + SceneManager.GetActiveScene().path + " playing=" + EditorApplication.isPlaying);
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!f.sharedMesh) continue;
            string identity = f.name + " " + f.sharedMesh.name;
            if (identity.ToLowerInvariant().Contains("door") || identity.ToLowerInvariant().Contains("gate"))
                report.AppendLine($"{f.name} mesh={f.sharedMesh.name} asset={AssetDatabase.GetAssetPath(f.sharedMesh)} parent={f.transform.parent?.name} pos={f.transform.position} rot={f.transform.eulerAngles} scale={f.transform.lossyScale} bounds={f.sharedMesh.bounds} colliders={f.GetComponentsInChildren<Collider>(true).Length}");
        }
        Directory.CreateDirectory("Temp/CodexValidation");
        File.WriteAllText("Temp/CodexValidation/doors.txt", report.ToString());
    }
}
