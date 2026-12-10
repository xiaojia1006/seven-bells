using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Splits the known Fantasy Kingdom door components without changing imported FBXs.</summary>
public static class WoodenDoorCatalogBuilder
{
    const string Folder = "Assets/Generated/Doors";
    sealed class Part
    {
        public int[] vertices;
        public Bounds bounds, uv;
    }
    sealed class Door
    {
        public Bounds panel, region;
        public float lift;
        public readonly HashSet<int> vertices = new HashSet<int>();
    }

    static List<Part> Parts(Mesh mesh)
    {
        var v = mesh.vertices;
        var uv = mesh.uv;
        if (uv.Length != v.Length) uv = new Vector2[v.Length];
        var parent = Enumerable.Range(0, v.Length).ToArray();
        int Root(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
        void Union(int a, int b) { parent[Root(a)] = Root(b); }
        var weld = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < v.Length; i++)
        {
            var key = Vector3Int.RoundToInt(v[i] * 1000f);
            if (weld.TryGetValue(key, out int other)) Union(i, other); else weld[key] = i;
        }
        var triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        { Union(triangles[i], triangles[i + 1]); Union(triangles[i], triangles[i + 2]); }
        var parts = new List<Part>();
        foreach (var group in Enumerable.Range(0, v.Length).GroupBy(Root))
        {
            var indices = group.ToArray();
            var b = new Bounds(v[indices[0]], Vector3.zero);
            var u = new Bounds(uv[indices[0]], Vector3.zero);
            foreach (int i in indices) { b.Encapsulate(v[i]); u.Encapsulate(uv[i]); }
            parts.Add(new Part { vertices = indices, bounds = b, uv = u });
        }
        return parts;
    }

    static bool IsPanel(Part p)
    {
        var s = p.bounds.size;
        float width = Mathf.Max(s.x, s.z), depth = Mathf.Min(s.x, s.z);
        // Detailed cottage door, with its surrounding frame deliberately excluded.
        if (Mathf.Abs(width - .9863f) < .012f && Mathf.Abs(s.y - 2.1545f) < .012f
            && depth < .08f && p.uv.max.x < .13f && p.uv.max.y < .24f) return true;
        // Flat cottage panels, rectangular wall doors, arched doors and the two main gates.
        return width > .9f && width < 4.4f && s.y > 2f && s.y < 5.7f
            && depth < .11f && s.y > width * 1.15f
            && p.uv.min.x > .25f && p.uv.max.x < .50f
            && p.uv.min.y > .25f && p.uv.max.y < .51f;
    }

    static bool Contains(Bounds outer, Bounds inner)
    { return outer.Contains(inner.min) && outer.Contains(inner.max); }

    static List<Door> Doors(List<Part> parts, string model)
    {
        var doors = new List<Door>();
        foreach (var p in parts.Where(IsPanel))
        {
            if (doors.Any(d => d.vertices.Contains(p.vertices[0]))) continue;
            var region = p.bounds;
            bool alongX = region.size.x >= region.size.z;
            // Gate straps extend 7.6 cm past each edge of the wooden panel.
            region.Expand(model.StartsWith("Composition_", StringComparison.Ordinal) && p.bounds.size.y > 3f ? new Vector3(.40f, .12f, .40f) : (alongX ? new Vector3(.10f, .04f, .36f) : new Vector3(.36f, .04f, .10f)));
            // Castle portcullises use the arched gate panel (including the smaller
            // tower gates). Cottage and wall access doors remain hinged.
            bool portcullis = model.StartsWith("Composition_", StringComparison.Ordinal)
                && p.bounds.size.y > 3f && Mathf.Max(p.bounds.size.x, p.bounds.size.z) > 2f;
            var door = new Door { panel = p.bounds, region = region,
                lift = portcullis ? p.bounds.size.y + .6f : 0f };
            foreach (var part in parts)
            {
                bool belongs = Contains(region, part.bounds);
                if (door.lift > 0f && model == "Composition_28")
                {
                    // The lattice is independent of the arched stone frame. One side starts raised.
                    float barX = p.bounds.center.x > 246f ? 249.367f : 243.129f;
                    var b = part.bounds;
                    // Rivet heads are 0.2384 m deep, wider than the 0.166 m bars.
                    // The old 0.18 cutoff left every rivet floating in the doorway.
                    if (Mathf.Abs(b.center.x - barX) < .025f && b.size.x < .26f
                        && b.size.z < 5.2f && b.min.z > -66.5f && b.max.z < -61f
                        && b.size.y < 9.2f && b.min.y > -9.7f && b.max.y < 5.1f) belongs = true;
                }
                if (belongs && !doors.Any(d => d.vertices.Contains(part.vertices[0]))) door.vertices.UnionWith(part.vertices);
            }
            doors.Add(door);
        }
        return doors;
    }

