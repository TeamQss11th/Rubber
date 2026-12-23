using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    internal static class FinduckBeachJoin
    {
        const string Folder="Assets/_Project/Art/MapIsland/";
        static float Side(Vector3 a,Vector3 b,Vector3 p)=>(b.z-a.z)*(p.x-a.x)-(b.x-a.x)*(p.z-a.z);
        static IEnumerable<Vector2Int> Cells(Vector3 a,Vector3 b,Vector3 c){
            var lo=Vector3.Min(a,Vector3.Min(b,c));
            var hi=Vector3.Max(a,Vector3.Max(b,c));
            for(int x=Mathf.FloorToInt(lo.x);x<=hi.x;x++)
                for(int z=Mathf.FloorToInt(lo.z);z<=hi.z;z++)yield return new Vector2Int(x,z);
        }
        struct Point {
            public Vector3 p,n;
            public Vector2 uv;
            public static Point Mix(Point a,Point b,float t)=>new Point{
                p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t).normalized,uv=Vector2.Lerp(a.uv,b.uv,t)};
        }
        // Split a convex face against the three half planes of a sand triangle.
        // Keep the outside pieces only. Original winding and texture coordinates survive.
        static void Subtract(List<Point> poly,Vector3[] clip,List<List<Point>> output){
            for(int k=0;k<3;k++){
                var a=clip[k];var b=clip[(k+1)%3];
                if(poly.All(v=>Side(a,b,v.p)<=0)){output.Add(poly);return;}
            }
            for(int k=0;k<3 && poly.Count>=3;k++){
                var a=clip[k];var b=clip[(k+1)%3];
                var inside=new List<Point>();var outside=new List<Point>();
                var last=poly.Last();float d=Side(a,b,last.p);
                foreach(var v in poly){
                    float e=Side(a,b,v.p);
                    if(d*e<0){
                        var cut=Point.Mix(last,v,d/(d-e));
                        inside.Add(cut);outside.Add(cut);
                    }
                    if(e>=0)inside.Add(v);
                    if(e<=0)outside.Add(v);
                    last=v;d=e;
                }
                if(outside.Count>=3)output.Add(outside);
                poly=inside;
            }
        }
        [MenuItem("Tools/Finduck/Join beach surfaces")]
        internal static void Join(){
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.path!="Assets/_Project/Scenes/Main/GameplayScene.unity")
                throw new InvalidOperationException("Open GameplayScene in Edit Mode.");
            MeshFilter Filter(string name)=>scene.GetRootGameObjects().Single(o=>o.name==name).GetComponent<MeshFilter>();
            var walk=Filter("Island terrain - lawns, rock and promenade");
            var upper=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"ReviewWalkSurface.asset");
            bool rebuildBeds=AssetDatabase.GetAssetPath(walk.sharedMesh)==Folder+"ShoreBedrock.asset";
            if(!upper || (!rebuildBeds && walk.sharedMesh!=upper && AssetDatabase.GetAssetPath(walk.sharedMesh)!=Folder+"JoinedReviewWalkSurface.asset"))
                throw new InvalidOperationException("Unexpected walk surface");
            var pos=upper.vertices;var normals=upper.normals;var ids=upper.GetTriangles(0).Concat(upper.GetTriangles(3)).ToArray();
            var grid=new Dictionary<Vector2Int,List<int>>();
            var triangles=new Dictionary<int,Vector3[]>();
            for(int i=0;i<ids.Length;i+=3){
                var a=pos[ids[i]];var b=pos[ids[i+1]];var c=pos[ids[i+2]];
                if(Side(a,b,c)<1e-8f)continue;
                triangles[i]=new[]{a,b,c};
                foreach(var cell in Cells(a,b,c)){
                    if(!grid.TryGetValue(cell,out var list))grid[cell]=list=new List<int>();
                    list.Add(i);
                }
            }
            var edges=new HashSet<(int,int)>();
            foreach(int i in triangles.Keys)for(int k=0;k<3;k++){
                int a=ids[i+k],b=ids[i+(k+1)%3];
                var edge=a<b?(a,b):(b,a);
                if(!edges.Add(edge))edges.Remove(edge);
            }
            var nearby=new Dictionary<Vector2Int,List<(int,int)>>();
            foreach(var edge in edges){
                var a=pos[edge.Item1];var b=pos[edge.Item2];
                var pad=new Vector3(1.5f,0,1.5f);
                foreach(var cell in Cells(Vector3.Min(a,b)-pad,Vector3.Max(a,b)+pad,a)){
                    if(!nearby.TryGetValue(cell,out var list))nearby[cell]=list=new List<(int,int)>();
                    list.Add(edge);
                }
            }
            Point JoinEdge(Point v){
                var key=new Vector2Int(Mathf.FloorToInt(v.p.x),Mathf.FloorToInt(v.p.z));
                if(!nearby.TryGetValue(key,out var list))return v;
                float best=1.3f,y=v.p.y;var normal=v.n;
                foreach(var (i,j) in list){
                    var d=pos[j]-pos[i];d.y=0;
                    float t=Mathf.Clamp01(Vector3.Dot(v.p-pos[i],d)/Mathf.Max(1e-12f,d.sqrMagnitude));
                    var at=Vector3.Lerp(pos[i],pos[j],t);
                    var delta=v.p-at;delta.y=0;
                    float dist=delta.magnitude;
                    if(dist>=best || Mathf.Abs(at.y-v.p.y)>(dist<.001f?1.4f:.38f))continue;
                    best=dist;y=at.y;normal=Vector3.Lerp(normals[i],normals[j],t);
                }
                float w=1-Mathf.SmoothStep(0,1,best/1.3f);
                if(best>.001f)w*=Mathf.SmoothStep(0,1,(v.p.y-.45f)/.5f);
                v.p.y=Mathf.Lerp(v.p.y,y,w);
                v.n=Vector3.Lerp(v.n,normal,w).normalized;
                return v;
            }
            void Trim(string name,string source){
                var filter=Filter(name);var collider=filter.GetComponent<MeshCollider>();
                var original=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+source+".asset");
                string path=Folder+"Joined"+source+".asset";
                var result=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!original || !collider || collider.sharedMesh!=filter.sharedMesh ||
                    (filter.sharedMesh!=original && filter.sharedMesh!=result))throw new InvalidOperationException(name);
                var p=original.vertices;var n=original.normals;var u=original.uv;if(u.Length!=p.Length)u=p.Select(v=>new Vector2(v.x,v.z)*.34f).ToArray();
                var indices=new List<int>();var vertices=new List<Vector3>();var ns=new List<Vector3>();var uv=new List<Vector2>();
                Point Read(int i)=>new Point{p=p[i],n=n[i],uv=u[i]};
                void Add(Point v){indices.Add(p.Length+vertices.Count);vertices.Add(v.p);ns.Add(v.n);uv.Add(v.uv);}
                var groups=new List<int>[original.subMeshCount];
                for(int sub=0;sub<groups.Length;sub++){
                    indices=new List<int>();
                    var faces=original.GetTriangles(sub);
                    for(int i=0;i<faces.Length;i+=3){
                        var a=Read(faces[i]);var b=Read(faces[i+1]);var c=Read(faces[i+2]);
                        var candidates=new HashSet<int>();
                        float facing=Side(a.p,b.p,c.p);
                        if(Mathf.Max(a.p.y,b.p.y,c.p.y)>-.1f && (facing>1e-8f || source=="SetbackPoolBed" || source=="DeletedTileSand" || source=="CoastFillTransitions"))
                            foreach(var key in Cells(a.p,b.p,c.p))
                                if(grid.TryGetValue(key,out var matches))candidates.UnionWith(matches);
                        if(facing<=1e-8f){
                            // Old tile skirts extend vertically through the new beach.
                            var center=(a.p+b.p+c.p)/3;
                            if(candidates.Any(id=>{
                                var t=triangles[id];
                                return Side(t[0],t[1],center)>=-1e-6f && Side(t[1],t[2],center)>=-1e-6f &&
                                    Side(t[2],t[0],center)>=-1e-6f;
                            }))continue;
                            indices.Add(faces[i]);indices.Add(faces[i+1]);indices.Add(faces[i+2]);continue;
                        }
                        if(candidates.Count==0 && sub==0 && Mathf.Min(a.p.y,b.p.y,c.p.y)>.05f){
                            Add(JoinEdge(a));Add(JoinEdge(b));Add(JoinEdge(c));continue;
                        }
                        if(candidates.Count==0){indices.Add(faces[i]);indices.Add(faces[i+1]);indices.Add(faces[i+2]);continue;}
                        var pieces=new List<List<Point>>{new List<Point>{a,b,c}};
                        foreach(int id in candidates){
                            var next=new List<List<Point>>();
                            foreach(var poly in pieces)Subtract(poly,triangles[id],next);
                            pieces=next;
                            if(pieces.Count==0)break;
                        }
                        foreach(var poly in pieces)for(int j=2;j<poly.Count;j++){
                            if(Side(poly[0].p,poly[j-1].p,poly[j].p)<1e-8f)continue;
                            Add(JoinEdge(poly[0]));Add(JoinEdge(poly[j-1]));Add(JoinEdge(poly[j]));
                        }
                    }
                    // Split both sides of T-junctions at identical positions. Fan from
                    // the centroid so no collinear boundary samples are discarded.
                    var buckets=new Dictionary<Vector2Int,HashSet<Vector3>>();
                    foreach(var v in vertices){
                        var key=new Vector2Int(Mathf.FloorToInt(v.x),Mathf.FloorToInt(v.z));
                        if(!nearby.ContainsKey(key))continue;
                        if(!buckets.TryGetValue(key,out var set))buckets[key]=set=new HashSet<Vector3>();
                        set.Add(v);
                    }
                    var old=indices;indices=new List<int>();
                    Point Get(int i)=>i<p.Length?Read(i):new Point{p=vertices[i-p.Length],n=ns[i-p.Length],uv=uv[i-p.Length]};
                    for(int i=0;i<old.Count;i+=3){
                        var ring=new List<int>();
                        for(int k=0;k<3;k++){
                            int ia=old[i+k],ib=old[i+(k+1)%3];
                            ring.Add(ia);
                            var a=Get(ia);var b=Get(ib);
                            var d=b.p-a.p;d.y=0;
                            if(d.sqrMagnitude<1e-8f)continue;
                            var cuts=new SortedDictionary<float,Vector3>();
                            foreach(var key in Cells(a.p,b.p,a.p)){
                                if(!buckets.TryGetValue(key,out var set))continue;
                                foreach(var v in set){
                                    float t=Vector3.Dot(v-a.p,d)/d.sqrMagnitude;
                                    if(t<=.00001f || t>=.99999f)continue;
                                    var diff=v-Vector3.Lerp(a.p,b.p,t);
                                    if(diff.x*diff.x+diff.z*diff.z<1e-10f && Mathf.Abs(diff.y)<.45f)cuts[t]=v;
                                }
                            }
                            foreach(var pair in cuts){
                                var pt=Point.Mix(a,b,pair.Key);pt.p=pair.Value;
                                ring.Add(p.Length+vertices.Count);vertices.Add(pt.p);ns.Add(pt.n);uv.Add(pt.uv);
                            }
                        }
                        if(ring.Count==3){indices.AddRange(ring);continue;}
                        var mid=Point.Mix(Point.Mix(Get(old[i]),Get(old[i+1]),.5f),Get(old[i+2]),1f/3);
                        int center=p.Length+vertices.Count;
                        vertices.Add(mid.p);ns.Add(mid.n);uv.Add(mid.uv);
                        for(int k=0;k<ring.Count;k++){
                            indices.Add(center);indices.Add(ring[k]);indices.Add(ring[(k+1)%ring.Count]);
                        }
                    }
                    groups[sub]=indices;
                }
                // Uncut side faces share the rim with the clipped top surface.
                for(int k=0;k<p.Length;k++){
                    if(p[k].y<=.45f)continue;
                    var joined=JoinEdge(Read(k));
                    p[k]=joined.p;
                }
                if(!result){result=new Mesh();AssetDatabase.CreateAsset(result,path);}
                else Undo.RegisterCompleteObjectUndo(result,"Join beach");
                result.Clear();result.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                result.vertices=p.Concat(vertices).ToArray();result.normals=n.Concat(ns).ToArray();result.uv=u.Concat(uv).ToArray();
                result.subMeshCount=original.subMeshCount;
                for(int j=0;j<groups.Length;j++)result.SetTriangles(groups[j],j);
                result.RecalculateBounds();result.RecalculateTangents();
                EditorUtility.SetDirty(result);AssetDatabase.SaveAssetIfDirty(result);
                Undo.RecordObjects(new UnityEngine.Object[]{filter,collider},"Join beach");
                filter.sharedMesh=result;collider.sharedMesh=null;collider.sharedMesh=result;
            }
            Trim("Unified island ground","SetbackPoolBed");
            Trim("Sand filling removed tiles","DeletedTileSand");
            Trim("Coast fill transitions","CoastFillTransitions");
            Trim("West coastal rock outcrop","ReferenceWestRockCoast");
            Trim("Straight beach end cliffs","StraightBeachEndCliffs");
            Trim("Coastal cliff joins","TerrainBaseCliffJoin");
            Physics.SyncTransforms();
            // Fit only exposed rock edges to the underlying beach shoulder.
            var ground=Filter("Unified island ground").GetComponent<MeshCollider>();
            var west=Filter("West coastal rock outcrop").GetComponent<MeshCollider>();
            var border=new Dictionary<(Vector3,Vector3),int>();
            for(int s=0;s<upper.subMeshCount;s++){
                var faces=upper.GetTriangles(s);
                for(int i=0;i<faces.Length;i+=3)for(int k=0;k<3;k++){
                    var a=pos[faces[i+k]];var b=pos[faces[i+(k+1)%3]];
                    if(!border.Remove((b,a)))border[(a,b)]=s;
                }
            }
            var fit=new Dictionary<Vector3,Vector3>();
            foreach(var edge in border){
                if(edge.Value!=1)continue;
                foreach(var v in new[]{edge.Key.Item1,edge.Key.Item2}){
                    if(v.z>=-60 || v.x<=-20 || v.x>=0)continue;
                    var ray=new Ray(v+Vector3.up*.1f,Vector3.down);
                    bool found=ground.Raycast(ray,out var hit,.18f);
                    if(west.Raycast(ray,out var rock,.18f) && (!found || rock.distance<hit.distance)){
                        hit=rock;
                        found=true;
                    }
                    if(found && hit.normal.y>.95f && Mathf.Abs(hit.point.y-v.y)<.075f)
                        fit[v]=new Vector3(v.x,hit.point.y,v.z);
                }
            }
            for(int i=0;i<pos.Length;i++)if(fit.TryGetValue(pos[i],out var adjusted))pos[i]=adjusted;
            string walkPath=Folder+"JoinedReviewWalkSurface.asset";
            var fitted=AssetDatabase.LoadAssetAtPath<Mesh>(walkPath);
            if(!fitted){fitted=UnityEngine.Object.Instantiate(upper);AssetDatabase.CreateAsset(fitted,walkPath);}
            else {Undo.RegisterCompleteObjectUndo(fitted,"Fit rock rim");EditorUtility.CopySerialized(upper,fitted);}
            fitted.name="JoinedReviewWalkSurface";
            fitted.vertices=pos;fitted.RecalculateBounds();
            EditorUtility.SetDirty(fitted);AssetDatabase.SaveAssetIfDirty(fitted);
            var surface=walk.GetComponent<MeshCollider>();
            Undo.RecordObjects(new UnityEngine.Object[]{walk,surface},"Fit rock rim");
            walk.sharedMesh=fitted;surface.sharedMesh=null;surface.sharedMesh=fitted;
            Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(scene);
            if(rebuildBeds)global::Rubber.EditorTools.ShoreLimestone.Build();
        }
    }
}
