using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Geometry coverage and runtime regression checks; runs in a temporary additive scene.</summary>
public static class DoorTraversalValidation
{
    sealed class Geometry { public Vector3[] v; public int[] t; }
    static Dictionary<Mesh,Geometry> cache;
    static StringBuilder report;
    static int checks, failures;
    static void Check(bool success,string message) { checks++;if(!success)failures++;report.AppendLine((success?"PASS ":"FAIL ")+message); }
    public static void Run()
    {
        report=new StringBuilder();cache=new Dictionary<Mesh,Geometry>();checks=failures=0;
        var catalog=Resources.Load<DoorModelCatalog>("WoodenDoorCatalog");
        if(!catalog)throw new Exception("Missing door catalog");
        foreach(var e in catalog.entries.Where(x=>x.leaves.Length>0))
        {
            int index=0;
            foreach(var l in e.leaves)
            {
                var b=l.interactionBounds;var n=b.size.x>=b.size.z?Vector3.forward:Vector3.right;
                var across=b.size.x>=b.size.z?Vector3.right:Vector3.forward;
                string key=e.frame.name+" door="+index++;
                int interiors=0;
                foreach(int sign in new[]{-1,1})
                {
                    var eye=b.center+n*(sign*1.3f);eye.y=b.min.y+.7f;
                    var doorway=b.center;doorway.y=eye.y;
                    float left=Hit(e.frame,eye,-across,true),right=Hit(e.frame,eye,across,true);
                    // A wall before the sample means that this point belongs to the next room/outdoors.
                    if(left>=14||right>=14||left+right<.75f||Hit(e.frame,doorway+n*(sign*.22f),n*sign,true)<1.02f)continue;
                    interiors++;
                    foreach(float depth in new[]{.35f,.7f,1.3f})foreach(float lateral in new[]{-.25f,0f,.25f})
                    {
                        var p=b.center+n*(sign*depth)+across*lateral;p.y=b.min.y+.3f;
                        float support=Mathf.Min(Hit(e.frame,p,Vector3.down),Hit(e.floor,p,Vector3.down));
                        Check(support<.55f,key+" interior="+sign+" depth="+depth+" lateral="+lateral+" support="+support.ToString("F3"));
                    }
                }
                // Every pedestrian entrance needs a landing on at least one side; the
                // single-wall Composition_108 facade shares its neighbour's floor.
                if(l.lift<=0&&!e.frame.name.StartsWith("Composition_108_"))
                {
                    bool support=false;
                    foreach(int sign in new[]{-1,1}){var p=b.center+n*(sign*.5f);p.y=b.min.y+.3f;support|=Mathf.Min(Hit(e.frame,p,Vector3.down),Hit(e.floor,p,Vector3.down))<.55f;}
                    Check(support,key+" landing");
                }
            }
        }
        var house=catalog.entries.First(e=>e.frame.name=="Preset_House_08_LOD0_DoorFrame");
        var middle=house.leaves.OrderBy(l=>l.interactionBounds.min.y).ElementAt(1).interactionBounds;
        foreach(float depth in new[]{.35f,1f,2f}){var p=middle.center-Vector3.right*depth;p.y=middle.min.y+.3f;Check(Hit(house.floor,p,Vector3.down)<.5f,"House08 middle floor inward -X depth="+depth);}
        Directory.CreateDirectory("Library/DoorValidation");
        File.WriteAllText("Library/DoorValidation/traversal-validation.txt",report.ToString());
        var active=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewPreviewScene();
        var roots=new List<GameObject>();var material=new Material(Shader.Find("Unlit/Color"));
        try
        {
            int i=0;
            foreach(var e in catalog.entries)
            {
                var root=new GameObject("DoorRegression_"+e.frame.name);SceneManager.MoveGameObjectToScene(root,scene);roots.Add(root);
                root.transform.localScale=new Vector3(i%2==0?-1:1,1,1);
                root.transform.position=new Vector3((i%14)*500,0,(i/14)*500)-root.transform.TransformVector(e.source.bounds.center);i++;
                root.AddComponent<MeshFilter>().sharedMesh=e.source;var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
                root.AddComponent<MeshCollider>().sharedMesh=e.source;
                var group=root.AddComponent<LODGroup>();group.SetLODs(new[]{new LOD(.5f,new Renderer[]{renderer}),new LOD(.01f,new Renderer[]{renderer})});
            }
            int expected=catalog.entries.Sum(e=>e.leaves.Length);int installed=DoorModelCatalog.ConfigureScene(scene);
            Check(installed==expected,"runtime installed="+installed+" expected="+expected);
            Check(DoorModelCatalog.ConfigureScene(scene)==0,"runtime repeat installs no duplicate doors");
            var doors=roots.SelectMany(r=>r.GetComponentsInChildren<InteractiveDoor>()).ToArray();
            Check(doors.Length==expected,"runtime unique door count="+doors.Length);
            foreach(var door in doors)
            {
                var collision=door.GetComponent<MeshCollider>();Check(collision&&collision.convex&&collision.enabled,"mirrored convex collision "+door.transform.parent.name);
                var closed=door.transform.localPosition;var rotation=door.transform.localRotation;
                var floor=door.transform.parent.Find("DoorInteriorFloor");var floorPosition=floor?floor.position:Vector3.zero;
                door.Toggle();door.Advance(3);Check(door.IsOpen&&!door.IsMoving,"open "+door.transform.parent.name);
                if(floor)Check(floor.position==floorPosition,"floor stays fixed "+door.transform.parent.name);
                door.Toggle();door.Advance(3);Check(!door.IsOpen&&!door.IsMoving&&Vector3.Distance(closed,door.transform.localPosition)<.001f&&Quaternion.Angle(rotation,door.transform.localRotation)<.01f,"close restores pose "+door.transform.parent.name);
            }
            foreach(var root in roots)
            {
                var e=catalog.entries.First(x=>x.frame==root.GetComponent<MeshFilter>().sharedMesh);
                if(e.leaves.Length==0)Check(!root.GetComponent<MeshCollider>().enabled,"proxy collision disabled "+root.name);
                var floor=root.transform.Find("DoorInteriorFloor");if(!floor)continue;
                Check(floor.GetComponent<MeshCollider>().sharedMesh==e.floor,"fixed floor collision "+root.name);
                foreach(var lod in root.GetComponent<LODGroup>().GetLODs())Check(lod.renderers.Contains(floor.GetComponent<MeshRenderer>()),"floor present at visual LOD "+root.name);
            }
            var entry=catalog.entries.First(e=>e.floor);var target=roots.First(r=>r.GetComponent<MeshFilter>().sharedMesh==entry.frame);
            var original=entry.floor;var replacement=UnityEngine.Object.Instantiate(original);
            try{entry.floor=replacement;DoorModelCatalog.ConfigureScene(scene);Check(target.transform.Find("DoorInteriorFloor").GetComponent<MeshFilter>().sharedMesh==replacement,"running scene refreshes changed floor");}
            finally{entry.floor=original;DoorModelCatalog.ConfigureScene(scene);UnityEngine.Object.DestroyImmediate(replacement);}
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);if(active.IsValid())SceneManager.SetActiveScene(active);UnityEngine.Object.DestroyImmediate(material);
        }
        Directory.CreateDirectory("Library/DoorValidation");report.AppendLine("CHECKS="+checks+" FAILURES="+failures);
        File.WriteAllText("Library/DoorValidation/traversal-validation.txt",report.ToString());
        Debug.Log("Door traversal validation CHECKS="+checks+" FAILURES="+failures);
        if(failures>0)throw new Exception("Door traversal validation failures="+failures);
    }
    public static float Hit(Mesh mesh,Vector3 origin,Vector3 direction,bool wall=false)
    {
        if(!mesh)return 1000;if(!cache.TryGetValue(mesh,out var g)){g=new Geometry{v=mesh.vertices,t=mesh.triangles};cache.Add(mesh,g);}float nearest=1000;
        for(int i=0;i<g.t.Length;i+=3){var a=g.v[g.t[i]];var e1=g.v[g.t[i+1]]-a;var e2=g.v[g.t[i+2]]-a;var n=Vector3.Cross(e1,e2);
            if(wall&&(n.magnitude<.025f||Mathf.Abs(n.normalized.y)>.35f))continue;
            var p=Vector3.Cross(direction,e2);float det=Vector3.Dot(e1,p);if(Mathf.Abs(det)<.000001f)continue;
            var offset=origin-a;float u=Vector3.Dot(offset,p)/det;if(u<0||u>1)continue;var q=Vector3.Cross(offset,e1);float w=Vector3.Dot(direction,q)/det;if(w<0||w+u>1)continue;
            float d=Vector3.Dot(e2,q)/det;if(d>.001f&&d<nearest)nearest=d;
        }return nearest;
    }
}