    static Mesh Split(Mesh source, HashSet<int> vertices, bool keep, string name, bool compact)
    {
        var triangles = new int[source.subMeshCount][];
        for (int s = 0; s < triangles.Length; s++)
        {
            var original = source.GetTriangles(s);
            var chosen = new List<int>();
            for (int i = 0; i < original.Length; i += 3)
            {
                bool selected = vertices.Contains(original[i]) && vertices.Contains(original[i + 1]) && vertices.Contains(original[i + 2]);
                if (selected == keep) { chosen.Add(original[i]); chosen.Add(original[i + 1]); chosen.Add(original[i + 2]); }
            }
            triangles[s] = chosen.ToArray();
        }
        Mesh mesh;
        {
            var used = compact ? triangles.SelectMany(t => t).Distinct().OrderBy(i => i).ToArray()
                : Enumerable.Range(0, source.vertexCount).ToArray();
            var remap = new Dictionary<int, int>();
            for (int i = 0; i < used.Length; i++) remap[used[i]] = i;
            mesh = new Mesh { indexFormat = source.indexFormat };
            var v = source.vertices; mesh.vertices = used.Select(i => v[i]).ToArray();
            var n = source.normals; if (n.Length == v.Length) mesh.normals = used.Select(i => n[i]).ToArray();
            var t = source.tangents; if (t.Length == v.Length) mesh.tangents = used.Select(i => t[i]).ToArray();
            var c = source.colors32; if (c.Length == v.Length) mesh.colors32 = used.Select(i => c[i]).ToArray();
            for (int channel = 0; channel < 8; channel++)
            {
                var uvs = new List<Vector4>(); source.GetUVs(channel, uvs);
                if (uvs.Count == v.Length) mesh.SetUVs(channel, used.Select(i => uvs[i]).ToList());
            }
            for (int s = 0; s < triangles.Length; s++) triangles[s] = triangles[s].Select(i => remap[i]).ToArray();
        }
        mesh.name = name;
        mesh.subMeshCount = triangles.Length;
        for (int s = 0; s < triangles.Length; s++) mesh.SetTriangles(triangles[s], s, false);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Exterior-only source models need inward-facing surfaces once doors open.
    // Keep these visual faces separate from the unchanged collision mesh.
    static Mesh WithBackfaces(Mesh source, string name)
    {
        var mesh = new Mesh { name = name };
        int count = source.vertexCount;
        if (count * 2 > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        var v = source.vertices; mesh.vertices = v.Concat(v).ToArray();
        var n = source.normals;
        if (n.Length == count) mesh.normals = n.Concat(n.Select(x => -x)).ToArray();
        var t = source.tangents;
        if (t.Length == count) mesh.tangents = t.Concat(t.Select(x => new Vector4(x.x, x.y, x.z, -x.w))).ToArray();
        var c = source.colors32;
        if (c.Length == count) mesh.colors32 = c.Concat(c).ToArray();
        for (int channel = 0; channel < 8; channel++)
        {
            var uv = new List<Vector4>(); source.GetUVs(channel, uv);
            if (uv.Count == count) mesh.SetUVs(channel, uv.Concat(uv).ToList());
        }
        mesh.subMeshCount = source.subMeshCount;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            var front = source.GetTriangles(sub);
            var both = new int[front.Length * 2]; Array.Copy(front, both, front.Length);
            for (int i = 0; i < front.Length; i += 3)
            { both[front.Length+i] = front[i]+count; both[front.Length+i+1] = front[i+2]+count; both[front.Length+i+2] = front[i+1]+count; }
            mesh.SetTriangles(both, sub, false);
        }
        mesh.RecalculateBounds(); return mesh;
    }

    static Mesh SaveMesh(Mesh mesh)
    {
        string path = Folder + "/" + mesh.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing) { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); return existing; }
        AssetDatabase.CreateAsset(mesh, path); return mesh;
    }

    // Coarse LODs can span a doorway with a single wall triangle. Clip only the
    // doorway volume; dropping that whole triangle would also delete the wall.
    static void CutDoorways(Mesh mesh, List<Door> doors)
    {
        var positions = mesh.vertices.ToList();
        var normals = mesh.normals.ToList();
        var tangents = mesh.tangents.ToList();
        var colors = mesh.colors.ToList();
        bool hasNormals = normals.Count == positions.Count;
        bool hasTangents = tangents.Count == positions.Count;
        bool hasColors = colors.Count == positions.Count;
        var uvs = new List<Vector4>[8];
        for (int c = 0; c < 8; c++) { uvs[c] = new List<Vector4>(); mesh.GetUVs(c, uvs[c]); }
        int Add(int a, int b, float t)
        {
            int index = positions.Count;
            positions.Add(Vector3.LerpUnclamped(positions[a], positions[b], t));
            if (hasNormals) normals.Add(Vector3.LerpUnclamped(normals[a], normals[b], t).normalized);
            if (hasTangents) tangents.Add(Vector4.LerpUnclamped(tangents[a], tangents[b], t));
            if (hasColors) colors.Add(Color.LerpUnclamped(colors[a], colors[b], t));
            for (int c = 0; c < 8; c++)
                if (uvs[c].Count > 0) uvs[c].Add(Vector4.LerpUnclamped(uvs[c][a], uvs[c][b], t));
            return index;
        }
        var volumes = doors.Select(d => { var b = d.panel; bool x = b.size.x >= b.size.z;
            b.Expand(x ? new Vector3(.025f, .025f, 1f) : new Vector3(1f, .025f, .025f)); return b; }).ToArray();
        var submeshes = new List<int>[mesh.subMeshCount];
        for (int sub = 0; sub < submeshes.Length; sub++)
        {
            var input = mesh.GetTriangles(sub); var output = new List<int>();
            for (int tri = 0; tri < input.Length; tri += 3)
            {
                var polygons = new List<List<int>> { new List<int> { input[tri], input[tri + 1], input[tri + 2] } };
                foreach (var volume in volumes)
                {
                    var remaining = new List<List<int>>();
                    foreach (var polygon in polygons)
                    {
                        var bounds = new Bounds(positions[polygon[0]], Vector3.zero);
                        foreach (int index in polygon) bounds.Encapsulate(positions[index]);
                        if (!bounds.Intersects(volume)) { remaining.Add(polygon); continue; }
                        var inside = polygon;
                        for (int plane = 0; plane < 6 && inside.Count >= 3; plane++)
                        {
                            int axis = plane / 2; bool minimum = plane % 2 == 0;
                            float edge = minimum ? volume.min[axis] : volume.max[axis];
                            float Distance(int index) { return (positions[index][axis] - edge) * (minimum ? 1f : -1f); }
                            var next = new List<int>(); var outside = new List<int>();
                            for (int i = 0; i < inside.Count; i++)
                            {
                                int a = inside[i], b = inside[(i + 1) % inside.Count];
                                float da = Distance(a), db = Distance(b);
                                bool ia = da >= 0f, ib = db >= 0f;
                                (ia ? next : outside).Add(a);
                                if (ia != ib) { int v = Add(a, b, da / (da - db)); next.Add(v); outside.Add(v); }
                            }
                            if (outside.Count >= 3) remaining.Add(outside);
                            inside = next;
                        }
                    }
                    polygons = remaining;
                }
                foreach (var polygon in polygons)
                    for (int i = 1; i + 1 < polygon.Count; i++)
                    { output.Add(polygon[0]); output.Add(polygon[i]); output.Add(polygon[i + 1]); }
            }
            submeshes[sub] = output;
        }
        mesh.Clear();
        if (positions.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(positions);
        if (hasNormals) mesh.SetNormals(normals);
        if (hasTangents) mesh.SetTangents(tangents);
        if (hasColors) mesh.SetColors(colors);
        for (int c = 0; c < 8; c++) if (uvs[c].Count > 0) mesh.SetUVs(c, uvs[c]);
        mesh.subMeshCount = submeshes.Length;
        for (int sub = 0; sub < submeshes.Length; sub++) mesh.SetTriangles(submeshes[sub], sub, false);
        mesh.RecalculateBounds();
    }

    [MenuItem("Tools/Doors/重新生成全部木门资源")]
    public static void Build()
    {
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory("Assets/Resources");
        AssetDatabase.Refresh();
        var entries = new List<DoorModelCatalog.Entry>();
        var report = new StringBuilder();
        int doorCount = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Model").OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.Contains("/Houses/") && !path.Contains("/Compositions/")) continue;
            string model = Path.GetFileNameWithoutExtension(path);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var filters = asset.GetComponentsInChildren<MeshFilter>(true);
            var lod0 = filters.FirstOrDefault(f => f.name.Contains("LOD0"));
            if (!lod0) continue;
            var doors = Doors(Parts(lod0.sharedMesh), model);
            if (doors.Count == 0) continue;
            var leaves = new List<DoorModelCatalog.Leaf>();
            for (int d = 0; d < doors.Count; d++)
            {
                var door = doors[d]; var b = door.panel;
                var front = Split(lod0.sharedMesh, door.vertices, true, model + "_Door" + d, true);
                var mesh = SaveMesh(WithBackfaces(front, front.name));
                UnityEngine.Object.DestroyImmediate(front);
                if (mesh.vertexCount == 0) throw new Exception("Empty door: " + model);
                leaves.Add(new DoorModelCatalog.Leaf { mesh = mesh, lift = door.lift, interactionBounds = b,
                    hinge = b.size.x >= b.size.z ? new Vector3(b.min.x, b.min.y, b.center.z) : new Vector3(b.center.x, b.min.y, b.min.z) });
                report.AppendLine(model + " door=" + d + " center=" + b.center.ToString("F3") + " vertices=" + mesh.vertexCount + " lift=" + door.lift);
                doorCount++;
            }
            foreach (var filter in filters)
            {
                var source = filter.sharedMesh;
                var selected = new HashSet<int>();
                if (filter == lod0) foreach (var door in doors) selected.UnionWith(door.vertices);
                else
                {
                    var parts = Parts(source);
                    var lowerDoors = Doors(parts, model);
                    foreach (var door in lowerDoors) selected.UnionWith(door.vertices);
                    // Shadow proxies and coarse LODs have fewer details but the same doorway positions.
                    foreach (var part in parts)
                        if (doors.Any(d => Contains(d.region, part.bounds))) selected.UnionWith(part.vertices);
                }
                var frameMesh = Split(source, selected, false, source.name + "_DoorFrame", false);
                if (filter == lod0)
                {
                    int total = leaves.Sum(l => l.mesh.triangles.Length / 2) + frameMesh.triangles.Length;
                    if (total != source.triangles.Length) throw new Exception("Triangle partition mismatch: " + model);
                }
                var openings = filter != lod0 ? doors : doors.Where(d => d.lift > 0f).ToList();
                if (openings.Count > 0) CutDoorways(frameMesh, openings);
                var frame = SaveMesh(frameMesh);
                if (frame.triangles.Length == 0) throw new Exception("Empty building frame: " + source.name);
                var visual = SaveMesh(WithBackfaces(frame, source.name + "_DoorFrameVisual"));
                Mesh floor = null;
                if (filter == lod0 && leaves.Count > 0)
                {
                    var generatedFloor = DoorInteriorFloorBuilder.Build(frame, leaves.ToArray());
                    if (generatedFloor) floor = SaveMesh(generatedFloor);
                }
                entries.Add(new DoorModelCatalog.Entry { source = source, frame = frame, visual = visual, floor = floor, leaves = filter == lod0 ? leaves.ToArray() : Array.Empty<DoorModelCatalog.Leaf>() });
                report.AppendLine("  " + source.name + " removed indices=" + (source.triangles.Length - frame.triangles.Length));
            }
        }
        const string catalogPath = "Assets/Resources/WoodenDoorCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<DoorModelCatalog>(catalogPath);
        if (!catalog) { catalog = ScriptableObject.CreateInstance<DoorModelCatalog>(); AssetDatabase.CreateAsset(catalog, catalogPath); }
        catalog.entries = entries.ToArray(); EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/DoorValidation");
        report.AppendLine("TOTAL doors=" + doorCount + " meshes=" + entries.Count);
        File.WriteAllText("Library/DoorValidation/door-catalog.txt", report.ToString());
        Debug.Log("Wooden door catalog: " + doorCount + " doors, " + entries.Count + " meshes.");
    }
}

