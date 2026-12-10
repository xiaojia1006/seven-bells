using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CollisionBridgeDiagnostics
{
    [MenuItem("Tools/碰撞/11. 测试桥面通行")]
    public static void TestTraversal()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出运行模式，再使用临时角色探针。");
        var report = new System.Text.StringBuilder();
        var scene = SceneManager.GetActiveScene();
        var player = GameObject.Find("Player").GetComponent<CharacterController>();
        var move = typeof(SimplePlayerController).GetMethod("MoveWithCollisions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        foreach (var root in scene.GetRootGameObjects())
        foreach (var f in root.GetComponentsInChildren<MeshFilter>())
        {
            string path = AssetDatabase.GetAssetPath(f.sharedMesh);
            if (!path.EndsWith("/Composition_43.fbx") && !path.EndsWith("/Composition_44.fbx")) continue;
            var marker = f.GetComponentInChildren<GeneratedSceneCollision>();
            if (!marker) continue;
            var bridge = marker.GetComponent<MeshCollider>();
            foreach (int sign in new[] { 1, -1 })
            {
                var b = f.sharedMesh.bounds;
                bool angled = path.EndsWith("/Composition_44.fbx");
                Vector3 axis = angled ? new Vector3(.936f,0,-.352f) : Vector3.right;
                Vector3 local = b.center;
                local -= axis * sign * 8;
                local.y = b.max.y + 3;
                Vector3 start = f.transform.TransformPoint(local);
                if (!bridge.Raycast(new Ray(start, Vector3.down), out var ground, 30)) { report.AppendLine("No bridge start " + f.name + local); continue; }
                var go = new GameObject("_TemporaryTraversalProbe");
                try
                {
                    go.transform.position = ground.point + Vector3.up * .05f;
                    var cc = go.AddComponent<CharacterController>();
                    cc.height=player.height; cc.radius=player.radius; cc.center=player.center; cc.skinWidth=player.skinWidth; cc.stepOffset=player.stepOffset; cc.slopeLimit=player.slopeLimit; cc.minMoveDistance=0;
                    var contacts = go.AddComponent<BridgeProbeContacts>();
                    var controller = go.AddComponent<SimplePlayerController>(); controller.enabled=false;
                    typeof(SimplePlayerController).GetField("cc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller,cc);
                    var direction = f.transform.TransformVector(axis * sign).normalized; direction.y=0;
                    Physics.SyncTransforms();
                    for(int i=0;i<480;i++) move.Invoke(controller,new object[]{direction*3.5f,false,1f/60});
                    report.AppendLine($"TEST {f.name} root={f.transform.position} sign={sign} start={ground.point} end={go.transform.position} progress={Vector3.Dot(go.transform.position-ground.point,direction):F3} contacts={contacts.contacts}");
                    Vector3 center=go.transform.position+cc.center;
                    foreach(var hit in Physics.CapsuleCastAll(center+Vector3.up*(cc.height/2-cc.radius),center-Vector3.up*(cc.height/2-cc.radius),cc.radius*.9f,direction,1,~0,QueryTriggerInteraction.Ignore))
                        if(hit.collider!=cc) report.AppendLine($"BLOCK {hit.collider.transform.parent?.name}/{hit.collider.name} p={hit.point} n={hit.normal} distance={hit.distance} mesh={AssetDatabase.GetAssetPath((hit.collider as MeshCollider)?.sharedMesh)}");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
        }
        File.WriteAllText("Temp/CollisionCleanup/traversal.txt",report.ToString());
    }
    [MenuItem("Tools/碰撞/10. 诊断桥面")]
    public static void InspectBridges()
    {
        var report = new System.Text.StringBuilder();
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        foreach (var f in root.GetComponentsInChildren<MeshFilter>())
        {
            string path = AssetDatabase.GetAssetPath(f.sharedMesh);
            if (!path.EndsWith("/Composition_43.fbx") && !path.EndsWith("/Composition_44.fbx")) continue;
            var marker = f.GetComponentInChildren<GeneratedSceneCollision>();
            if (!marker) continue;
            report.AppendLine($"BRIDGE {f.name} pos={f.transform.position} rot={f.transform.eulerAngles} scale={f.transform.lossyScale} bounds={f.sharedMesh.bounds}");
            var b = f.sharedMesh.bounds;
            bool alongX = b.size.x > b.size.z;
            for (float a = (alongX ? b.min.x : b.min.z) - 1; a <= (alongX ? b.max.x : b.max.z) + 1; a += .25f)
            {
                var local = new Vector3(alongX ? a : b.center.x, b.max.y + 10, alongX ? b.center.z : a);
                var origin = f.transform.TransformPoint(local);
                var hits = Physics.RaycastAll(origin, Vector3.down, 100, ~0, QueryTriggerInteraction.Ignore);
                Array.Sort(hits, (x,y) => x.distance.CompareTo(y.distance));
                var line = new System.Text.StringBuilder();
                foreach (var hit in hits)
                    if (!hit.collider.GetComponent<CharacterController>())
                        line.Append($" {hit.collider.transform.parent?.name}/{hit.collider.name}:y={hit.point.y:F3},n={hit.normal},tri={hit.triangleIndex};");
                report.AppendLine($"a={a:F2} world={origin.x:F2},{origin.z:F2}" + line);
            }
        }
        File.WriteAllText("Temp/CollisionCleanup/bridges.txt", report.ToString());
    }
    static List<string> pending;
    [MenuItem("Tools/碰撞/12. 桥面俯视图")]
    public static void RenderBridge()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Meshes/Compositions/Composition_44.fbx");
        var source = asset.GetComponentInChildren<MeshFilter>();
        var go = new GameObject("_PreviewBridge");
        var camGo = new GameObject("_PreviewCamera");
        var rt = new RenderTexture(1200,600,24);
        try
        {
            go.layer=31; go.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials=source.GetComponent<MeshRenderer>().sharedMaterials;
            var b=source.sharedMesh.bounds;
            var cam=camGo.AddComponent<Camera>(); cam.cullingMask=1<<31; cam.orthographic=true; cam.orthographicSize=12; cam.backgroundColor=Color.gray; cam.clearFlags=CameraClearFlags.SolidColor;
            cam.transform.position=b.center+Vector3.up*100; cam.transform.rotation=Quaternion.Euler(90,0,0); cam.targetTexture=rt; cam.Render();
            var old=RenderTexture.active; RenderTexture.active=rt; var tex=new Texture2D(1200,600); tex.ReadPixels(new Rect(0,0,1200,600),0,0); tex.Apply(); File.WriteAllBytes("Temp/CollisionCleanup/bridge-top.png",tex.EncodeToPNG()); RenderTexture.active=old; UnityEngine.Object.DestroyImmediate(tex);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(camGo); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
    }
    static double deadline;
    [MenuItem("Tools/碰撞/9. 导出模型预览")]
    public static void ExportPreviews()
    {
        pending = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art/Meshes/Compositions", "Assets/Art/Meshes/Rivers" }))
            pending.Add(AssetDatabase.GUIDToAssetPath(guid));
        Directory.CreateDirectory("Temp/CollisionCleanup/Previews");
        AssetPreview.SetPreviewTextureCacheSize(512);
        deadline = EditorApplication.timeSinceStartup + 90;
        EditorApplication.update -= PollPreviews;
        EditorApplication.update += PollPreviews;
    }
    static void PollPreviews()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(pending[i]);
            var image = AssetPreview.GetAssetPreview(asset);
            if (!image) continue;
            File.WriteAllBytes("Temp/CollisionCleanup/Previews/" + Path.GetFileNameWithoutExtension(pending[i]) + ".png", image.EncodeToPNG());
            pending.RemoveAt(i);
        }
        if (pending.Count == 0 || EditorApplication.timeSinceStartup > deadline)
        {
            File.WriteAllText("Temp/CollisionCleanup/preview-status.txt", "Remaining: " + pending.Count);
            EditorApplication.update -= PollPreviews;
        }
    }
}

public class BridgeProbeContacts : MonoBehaviour
{
    public string contacts;
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (Mathf.Abs(hit.normal.y) < .7f)
            contacts = $"{hit.collider.transform.parent?.name}/{hit.collider.name} point={hit.point} normal={hit.normal} mesh={AssetDatabase.GetAssetPath((hit.collider as MeshCollider)?.sharedMesh)}";
    }
}
