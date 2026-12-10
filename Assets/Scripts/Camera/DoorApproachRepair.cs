using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Fixed threshold ramps for entrances whose exterior steps do not meet the sill.
// Generated at runtime; imported models and the saved scene remain unchanged.
public static class DoorApproachRepair
{
    public static void Install(Scene scene)
    {
        Physics.SyncTransforms();
        foreach (var root in scene.GetRootGameObjects())
        foreach (var door in root.GetComponentsInChildren<InteractiveDoor>())
        {
            if (!door.useInteractionBounds || !door.transform.parent) continue;
            var parent = door.transform.parent;
            var source = parent.GetComponent<MeshFilter>();
            if (!source) continue;
            Bounds bounds = door.interactionBounds;
            bool alongX = bounds.size.x >= bounds.size.z;
            Vector3 normal = parent.TransformVector(alongX ? Vector3.forward : Vector3.right).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, normal).normalized;
            Vector3 sill = parent.TransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            float width = parent.TransformVector(alongX ? Vector3.right * bounds.size.x : Vector3.forward * bounds.size.z).magnitude;
            foreach (int sign in new[] { -1, 1 })
            {
                string name = "DoorApproach_" + door.GetEntityId() + "_" + sign;
                if (parent.Find(name)) continue;
                Vector3 direction = normal * sign;
                if (!Ground(sill + direction * .75f, out var near) || !Ground(sill + direction * 1.25f, out var far)) continue;
                float drop = sill.y - near.point.y;
                if (drop < .28f && drop > -.12f) continue;
                if (Mathf.Abs(sill.y - far.point.y) > .85f) continue;
                // A paving cluster overlaps this particular entrance. Shape only
                // that cluster within the approach, leaving the rest of it intact.
                if (drop < -.12f) RecessPaving(sill, normal, width);
                Vector3 a = sill - across * (width * .5f + .06f) + direction * .08f - Vector3.up * .008f;
                Vector3 b = sill + across * (width * .5f + .06f) + direction * .08f - Vector3.up * .008f;
                Vector3 c = sill + across * (width * .5f + .06f) + direction * 1.28f;
                Vector3 d = sill - across * (width * .5f + .06f) + direction * 1.28f;
                c.y = d.y = far.point.y + .008f;
                var mesh = Ramp(parent, a, b, c, d);
                var go = new GameObject(name); go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                var original = parent.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = original.sharedMaterials;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.AddComponent<DoorCollisionMeshOwner>().mesh = mesh;
                DoorModelCatalog.IncludeInLODs(source, renderer);
            }
        }
        Physics.SyncTransforms();
    }

    static bool Ground(Vector3 point, out RaycastHit result)
    {
        float closest = float.PositiveInfinity; result = default;
        foreach (var hit in Physics.RaycastAll(point + Vector3.up * .35f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y < .65f || hit.collider is CharacterController || hit.collider.GetComponent<InteractiveDoor>()) continue;
            if (hit.distance < closest) { closest = hit.distance; result = hit; }
        }
        return closest < float.PositiveInfinity;
    }

    static Mesh Ramp(Transform parent, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
        void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s, bool top)
        {
            p = parent.InverseTransformPoint(p); q = parent.InverseTransformPoint(q);
            r = parent.InverseTransformPoint(r); s = parent.InverseTransformPoint(s);
            if (top && Vector3.Dot(Vector3.Cross(q - p, r - p), parent.InverseTransformDirection(Vector3.up)) < 0)
            { var swap = q; q = s; s = swap; }
            int i = vertices.Count; vertices.Add(p); vertices.Add(q); vertices.Add(r); vertices.Add(s);
            uv.Add(new Vector2(.28f,.28f)); uv.Add(new Vector2(.34f,.28f)); uv.Add(new Vector2(.34f,.46f)); uv.Add(new Vector2(.28f,.46f));
            triangles.AddRange(new[] { i,i+1,i+2,i,i+2,i+3 });
        }
        Quad(a,b,c,d,true);
        var down = Vector3.down * .12f;
        // Both windings retain a visible underside under mirrored instances.
        Quad(d+down,c+down,b+down,a+down,false); Quad(a+down,b+down,c+down,d+down,false);
        Quad(a+down,b+down,b,a,false); Quad(b+down,c+down,c,b,false);
        Quad(c+down,d+down,d,c,false); Quad(d+down,a+down,a,d,false);
        var mesh = new Mesh { name = "DoorThresholdRamp" };
        mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }

    static void RecessPaving(Vector3 sill, Vector3 normal, float width)
    {
        var found = new HashSet<MeshFilter>();
        foreach (var collider in Physics.OverlapBox(sill + Vector3.up * .15f, new Vector3(width*.5f+.1f,.4f,1.3f), Quaternion.LookRotation(normal)))
        {
            var marker = collider.GetComponent<GeneratedSceneCollision>();
            var source = marker ? marker.source : collider.GetComponent<MeshFilter>();
            if (!source || !source.sharedMesh || !source.sharedMesh.name.StartsWith("Composition_171_",StringComparison.Ordinal) || !found.Add(source)) continue;
            var group = source.GetComponentInParent<LODGroup>();
            var filters = group ? group.GetComponentsInChildren<MeshFilter>(true) : new[] { source };
            Matrix4x4 portal = Matrix4x4.TRS(sill, Quaternion.LookRotation(normal), Vector3.one).inverse;
            var volume = new Bounds(new Vector3(0,1.1f,0),new Vector3(width+.18f,2.6f,2.5f));
            foreach (var filter in filters)
            {
                if (!filter.sharedMesh || !filter.sharedMesh.name.StartsWith("Composition_171_",StringComparison.Ordinal)) continue;
                var original = filter.sharedMesh;
                Mesh clipped = Clip(original, portal * filter.transform.localToWorldMatrix, volume);
                filter.sharedMesh = clipped;
                filter.gameObject.AddComponent<DoorCollisionMeshOwner>().mesh = clipped;
                foreach (var meshCollider in filter.GetComponentsInChildren<MeshCollider>(true))
                    if (meshCollider.sharedMesh == original) meshCollider.sharedMesh = clipped;
            }
        }
    }

    // Subtract a doorway-sized volume; interpolate all imported vertex attributes.
    static Mesh Clip(Mesh source, Matrix4x4 toPortal, Bounds volume)
    {
        var positions = new List<Vector3>(source.vertices); var normals = new List<Vector3>(source.normals);
        var tangents = new List<Vector4>(source.tangents); var colors = new List<Color>(source.colors);
        bool hasNormals = normals.Count == positions.Count, hasTangents = tangents.Count == positions.Count, hasColors = colors.Count == positions.Count;
        var uvs = new List<Vector4>[8];
        for (int c=0;c<8;c++) { uvs[c]=new List<Vector4>(); source.GetUVs(c,uvs[c]); }
        int Add(int a,int b,float t)
        {
            int i=positions.Count;positions.Add(Vector3.LerpUnclamped(positions[a],positions[b],t));
            if(hasNormals)normals.Add(Vector3.LerpUnclamped(normals[a],normals[b],t).normalized);
            if(hasTangents)tangents.Add(Vector4.LerpUnclamped(tangents[a],tangents[b],t));
            if(hasColors)colors.Add(Color.LerpUnclamped(colors[a],colors[b],t));
            for(int c=0;c<8;c++)if(uvs[c].Count>0)uvs[c].Add(Vector4.LerpUnclamped(uvs[c][a],uvs[c][b],t));return i;
        }
        var submeshes=new List<int>[source.subMeshCount];
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var input=source.GetTriangles(sub);var output=new List<int>();submeshes[sub]=output;
            for(int tri=0;tri<input.Length;tri+=3)
            {
                var inside=new List<int>{input[tri],input[tri+1],input[tri+2]};
                for(int plane=0;plane<6&&inside.Count>=3;plane++)
                {
                    int axis=plane/2;bool minimum=plane%2==0;float edge=minimum?volume.min[axis]:volume.max[axis];
                    float Distance(int index)=>(toPortal.MultiplyPoint3x4(positions[index])[axis]-edge)*(minimum?1:-1);
                    var next=new List<int>();var outside=new List<int>();
                    for(int i=0;i<inside.Count;i++)
                    {
                        int a=inside[i],b=inside[(i+1)%inside.Count];float da=Distance(a),db=Distance(b);bool ia=da>=0,ib=db>=0;
                        (ia?next:outside).Add(a);
                        if(ia!=ib){int v=Add(a,b,da/(da-db));next.Add(v);outside.Add(v);}
                    }
                    for(int i=1;i+1<outside.Count;i++)output.AddRange(new[]{outside[0],outside[i],outside[i+1]});
                    inside=next;
                }
            }
        }
        var mesh=new Mesh{name=source.name+"_DoorApproach",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        mesh.SetVertices(positions);if(hasNormals)mesh.SetNormals(normals);if(hasTangents)mesh.SetTangents(tangents);if(hasColors)mesh.SetColors(colors);
        for(int c=0;c<8;c++)if(uvs[c].Count>0)mesh.SetUVs(c,uvs[c]);mesh.subMeshCount=submeshes.Length;
        for(int i=0;i<submeshes.Length;i++)mesh.SetTriangles(submeshes[i],i,false);mesh.RecalculateBounds();return mesh;
    }
}
