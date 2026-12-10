using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Builds fixed, closed floor slabs from enclosed wall sections at each doorway level.</summary>
public static class DoorInteriorFloorBuilder
{
    const float Cell = .12f;
    struct Segment { public Vector2 a, b; public Segment(Vector2 a, Vector2 b) { this.a=a; this.b=b; } }
    static Vector2 XZ(Vector3 v) => new Vector2(v.x,v.z);

    public static Mesh Build(Mesh frame, DoorModelCatalog.Leaf[] leaves)
    {
        var levels = new List<List<DoorModelCatalog.Leaf>>();
        foreach (var leaf in leaves)
        {
            var group=levels.Find(g=>Mathf.Abs(g[0].interactionBounds.min.y-leaf.interactionBounds.min.y)<.13f);
            if(group==null){group=new List<DoorModelCatalog.Leaf>();levels.Add(group);} group.Add(leaf);
        }
        var vertices=new List<Vector3>(); var uv=new List<Vector2>(); var triangles=new List<int>();
        var source=frame.vertices;var indices=frame.triangles;
        foreach(var level in levels)
        {
            float y=level[0].interactionBounds.min.y;
            // Opposite portcullises define the two ends of the same gate tunnel.
            // Its open ground section has no enclosing wall loop to flood-fill.
            for(int i=0;i<level.Count;i++)for(int j=i+1;j<level.Count;j++)
            {
                if(level[i].lift<=0||level[j].lift<=0)continue;
                var a=level[i].interactionBounds;var b=level[j].interactionBounds;
                bool ax=a.size.x>=a.size.z,bx=b.size.x>=b.size.z;if(ax!=bx)continue;
                var normal=ax?Vector3.forward:Vector3.right;var across=ax?Vector3.right:Vector3.forward;
                var delta=b.center-a.center;float length=Mathf.Abs(Vector3.Dot(delta,normal));
                if(Mathf.Abs(Vector3.Dot(delta,across))>.15f||length<1||length>15)continue;
                var start=a.center;var end=b.center;start.y=end.y=y-.008f;
                var dir=(end-start).normalized;start-=dir*.22f;end+=dir*.22f;
                float half=Mathf.Min(Mathf.Max(a.size.x,a.size.z),Mathf.Max(b.size.x,b.size.z))*.5f+.025f;
                int rows=Mathf.CeilToInt(length/1.2f);
                for(int row=0;row<rows;row++)
                {
                    var p=Vector3.Lerp(start,end,row/(float)rows);var q=Vector3.Lerp(start,end,(row+1f)/rows);
                    Slab(p-across*half,p+across*half,q+across*half,q-across*half,vertices,uv,triangles);
                }
            }
            var segments=new List<Segment>();
            // Combining three slices closes windows but retains the actual room outline.
            foreach(float height in new[]{.32f,.68f,1.12f})
            {
            var slice=new List<Segment>();
            for(int t=0;t<indices.Length;t+=3)
            {
                var a=source[indices[t]];var b=source[indices[t+1]];var c=source[indices[t+2]];
                var n=Vector3.Cross(b-a,c-a);
                if(n.magnitude<.025f || Mathf.Abs(n.normalized.y)>.35f)continue;
                var cuts=new List<Vector2>(3);float plane=y+height;
                Cut(a,b,plane,cuts);Cut(b,c,plane,cuts);Cut(c,a,plane,cuts);
                if(cuts.Count>=2 && (cuts[0]-cuts[1]).sqrMagnitude>.00001f)slice.Add(new Segment(cuts[0],cuts[1]));
            }
            // These wall modules have open corridor ends at the doorway level.
            // Ordinary enclosed houses/towers must retain their measured outline.
            bool openCorridor = frame.name.StartsWith("Composition_82_",StringComparison.Ordinal)
                || frame.name.StartsWith("Composition_83_",StringComparison.Ordinal)
                || frame.name.StartsWith("Composition_92_",StringComparison.Ordinal)
                || frame.name.StartsWith("Composition_95_",StringComparison.Ordinal)
                || frame.name.StartsWith("Composition_96_",StringComparison.Ordinal)
                || (frame.name.StartsWith("Composition_29_",StringComparison.Ordinal) && y < 15f);
            if(openCorridor) CloseSection(slice,true);
            segments.AddRange(slice);
            }
            // Close real door portals for region detection only; these lines never become walls.
            foreach(var leaf in level)
            {
                var b=leaf.interactionBounds;var across=b.size.x>=b.size.z?Vector3.right:Vector3.forward;
                float w=Mathf.Max(b.size.x,b.size.z)*.5f+.18f;
                segments.Add(new Segment(XZ(b.center-across*w),XZ(b.center+across*w)));
            }
            if(segments.Count==0)continue;
            // These two gate modules supply two sides of a rectangular landing;
            // adjoining castle modules supply the other sides in the assembled scene.
            if(frame.name.StartsWith("Composition_95_",StringComparison.Ordinal)
                || frame.name.StartsWith("Composition_96_",StringComparison.Ordinal))
            {
                Vector2 min=segments[0].a,max=min;
                foreach(var s in segments){min=Vector2.Min(min,Vector2.Min(s.a,s.b));max=Vector2.Max(max,Vector2.Max(s.a,s.b));}
                for(float x=min.x+.08f;x<max.x-.08f;x+=.6f)
                for(float z=min.y+.08f;z<max.y-.08f;z+=1.2f)
                    Slab(new Vector3(x,y-.008f,z),new Vector3(Mathf.Min(x+.62f,max.x-.08f),y-.008f,z),
                        new Vector3(Mathf.Min(x+.62f,max.x-.08f),y-.008f,Mathf.Min(z+1.22f,max.y-.08f)),
                        new Vector3(x,y-.008f,Mathf.Min(z+1.22f,max.y-.08f)),vertices,uv,triangles);
                continue;
            }
            var bounds=frame.bounds;float minX=bounds.min.x-1,minZ=bounds.min.z-1;
            int nx=Mathf.CeilToInt((bounds.size.x+2)/Cell),nz=Mathf.CeilToInt((bounds.size.z+2)/Cell);
            if((long)nx*nz>2000000){Debug.LogWarning("Floor section too large: "+frame.name);continue;}
            var labels=new int[nx*nz];
            foreach(var s in segments)
            {
                int steps=Mathf.CeilToInt(Vector2.Distance(s.a,s.b)/(Cell*.25f));
                for(int k=0;k<=steps;k++)
                {
                    var p=Vector2.Lerp(s.a,s.b,steps==0?0:k/(float)steps);
                    int x=Mathf.FloorToInt((p.x-minX)/Cell),z=Mathf.FloorToInt((p.y-minZ)/Cell);
                    if(x>=0&&x<nx&&z>=0&&z<nz)labels[z*nx+x]=-1;
                }
            }
            int id=0;var areas=new List<int>{0};var outside=new HashSet<int>();var queue=new Queue<int>();
            for(int seed=0;seed<labels.Length;seed++)
            {
                if(labels[seed]!=0)continue;id++;int area=0;labels[seed]=id;queue.Enqueue(seed);
                while(queue.Count>0)
                {
                    int p=queue.Dequeue(),x=p%nx,z=p/nx;area++;
                    if(x==0||z==0||x==nx-1||z==nz-1)outside.Add(id);
                    foreach(int q in new[]{x>0?p-1:-1,x<nx-1?p+1:-1,z>0?p-nx:-1,z<nz-1?p+nx:-1})
                        if(q>=0&&labels[q]==0){labels[q]=id;queue.Enqueue(q);}
                }
                areas.Add(area);
            }
            var selected=new HashSet<int>();
            foreach(var leaf in level)
            {
                var b=leaf.interactionBounds;var normal=b.size.x>=b.size.z?Vector3.forward:Vector3.right;
                bool found=false;
                foreach(int sign in new[]{-1,1})
                {
                bool sideFound=false;
                foreach(float inset in new[]{.3f,.5f,.8f,1.1f})
                {
                    var p=b.center+normal*(sign*inset);int x=Mathf.FloorToInt((p.x-minX)/Cell),z=Mathf.FloorToInt((p.z-minZ)/Cell);
                    if(x<0||x>=nx||z<0||z>=nz)continue;int region=labels[z*nx+x];
                    if(region>0&&!outside.Contains(region)&&areas[region]*Cell*Cell>.6f){selected.Add(region);found=true;sideFound=true;break;}
                }
                if(!sideFound)
                {
                    var probe=b.center+normal*(sign*1.3f);probe.y=y+.68f;
                    var across=b.size.x>=b.size.z?Vector3.right:Vector3.forward;
                    float left=Ray(frame,probe,-across,true),right=Ray(frame,probe,across,true);
                    if(left<20&&right<20&&left+right<30)
                        found|=PassageFloor(frame,b,y,vertices,uv,triangles,sign);
                }
                }
                if(!found)
                {
                    // Some castle passages have intentionally open ends. Trace each
                    // strip between its real side walls instead of flipping toward
                    // the outside or guessing one large rectangular landing.
                    found = leaf.lift <= 0f && PassageFloor(frame, b, y, vertices, uv, triangles);
                    // Composition_108 is a freestanding facade, attached to another
                    // building in the scene. Its single wall cannot define a room.
                    if(!found && !HasLanding(frame,b) && !frame.name.StartsWith("Composition_108_",StringComparison.Ordinal))
                        Debug.LogWarning("No bounded floor at "+frame.name+" "+b.center);
                }
                if(found)
                {
                    var across=b.size.x>=b.size.z?Vector3.right:Vector3.forward;
                    float half=Mathf.Max(b.size.x,b.size.z)*.5f+.025f;
                    var p=b.center;p.y=y-.008f;
                    Slab(p-across*half-normal*.2f,p+across*half-normal*.2f,p+across*half+normal*.2f,p-across*half+normal*.2f,vertices,uv,triangles);
                }
            }
            var emitted=new bool[labels.Length];
            for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)
            {
                if(emitted[z*nx+x]||!selected.Contains(labels[z*nx+x]))continue;
                int start=x,region=labels[z*nx+x];
                while(x+1<nx&&x-start<9&&!emitted[z*nx+x+1]&&labels[z*nx+x+1]==region)x++;
                int rows=1;
                while(rows<10&&z+rows<nz)
                {
                    bool available=true;
                    for(int column=start;column<=x;column++)
                        if(emitted[(z+rows)*nx+column]||labels[(z+rows)*nx+column]!=region){available=false;break;}
                    if(!available)break;rows++;
                }
                for(int row=0;row<rows;row++)for(int column=start;column<=x;column++)emitted[(z+row)*nx+column]=true;
                float x0=minX+start*Cell-.022f,x1=minX+(x+1)*Cell+.022f,z0=minZ+z*Cell-.022f,z1=minZ+(z+rows)*Cell+.022f;
                Slab(new Vector3(x0,y-.008f,z0),new Vector3(x1,y-.008f,z0),new Vector3(x1,y-.008f,z1),new Vector3(x0,y-.008f,z1),vertices,uv,triangles);
            }
        }
        if(vertices.Count==0)return null;
        var mesh=new Mesh{name=frame.name.Replace("_DoorFrame","_InteriorFloor"),indexFormat=IndexFormat.UInt32};
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=frame.subMeshCount;
        mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
    }
    static void Cut(Vector3 a,Vector3 b,float y,List<Vector2> cuts)
    {
        if((a.y<y)==(b.y<y)||Mathf.Abs(a.y-b.y)<.00001f)return;
        cuts.Add(XZ(Vector3.Lerp(a,b,(y-a.y)/(b.y-a.y))));
    }
    static void CloseSection(List<Segment> slice,bool castle)
    {
        // Weld triangle-slice endpoints, then cap open windows and the ends of
        // parallel castle corridors. Caps classify floor regions only.
        var counts=new Dictionary<Vector2Int,int>();
        var points=new Dictionary<Vector2Int,Vector2>();var tangents=new Dictionary<Vector2Int,Vector2>();
        foreach(var s in slice)foreach(var p in new[]{s.a,s.b})
        {
            var key=Vector2Int.RoundToInt(p*100);
            counts.TryGetValue(key,out int count);counts[key]=count+1;points[key]=p;
            tangents[key]=(s.b-s.a).normalized;
        }
        var ends=new List<Vector2Int>();foreach(var pair in counts)if(pair.Value==1)ends.Add(pair.Key);
        var used=new HashSet<Vector2Int>();
        foreach(float limit in castle?new[]{1.4f,20f}:new[]{1.4f})
        {
            var candidates=new List<Tuple<float,Vector2Int,Vector2Int>>();
            for(int i=0;i<ends.Count;i++)for(int j=i+1;j<ends.Count;j++)
            {
                var a=ends[i];var b=ends[j];if(used.Contains(a)||used.Contains(b))continue;
                var delta=points[b]-points[a];float d=delta.magnitude;if(d>limit||d<.01f)continue;
                if(limit>2&&(Mathf.Abs(Vector2.Dot(tangents[a],tangents[b]))<.98f||Mathf.Abs(Vector2.Dot(tangents[a],delta/d))>.2f))continue;
                candidates.Add(Tuple.Create(d,a,b));
            }
            candidates.Sort((a,b)=>a.Item1.CompareTo(b.Item1));
            foreach(var pair in candidates)
            {
                if(used.Contains(pair.Item2)||used.Contains(pair.Item3))continue;
                slice.Add(new Segment(points[pair.Item2],points[pair.Item3]));used.Add(pair.Item2);used.Add(pair.Item3);
            }
        }
    }
    static bool HasLanding(Mesh mesh, Bounds b)
    {
        var normal=b.size.x>=b.size.z?Vector3.forward:Vector3.right;
        foreach(int sign in new[]{-1,1})
        {
            var p=b.center+normal*(sign*.5f);p.y=b.min.y+.18f;
            if(Ray(mesh,p,Vector3.down,false)<.35f)return true;
        }
        return false;
    }
    static bool PassageFloor(Mesh mesh,Bounds b,float y,List<Vector3> v,List<Vector2> uv,List<int> t,int onlySign=0)
    {
        var normal=b.size.x>=b.size.z?Vector3.forward:Vector3.right;
        var across=b.size.x>=b.size.z?Vector3.right:Vector3.forward;
        bool built=false;
        foreach(int sign in new[]{-1,1})
        {
            if(onlySign!=0&&onlySign!=sign)continue;
            var start=b.center;start.y=y+.68f;
            float end=Mathf.Min(20,Ray(mesh,start+normal*(sign*.2f),normal*sign,true)+.2f);
            bool entered=false;
            for(float depth=.26f;depth<end;depth+=Cell)
            {
                var p=start+normal*(sign*depth);
                float left=Ray(mesh,p,-across,true),right=Ray(mesh,p,across,true);
                if(left>20||right>20||left+right>30||left+right<.75f)
                {if(entered||depth>1)break;continue;}
                entered=true;built=true;p.y=y-.008f;
                float half=Mathf.Min(Cell*.5f,end-depth);
                Slab(p-across*(left+.02f)-normal*(half+.022f),p+across*(right+.02f)-normal*(half+.022f),
                    p+across*(right+.02f)+normal*(half+.022f),p-across*(left+.02f)+normal*(half+.022f),v,uv,t);
            }
        }
        return built;
    }
    static float Ray(Mesh mesh,Vector3 origin,Vector3 direction,bool wall)
    {
        float result=1000;var v=mesh.vertices;var t=mesh.triangles;
        for(int i=0;i<t.Length;i+=3)
        {
            var a=v[t[i]];var e1=v[t[i+1]]-a;var e2=v[t[i+2]]-a;var n=Vector3.Cross(e1,e2);
            if(wall&&(n.magnitude<.025f||Mathf.Abs(n.normalized.y)>.35f))continue;
            var p=Vector3.Cross(direction,e2);float det=Vector3.Dot(e1,p);if(Mathf.Abs(det)<.000001f)continue;
            var off=origin-a;float u=Vector3.Dot(off,p)/det;if(u<0||u>1)continue;
            var q=Vector3.Cross(off,e1);float w=Vector3.Dot(direction,q)/det;if(w<0||u+w>1)continue;
            float d=Vector3.Dot(e2,q)/det;if(d>.04f&&d<result)result=d;
        }
        return result;
    }
    static void Slab(Vector3 a,Vector3 b,Vector3 c,Vector3 d,List<Vector3> v,List<Vector2> uv,List<int> t)
    {
        if(Vector3.Cross(b-a,c-a).y<0){var swap=b;b=d;d=swap;}
        Quad(a,b,c,d,v,uv,t);
        var down=Vector3.down*.12f;
        Quad(d+down,c+down,b+down,a+down,v,uv,t);
        // Perimeter faces also hide the floor edge when viewed from downstairs.
        Quad(a+down,b+down,b,a,v,uv,t);Quad(b+down,c+down,c,b,v,uv,t);
        Quad(c+down,d+down,d,c,v,uv,t);Quad(d+down,a+down,a,d,v,uv,t);
    }
    static void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,List<Vector3> v,List<Vector2> uv,List<int> t)
    {
        int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);
        uv.Add(new Vector2(.28f,.28f));uv.Add(new Vector2(.34f,.28f));uv.Add(new Vector2(.34f,.46f));uv.Add(new Vector2(.28f,.46f));
        t.Add(i);t.Add(i+1);t.Add(i+2);t.Add(i);t.Add(i+2);t.Add(i+3);
    }
}
