using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Repairs static geometry without sealing doors and archways with bounding boxes.</summary>
public static class BatchColliderTool
{
    [MenuItem("Tools/碰撞/8. 导出碰撞诊断")]
    public static void ExportCollisionDiagnostics()
    {
        var scene = SceneManager.GetActiveScene();
        var report = new System.Text.StringBuilder();
        var groups = new SortedDictionary<string, int>();
        foreach (var marker in Components<GeneratedSceneCollision>(scene))
        {
            var f = marker.source;
            if (!f || !f.sharedMesh) continue;
            var r = f.GetComponent<MeshRenderer>();
            string materials = r ? string.Join(" | ", Array.ConvertAll(r.sharedMaterials, m => m ? m.name + " [" + AssetDatabase.GetAssetPath(m) + "]" : "null")) : "none";
            string key = AssetDatabase.GetAssetPath(f.sharedMesh) + " :: " + f.sharedMesh.name + " :: submeshes=" + f.sharedMesh.subMeshCount + " :: " + materials;
            groups[key] = groups.TryGetValue(key, out int n) ? n + 1 : 1;
        }
        report.AppendLine("Scene: " + scene.name + " playing=" + EditorApplication.isPlaying);
        int softColliders = 0, invalid = 0, plantFaces = 0, filteredMeshes = 0;
        long solidIndices = 0;
        foreach (var f in Components<MeshFilter>(scene))
            if (f.sharedMesh && IsSoftVegetation(f))
                foreach (var col in f.GetComponentsInChildren<Collider>(true))
                    if (col.enabled && !col.isTrigger) softColliders++;
        foreach (var marker in Components<GeneratedSceneCollision>(scene))
        {
            var f = marker.source;
            var col = marker.GetComponent<MeshCollider>();
            if (!f || !f.sharedMesh || !col || !col.enabled || !col.sharedMesh) { invalid++; continue; }
            var plants = PlantSubmeshes(f);
            bool filtered = col.sharedMesh != f.sharedMesh;
            if (filtered) filteredMeshes++;
            for (int i = 0; i < plants.Length; i++)
            {
                if (plants[i] && col.sharedMesh.GetIndexCount(i) != 0) plantFaces++;
                if (!plants[i] && filtered)
                {
                    if (col.sharedMesh.GetIndexCount(i) != f.sharedMesh.GetIndexCount(i)) invalid++;
                    solidIndices += col.sharedMesh.GetIndexCount(i);
                }
            }
        }
        report.AppendLine($"Verification: softColliders={softColliders}, invalid={invalid}, plantSubmeshesWithCollision={plantFaces}, filteredMeshes={filteredMeshes}, retainedSolidIndices={solidIndices}");
        foreach (var p in Components<SimplePlayerController>(scene))
        {
            report.AppendLine("Player: " + p.transform.position);
            foreach (var hit in Physics.RaycastAll(p.transform.position + Vector3.up * 5, Vector3.down, 15, ~0, QueryTriggerInteraction.Ignore))
                report.AppendLine("Below player: " + hit.collider.name + " parent=" + hit.collider.transform.parent?.name + " point=" + hit.point);
        }
        foreach (var entry in groups) report.AppendLine(entry.Value + " x " + entry.Key);
        System.IO.Directory.CreateDirectory("Temp/CollisionCleanup");
        System.IO.File.WriteAllText("Temp/CollisionCleanup/diagnostics.txt", report.ToString());
    }

    const string LegacyGeneratedRoot = "_GeneratedColliders";
    const string GeneratedChild = "_GeneratedCollisionMesh";
    static readonly Regex Decoration = new Regex(
        @"(^|[^a-z])(grass|flowers?|decal|vfx|fx|particles?|sky|clouds?|bird|butterfly|smoke|dust|leaf|leaves|insect|pollen|water|reflection|billboard)([^a-z]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex SoftVegetation = new Regex(@"grass|bush|shrub|草|灌木", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex TreeIdentity = new Regex(@"tree|trunk|树|樹", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static bool IsBillboard(MeshFilter source)
    {
        if (source.name.IndexOf("billboard", StringComparison.OrdinalIgnoreCase) >= 0
            || source.sharedMesh.name.IndexOf("billboard", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        var renderer = source.GetComponent<MeshRenderer>();
        if (!renderer || renderer.sharedMaterials.Length == 0) return false;
        return Array.TrueForAll(renderer.sharedMaterials, m => m
            && m.name.IndexOf("billboard", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    [MenuItem("Tools/碰撞/13. 移除树木远景贴片碰撞")]
    public static void RemoveBillboardCollisions()
    {
        if (!CanEdit()) return;
        var scene = SceneManager.GetActiveScene();
        var targets = new List<GeneratedSceneCollision>();
        foreach (var marker in Components<GeneratedSceneCollision>(scene))
        {
            var f = marker.source;
            if (!f || !f.sharedMesh || !IsBillboard(f)) continue;
            bool hasSolidTree = false;
            foreach (var sibling in f.transform.parent.GetComponentsInChildren<GeneratedSceneCollision>(true))
                if (sibling.source && sibling.source.sharedMesh && !IsBillboard(sibling.source)
                    && AssetDatabase.GetAssetPath(sibling.source.sharedMesh) == AssetDatabase.GetAssetPath(f.sharedMesh))
                {
                    var col = sibling.GetComponent<MeshCollider>();
                    if (col && col.enabled && col.sharedMesh) hasSolidTree = true;
                }
            if (!hasSolidTree) throw new InvalidOperationException("找不到对应实体树木碰撞：" + f.name);
            targets.Add(marker);
        }
        InUndoGroup("移除树木远景贴片空气墙", () =>
        {
            foreach (var marker in targets)
            {
                foreach (var col in marker.GetComponents<MeshCollider>()) Undo.DestroyObjectImmediate(col);
                var go = marker.gameObject;
                Undo.DestroyObjectImmediate(marker);
                if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1) Undo.DestroyObjectImmediate(go);
            }
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
        });
        int solids = 0;
        foreach (var marker in Components<GeneratedSceneCollision>(scene))
            if (marker.source && marker.source.sharedMesh && TreeIdentity.IsMatch(MeshIdentity(marker.source))) solids++;
        System.IO.File.WriteAllText("Temp/CollisionCleanup/billboard-report.txt", $"Removed billboard colliders: {targets.Count}; retained solid tree colliders: {solids}");
    }

    static string MeshIdentity(MeshFilter source) => source.name + " " + source.sharedMesh.name + " "
        + System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(source.sharedMesh));

    static bool IsPlantMaterial(Material material) => material
        && AssetDatabase.GetAssetPath(material) == "Assets/Art/Materials/Atlas Materials/Atlas_Foliage.mat";

    static bool[] PlantSubmeshes(MeshFilter source)
    {
        var result = new bool[source.sharedMesh.subMeshCount];
        // Trees keep their authored collision geometry, even if they share a plant atlas.
        if (TreeIdentity.IsMatch(MeshIdentity(source))) return result;
        var renderer = source.GetComponent<MeshRenderer>();
        if (!renderer) return result;
        var materials = renderer.sharedMaterials;
        for (int i = 0; i < result.Length && i < materials.Length; i++)
            result[i] = IsPlantMaterial(materials[i]);
        return result;
    }

    static Mesh CollisionMesh(MeshFilter source)
    {
        var plants = PlantSubmeshes(source);
        if (!Array.Exists(plants, p => p)) return source.sharedMesh;
        if (Array.TrueForAll(plants, p => p))
            throw new InvalidOperationException("纯植物网格不应生成实体碰撞：" + source.name);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source.sharedMesh, out string guid, out long localId);
        string folder = "Assets/Generated/CollisionMeshes";
        if (!AssetDatabase.IsValidFolder("Assets/Generated")) AssetDatabase.CreateFolder("Assets", "Generated");
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Generated", "CollisionMeshes");
        string mask = string.Concat(Array.ConvertAll(plants, p => p ? "1" : "0"));
        string path = folder + "/" + guid + "_" + localId + "_" + mask + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh) return mesh;
        mesh = UnityEngine.Object.Instantiate(source.sharedMesh);
        mesh.name = source.sharedMesh.name + "_SolidOnly";
        for (int i = 0; i < plants.Length; i++)
            if (plants[i]) mesh.SetTriangles(Array.Empty<int>(), i, false);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static bool IsSoftVegetation(MeshFilter source)
    {
        if (!source || !source.sharedMesh) return false;
        string identity = MeshIdentity(source);
        if (SoftVegetation.IsMatch(identity)) return true;
        if (TreeIdentity.IsMatch(identity)) return false;
        var plantSubmeshes = PlantSubmeshes(source);
        if (plantSubmeshes.Length > 0 && Array.TrueForAll(plantSubmeshes, p => p)) return true;
        // Inspect the nearest prefab's name, never broad folders such as 'Trees and Bushes'.
        var prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(source.gameObject);
        for (var t = source.transform.parent; t != null; t = t.parent)
        {
            if (t.name.IndexOf("Trees and Bushes", StringComparison.OrdinalIgnoreCase) >= 0) break;
            if (SoftVegetation.IsMatch(t.name)) return true;
            if (TreeIdentity.IsMatch(t.name) || (prefabRoot && t == prefabRoot.transform)) break;
        }
        return false;
    }

    [MenuItem("Tools/碰撞/7. 移除草与灌木碰撞（保留树木）", false, 16)]
    public static void RemoveSoftVegetationColliders()
    {
        if (!CanEdit()) return;
        var scene = SceneManager.GetActiveScene();
        var markers = Components<GeneratedSceneCollision>(scene);
        int removed = 0, filtered = 0, treesBefore = 0, treesAfter = 0, remainingSoft = 0;
        var treeMeshes = new Dictionary<MeshCollider, Mesh>();
        foreach (var marker in markers)
            if (marker.source && marker.source.sharedMesh && TreeIdentity.IsMatch(MeshIdentity(marker.source)))
                foreach (var col in marker.GetComponents<MeshCollider>()) treeMeshes[col] = col.sharedMesh;
        var names = new Dictionary<string, int>();
        foreach (var marker in markers)
            if (marker.source && marker.source.sharedMesh && !IsSoftVegetation(marker.source)
                && TreeIdentity.IsMatch(MeshIdentity(marker.source))) treesBefore++;
        InUndoGroup("移除草与灌木生成碰撞", () =>
        {
            foreach (var marker in markers)
            {
                if (!marker || !marker.source || marker.transform.parent != marker.source.transform) continue;
                if (!IsSoftVegetation(marker.source))
                {
                    var mesh = CollisionMesh(marker.source);
                    foreach (var col in marker.GetComponents<MeshCollider>())
                        if (col.sharedMesh != mesh)
                        {
                            Undo.RecordObject(col, "去除合并网格中的植物碰撞面");
                            col.sharedMesh = mesh;
                            PrefabUtility.RecordPrefabInstancePropertyModifications(col);
                            filtered++;
                        }
                    continue;
                }
                string key = marker.source.sharedMesh.name;
                names[key] = names.TryGetValue(key, out int count) ? count + 1 : 1;
                // Delete only the tool-owned component, preserving source art and any unrelated children.
                foreach (var col in marker.GetComponents<MeshCollider>()) Undo.DestroyObjectImmediate(col);
                var go = marker.gameObject;
                Undo.DestroyObjectImmediate(marker);
                if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1)
                    Undo.DestroyObjectImmediate(go);
                removed++;
            }
            Physics.SyncTransforms();
            foreach (var marker in Components<GeneratedSceneCollision>(scene))
            {
                if (!marker.source || !marker.source.sharedMesh) continue;
                if (IsSoftVegetation(marker.source)) remainingSoft++;
                else if (TreeIdentity.IsMatch(MeshIdentity(marker.source))) treesAfter++;
                var plants = PlantSubmeshes(marker.source);
                foreach (var col in marker.GetComponents<MeshCollider>())
                    for (int i = 0; i < plants.Length; i++)
                        if (plants[i] && col.sharedMesh.GetIndexCount(i) != 0)
                            throw new InvalidOperationException("仍有植物三角面参与碰撞。");
            }
            foreach (var entry in treeMeshes)
                if (!entry.Key || entry.Key.sharedMesh != entry.Value)
                    throw new InvalidOperationException("树木碰撞发生意外改变。");
            if (treesBefore != treesAfter || remainingSoft != 0)
                throw new InvalidOperationException("草木碰撞核对失败，请撤销并检查。");
            EditorSceneManager.MarkSceneDirty(scene);
        });
        AssetDatabase.SaveAssets();
        string report = $"场景：{scene.name}；移除草/灌木碰撞：{removed}；合并网格过滤：{filtered}；剩余草/灌木：{remainingSoft}；树木碰撞：{treesBefore} → {treesAfter}\n";
        foreach (var entry in names) report += entry.Key + ": " + entry.Value + "\n";
        System.IO.Directory.CreateDirectory("Temp/CollisionCleanup");
        System.IO.File.WriteAllText("Temp/CollisionCleanup/foliage-report.txt", report);
        Debug.Log("[草木碰撞清理] " + report);
    }

    public sealed class RepairResult
    {
        public int meshes, terrains, players, legacyRoots, existing;
        public override string ToString() =>
            $"网格碰撞：{meshes}；地形修复：{terrains}；角色修复：{players}\n" +
            $"停用旧碰撞组：{legacyRoots}；保留已有碰撞：{existing}";
    }

    [MenuItem("Tools/碰撞/0. 修复当前场景碰撞（推荐）", false, 9)]
    public static void RepairActiveScene()
    {
        if (!CanEdit()) return;
        var scene = SceneManager.GetActiveScene();
        if (!EditorUtility.DisplayDialog("修复当前场景碰撞",
            $"场景：{scene.name}\n\n按模型网格补齐静态碰撞，保留门洞与楼梯；修复地形和角色参数。\n" +
            "生成成功后停用旧的 _GeneratedColliders / CollisionHolderCompA、B、C，保留对象以便恢复。\n" +
            "支持 Undo，不会自动保存。建议先保存当前进度。", "修复", "取消")) return;
        RunRepair(scene, null, true);
    }

    [MenuItem("Tools/碰撞/1. 启用地形碰撞体", false, 10)]
    public static void EnableTerrainColliders()
    {
        if (!CanEdit()) return;
        var scene = SceneManager.GetActiveScene();
        var result = new RepairResult();
        InUndoGroup("修复地形碰撞", () => RepairTerrains(scene, result));
        Finish(scene, result);
    }

    [MenuItem("Tools/碰撞/2. 为选中区域补齐网格碰撞", false, 11)]
    public static void GenerateMeshColliders()
    {
        if (!CanEdit()) return;
        var root = Selection.activeGameObject;
        if (root == null || EditorUtility.IsPersistent(root) || !root.scene.IsValid())
        {
            EditorUtility.DisplayDialog("选择场景区域", "先在 Hierarchy 选中建筑、楼梯或环境区域。整个场景请使用第 0 项。", "好");
            return;
        }
        RunRepair(root.scene, root, false);
    }

    [MenuItem("Tools/碰撞/3. 清除本工具生成的网格碰撞", false, 12)]
    public static void ClearGenerated()
    {
        if (!CanEdit()) return;
        var scene = SceneManager.GetActiveScene();
        int count = 0;
        InUndoGroup("清除生成的网格碰撞", () =>
        {
            foreach (var marker in Components<GeneratedSceneCollision>(scene))
            {
                if (!marker || !marker.source || marker.transform.parent != marker.source.transform) continue;
                Undo.DestroyObjectImmediate(marker.gameObject);
                count++;
            }
        });
        if (count > 0) EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[碰撞] 已清除 {count} 个生成碰撞。旧碰撞组保持当前状态，如需一并恢复请使用 Undo。");
    }

    [MenuItem("Tools/碰撞/4. 修复当前场景角色台阶参数", false, 13)]
    public static void RepairPlayers()
    {
        if (!CanEdit()) return;
        var scene = SceneManager.GetActiveScene();
        var result = new RepairResult();
        InUndoGroup("修复角色碰撞参数", () => RepairPlayers(scene, result));
        Finish(scene, result);
    }

    [MenuItem("Tools/碰撞/5. 检查当前场景碰撞", false, 14)]
    public static void AuditActiveScene()
    {
        if (!CanEdit()) return;
        var scene = SceneManager.GetActiveScene();
        int terrainErrors = 0, missing = 0, invalid = 0, legacy = 0;
        foreach (var terrain in Components<Terrain>(scene))
        {
            if (!terrain.gameObject.activeInHierarchy) continue;
            var col = terrain.GetComponent<TerrainCollider>();
            if (!terrain.terrainData || !col || !col.enabled || col.terrainData != terrain.terrainData) terrainErrors++;
        }
        foreach (var filter in Candidates(scene, null))
        {
            if (HasSolidCollider(filter)) continue;
            var marker = FindGenerated(filter);
            var col = marker ? marker.GetComponent<MeshCollider>() : null;
            if (!col || !col.enabled || col.isTrigger || col.sharedMesh != CollisionMesh(filter)) missing++;
        }
        foreach (var col in Components<MeshCollider>(scene))
            if (col.enabled && col.gameObject.activeInHierarchy && !col.sharedMesh) invalid++;
        foreach (var t in Components<Transform>(scene))
            if (t.gameObject.activeInHierarchy && IsLegacyRoot(t)) legacy++;
        string summary = $"{scene.name}：地形异常 {terrainErrors}；待补网格 {missing}；空网格碰撞 {invalid}；启用的旧碰撞组 {legacy}。";
        Debug.Log("[碰撞检查] " + summary);
        foreach (var player in Components<SimplePlayerController>(scene))
        {
            var cc = player.GetComponent<CharacterController>();
            if (!cc || !cc.enabled || !cc.detectCollisions)
                Debug.LogWarning("[碰撞检查] 角色碰撞控制器未启用。", player);
            if (cc && cc.stepOffset < 0.35f) Debug.LogWarning("[碰撞检查] 台阶高度不足 0.35，较高台阶可能被挡住。", player);
            int ground = LayerMask.NameToLayer("Ground");
            if (ground >= 0 && Physics.GetIgnoreLayerCollision(player.gameObject.layer, ground))
                Debug.LogWarning("[碰撞检查] 角色所在 Layer 不与 Ground 碰撞，请检查物理矩阵。", player);
        }
        EditorUtility.DisplayDialog("碰撞检查", summary + "\n详情见 Console。", "好");
    }

    [MenuItem("Tools/碰撞/6. 仅保留新环境碰撞并删除旧碰撞", false, 15)]
    public static void KeepGeneratedOnly()
    {
        if (!CanEdit()) return;
        var scene = SceneManager.GetActiveScene();
        int removed = ReplaceEnvironmentColliders(scene);
        Debug.Log($"[碰撞清理] 删除旧环境碰撞 {removed} 个；保留新网格、地形、角色、动态物体和触发器。支持 Undo。");
    }

    public static int ReplaceEnvironmentColliders(Scene scene)
    {
        int removed = 0;
        try
        {
            InUndoGroup("只保留新环境碰撞", () =>
            {
                // Force replacement even for meshes that had authored colliders.
                RepairScene(scene, null, true, new RepairResult(), true);
                var candidates = Candidates(scene, null);
                var owned = new HashSet<Collider>();
                foreach (var filter in candidates)
                {
                    var marker = FindGenerated(filter);
                    var col = marker ? marker.GetComponent<MeshCollider>() : null;
                    if (!col || !col.enabled || !col.gameObject.activeInHierarchy
                        || col.isTrigger || col.sharedMesh != CollisionMesh(filter))
                        throw new InvalidOperationException($"{filter.name} 的替代碰撞未准备好，已取消清理。");
                    owned.Add(col);
                }
                foreach (var col in Components<Collider>(scene))
                {
                    if (!col || owned.Contains(col) || col is TerrainCollider || col is CharacterController || col.isTrigger) continue;
                    if (col.GetComponentInParent<Rigidbody>(true) || col.GetComponentInParent<Animator>(true)
                        || col.GetComponentInParent<CharacterController>(true) || col.GetComponentInParent<SimplePlayerController>(true)) continue;
                    Undo.DestroyObjectImmediate(col);
                    removed++;
                }
                foreach (var t in Components<Transform>(scene))
                {
                    if (!t || !IsLegacyRoot(t)) continue;
                    // Only remove empty collision containers; never delete unrelated content.
                    bool empty = true;
                    foreach (var component in t.GetComponentsInChildren<Component>(true))
                        if (!(component is Transform)) { empty = false; break; }
                    if (empty) Undo.DestroyObjectImmediate(t.gameObject);
                }
                Physics.SyncTransforms();
                EditorSceneManager.MarkSceneDirty(scene);
            });
        }
        finally { EditorUtility.ClearProgressBar(); }
        return removed;
    }

    static void RunRepair(Scene scene, GameObject root, bool replaceLegacy)
    {
        var result = new RepairResult();
        try
        {
            InUndoGroup("修复场景碰撞", () => RepairScene(scene, root, replaceLegacy, result));
            Finish(scene, result);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("修复未完成", "本次修改已撤销，原场景碰撞保留。\n" + ex.Message, "好");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    // Also callable by scene validation; never opens or saves scenes implicitly.
    public static void RepairScene(Scene scene, GameObject root, bool replaceLegacy, RepairResult result, bool replaceExisting = false)
    {
        if (!scene.IsValid() || !scene.isLoaded || (root && root.scene != scene))
            throw new ArgumentException("对象必须属于已加载的目标场景。");
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
            throw new InvalidOperationException("请先退出 Play / Prefab 模式。");
        if (replaceLegacy)
        {
            foreach (var t in Components<Transform>(scene))
            {
                if (!t.gameObject.activeInHierarchy || IsInsideLegacyRoot(t)) continue;
                if (PrefabUtility.GetPrefabInstanceStatus(t.gameObject) == PrefabInstanceStatus.MissingAsset)
                    throw new InvalidOperationException($"{t.name} 的预制体资源缺失，保留旧碰撞。请恢复资源后重试。");
                var filter = t.GetComponent<MeshFilter>();
                if (filter && !filter.sharedMesh && t.GetComponent<MeshRenderer>())
                    throw new InvalidOperationException($"{t.name} 缺少模型网格，保留旧碰撞。请恢复资源后重试。");
            }
        }
        var candidates = Candidates(scene, root);
        if (replaceLegacy && candidates.Count == 0)
            throw new InvalidOperationException("没有可用环境网格，未停用旧碰撞。请先恢复场景资源。");
        int processed = 0;
        foreach (var filter in candidates)
        {
            if (!Application.isBatchMode && processed++ % 100 == 0
                && EditorUtility.DisplayCancelableProgressBar("修复场景碰撞", filter.name, (float)processed / candidates.Count))
                throw new OperationCanceledException("操作已取消。");
            if (!replaceExisting && HasSolidCollider(filter)) { result.existing++; continue; }
            var marker = FindGenerated(filter);
            if (!marker)
            {
                var go = new GameObject(GeneratedChild);
                Undo.RegisterCreatedObjectUndo(go, "生成网格碰撞");
                SceneManager.MoveGameObjectToScene(go, scene);
                Undo.SetTransformParent(go.transform, filter.transform, "绑定碰撞源模型");
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                marker = Undo.AddComponent<GeneratedSceneCollision>(go);
                marker.source = filter;
            }
            var collider = marker.GetComponent<MeshCollider>();
            if (!collider) collider = Undo.AddComponent<MeshCollider>(marker.gameObject);
            Undo.RecordObject(collider, "更新网格碰撞");
            Undo.RecordObject(marker.gameObject, "设置环境碰撞层");
            int ground = LayerMask.NameToLayer("Ground");
            marker.gameObject.layer = ground >= 0 ? ground : filter.gameObject.layer;
            collider.convex = false;
            collider.isTrigger = false;
            collider.sharedMesh = CollisionMesh(filter);
            collider.enabled = true;
            marker.gameObject.SetActive(true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            result.meshes++;
        }
        if (root == null)
        {
            RepairTerrains(scene, result);
            RepairPlayers(scene, result);
        }
        if (replaceLegacy)
        {
            foreach (var t in Components<Transform>(scene))
            {
                if (!t.gameObject.activeSelf || !IsLegacyRoot(t)) continue;
                Undo.RecordObject(t.gameObject, "停用旧的包围盒碰撞");
                t.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                result.legacyRoots++;
            }
        }
        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene);
    }

    static List<MeshFilter> Candidates(Scene scene, GameObject root)
    {
        var chosenLod = new HashSet<Renderer>();
        var allLods = new HashSet<Renderer>();
        foreach (var group in Components<LODGroup>(scene))
        {
            bool chosen = false;
            foreach (var lod in group.GetLODs())
            {
                bool hasMesh = false;
                foreach (var r in lod.renderers)
                {
                    if (!r) continue;
                    allLods.Add(r);
                    if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh) hasMesh = true;
                }
                if (chosen || !hasMesh) continue;
                foreach (var r in lod.renderers) if (r) chosenLod.Add(r);
                chosen = true;
            }
        }
        var result = new List<MeshFilter>();
        var filters = root ? root.GetComponentsInChildren<MeshFilter>(true) : Components<MeshFilter>(scene);
        foreach (var filter in filters)
        {
            if (!filter.gameObject.activeInHierarchy || !filter.sharedMesh || filter.sharedMesh.vertexCount < 3) continue;
            if (IsBillboard(filter)) continue;
            if (IsSoftVegetation(filter)) continue;
            var renderer = filter.GetComponent<MeshRenderer>();
            if (!renderer || (allLods.Contains(renderer) ? !chosenLod.Contains(renderer) : !renderer.enabled)) continue;
            if (renderer.bounds.size.sqrMagnitude < 0.0025f) continue;
            if (filter.GetComponentInParent<Rigidbody>() || filter.GetComponentInParent<Animator>()
                || filter.GetComponentInParent<CharacterController>() || filter.GetComponentInParent<GeneratedSceneCollision>()) continue;
            bool skip = false;
            for (var t = filter.transform; t != null; t = t.parent)
            {
                if (IsLegacyRoot(t) || Decoration.IsMatch(t.name) || t.GetComponent<Canvas>()
                    || t.GetComponent<ParticleSystem>()) { skip = true; break; }
            }
            if (!skip) result.Add(filter);
        }
        return result;
    }

    static bool HasSolidCollider(MeshFilter filter)
    {
        // A collider on an arbitrary parent does not prove coverage of this mesh.
        foreach (var col in filter.GetComponents<Collider>())
            if (col.enabled && !col.isTrigger && (!(col is MeshCollider mesh) || mesh.sharedMesh)) return true;
        return false;
    }

    static GeneratedSceneCollision FindGenerated(MeshFilter filter)
    {
        foreach (var marker in filter.GetComponentsInChildren<GeneratedSceneCollision>(true))
            if (marker.source == filter && marker.transform.parent == filter.transform) return marker;
        return null;
    }

    static bool IsLegacyRoot(Transform t) => t.name == LegacyGeneratedRoot
        || t.name == "CollisionHolderCompA" || t.name == "CollisionHolderCompB" || t.name == "CollisionHolderCompC";

    static bool IsInsideLegacyRoot(Transform t)
    {
        for (; t != null; t = t.parent) if (IsLegacyRoot(t)) return true;
        return false;
    }

    static T[] Components<T>(Scene scene) where T : Component
    {
        var result = new List<T>();
        foreach (var go in scene.GetRootGameObjects()) result.AddRange(go.GetComponentsInChildren<T>(true));
        return result.ToArray();
    }

    static void RepairTerrains(Scene scene, RepairResult result)
    {
        foreach (var terrain in Components<Terrain>(scene))
        {
            if (!terrain.gameObject.activeInHierarchy) continue;
            if (!terrain.terrainData) throw new InvalidOperationException($"地形 {terrain.name} 缺少 TerrainData。");
            var col = terrain.GetComponent<TerrainCollider>();
            if (col && col.enabled && col.terrainData == terrain.terrainData) continue;
            if (!col) col = Undo.AddComponent<TerrainCollider>(terrain.gameObject);
            Undo.RecordObject(col, "修复地形碰撞数据");
            col.terrainData = terrain.terrainData;
            col.enabled = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(col);
            result.terrains++;
        }
    }

    static void RepairPlayers(Scene scene, RepairResult result)
    {
        foreach (var player in Components<SimplePlayerController>(scene))
        {
            var cc = player.GetComponent<CharacterController>();
            if (!cc) continue;
            Undo.RecordObject(cc, "修复台阶与胶囊参数");
            cc.enabled = true;
            cc.detectCollisions = true;
            cc.minMoveDistance = 0f;
            cc.skinWidth = Mathf.Clamp(cc.radius * 0.1f, 0.01f, 0.05f);
            cc.stepOffset = Mathf.Min(0.4f, cc.height * 0.25f * Mathf.Abs(cc.transform.lossyScale.y));
            cc.slopeLimit = 50f;
            Undo.RecordObject(player, "修复角色贴地参数");
            player.groundSnapDistance = 0.3f;
            player.terminalFallSpeed = 40f;
            var body = player.GetComponent<Rigidbody>();
            if (body)
            {
                Undo.RecordObject(body, "使用角色控制器驱动碰撞");
                body.isKinematic = true;
                body.useGravity = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(body);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(cc);
            PrefabUtility.RecordPrefabInstancePropertyModifications(player);
            result.players++;
        }
    }

    static bool CanEdit()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode && PrefabStageUtility.GetCurrentPrefabStage() == null) return true;
        EditorUtility.DisplayDialog("需要场景编辑模式", "请先退出 Play / Prefab 模式，在目标场景运行。", "好");
        return false;
    }

    static void InUndoGroup(string name, Action action)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(name);
        try { action(); Undo.CollapseUndoOperations(group); }
        catch { Undo.RevertAllDownToGroup(group); throw; }
    }

    static void Finish(Scene scene, RepairResult result)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[碰撞] {scene.name}\n{result}");
        EditorUtility.DisplayDialog("碰撞处理完成", result + "\n\n请在门洞、桥面和楼梯处试走，再保存场景。模型缺面或过高台阶仍需局部调整。", "好");
    }
}
