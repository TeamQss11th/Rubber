using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Rubber.EditorTools
{
    public static class MapSurfaceCleanup
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        const string Report="Docs/MapSurfaceCleanup";
        [Serializable] sealed class Outline { public Vector2[] points; }
        struct V
        {
            public Vector3 p,n;public float coast;
            public V(Vector3 p,Vector3 n,float coast){this.p=p;this.n=n;this.coast=coast;}
            public static V Lerp(V a,V b,float t)=>new V(Vector3.Lerp(a.p,b.p,t),Vector3.Lerp(a.n,b.n,t).normalized,Mathf.Lerp(a.coast,b.coast,t));
        }
        sealed class Cut { public Vector2[] p;public Rect bounds; }
        static string Hash(string path){using var hash=SHA256.Create();return Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path)));}
        static void Progress(string text){File.WriteAllText(Report+"/progress.txt",text);Debug.Log("MAP_SURFACE: "+text);}
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        static bool HasArea(List<V> polygon)
        {
            if(polygon.Count<3)return false;double area=0;
            for(int i=0,j=polygon.Count-1;i<polygon.Count;j=i++)area+=(double)polygon[j].p.x*polygon[i].p.z-(double)polygon[i].p.x*polygon[j].p.z;
            return Math.Abs(area)>2e-5;
        }
        static bool Visible(Renderer r)=>r&&r.enabled&&r.gameObject.activeInHierarchy;
        static float PoolDistance(Vector3 p)
        {
            var q=new Vector2(Mathf.Abs(p.x+7.5f)-7,Mathf.Abs(p.z-9)-9.5f);
            return Vector2.Max(q,Vector2.zero).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0);
        }
        static float FloorDistance(Vector3 p,Vector2[] outline)=>Mathf.Max(MapIslandOutline.SignedDistance(p,outline),-PoolDistance(p));
        static List<V> Clip(List<V> polygon,Func<V,float> signed)
        {
            var output=new List<V>();if(polygon.Count==0)return output;
            var a=polygon[polygon.Count-1];float da=signed(a);
            foreach(var b in polygon)
            {
                float db=signed(b);
                if((da>=0)!=(db>=0))output.Add(V.Lerp(a,b,da/(da-db)));
                if(db>=0)output.Add(b);a=b;da=db;
            }
            for(int i=output.Count-1;i>0;i--)
                if((new Vector2(output[i].p.x-output[i-1].p.x,output[i].p.z-output[i-1].p.z)).sqrMagnitude<1e-12f)output.RemoveAt(i);
            if(output.Count>1&&(new Vector2(output[0].p.x-output[output.Count-1].p.x,output[0].p.z-output[output.Count-1].p.z)).sqrMagnitude<1e-12f)output.RemoveAt(output.Count-1);
            return output;
        }
        static List<List<V>> Subtract(List<V> polygon,Vector2[] triangle)
        {
            // A cut triangle's bounding box can overlap without the triangles intersecting.
            // Avoid subdividing outside ground along the extended lines of unrelated cuts.
            var intersection=polygon;
            for(int side=0;side<3&&HasArea(intersection);side++)
            {
                var a=triangle[side];var edge=triangle[(side+1)%3]-a;
                intersection=Clip(intersection,v=>Cross(edge,new Vector2(v.p.x,v.p.z)-a));
            }
            if(!HasArea(intersection))return new List<List<V>>{polygon};
            var pieces=new List<List<V>>();var remaining=polygon;
            for(int side=0;side<3&&HasArea(remaining);side++)
            {
                var a=triangle[side];var edge=triangle[(side+1)%3]-a;
                float Inside(V v)=>Cross(edge,new Vector2(v.p.x,v.p.z)-a);
                var outside=Clip(remaining,v=>-Inside(v));if(HasArea(outside))pieces.Add(outside);
                remaining=Clip(remaining,Inside);
            }
            return pieces;
        }
        public static void ExtendAndJoinBeach()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying||Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode with no bake running.");
            const string backup="Docs/MapBeachJoin";Directory.CreateDirectory(backup);
            EditorSceneManager.SaveScene(scene,backup+"/before.unity",true);AssetDatabase.SaveAssets();
            const string outlinePath="Docs/MapBlackLine/outline.json";
            if(!File.Exists(backup+"/outline-before.json"))File.Copy(outlinePath,backup+"/outline-before.json");
            if(!File.Exists(backup+"/paving-before.asset.backup"))File.Copy(Folder+"/SketchPaving.asset",backup+"/paving-before.asset.backup");
            var outline=JsonUtility.FromJson<Outline>(File.ReadAllText(backup+"/outline-before.json"));
            var original=outline.points;var expanded=new Vector2[original.Length];
            for(int i=0;i<original.Length;i++)
            {
                var p=original[i];var previous=original[(i+original.Length-1)%original.Length];var next=original[(i+1)%original.Length];
                var tangent=(next-previous).normalized;var normal=new Vector2(-tangent.y,tangent.x);
                var sample=new Vector3(p.x+normal.x*.2f,0,p.y+normal.y*.2f);
                if(MapIslandOutline.SignedDistance(sample,original)<0)normal=-normal;
                float amount=2f*(1-Mathf.SmoothStep(0,1,MapIslandOutline.RockWeight(new Vector3(p.x,0,p.y))));
                expanded[i]=p+normal*amount;
            }
            outline.points=expanded;File.WriteAllText(outlinePath,JsonUtility.ToJson(outline,true));
            var old=scene.GetRootGameObjects().Single(g=>g.name=="Sketch traced paving");
            var position=old.transform.position;var rotation=old.transform.rotation;var scale=old.transform.localScale;
            Object.DestroyImmediate(old);MapSketchExact.BuildPaving(expanded);
            var paving=scene.GetRootGameObjects().Single(g=>g.name=="Sketch traced paving");
            paving.transform.SetPositionAndRotation(position,rotation);paving.transform.localScale=scale;
            var mesh=paving.GetComponent<MeshFilter>().sharedMesh;var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++){var world=paving.transform.TransformPoint(vertices[i]);world.y=1.45f;vertices[i]=paving.transform.InverseTransformPoint(world);}
            mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            paving.GetComponent<MeshCollider>().sharedMesh=null;paving.GetComponent<MeshCollider>().sharedMesh=mesh;
            Apply();
            ValidateJoin();
            File.WriteAllText(backup+"/result.txt","OK: sand-side paving extended 2m; paving level 1.45m; ground shares the same outline and boundary height; coastline retained.");
        }

        public static void ReduceFloorAndSoftenEnds()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying||Lightmapping.isRunning)throw new InvalidOperationException("Open map in Edit Mode.");
            const string report="Docs/MapReducedFloor";Directory.CreateDirectory(report);
            EditorSceneManager.SaveScene(scene,report+"/before.unity",true);AssetDatabase.SaveAssets();
            const string path="Docs/MapBlackLine/outline.json";
            if(!File.Exists(report+"/outline-before.json"))File.Copy(path,report+"/outline-before.json");
            if(!File.Exists(report+"/paving-before.asset.backup"))File.Copy(Folder+"/SketchPaving.asset",report+"/paving-before.asset.backup");
            var outline=JsonUtility.FromJson<Outline>(File.ReadAllText(report+"/outline-before.json"));
            var clean=outline.points.ToList();
            // The west end doubled back in Z, creating a hook and triangular rock slivers.
            int first=clean.FindIndex(v=>v.x<-45&&v.y>23&&v.y<49);
            int last=clean.FindLastIndex(v=>v.x<-45&&v.y>23&&v.y<49);
            if(first>=0&&last>first)
            {
                var a=clean[first-1];var b=clean[last+1];clean.RemoveRange(first,last-first+1);
                for(int k=1;k<=8;k++)clean.Insert(first+k-1,Vector2.Lerp(a,b,k/9f));
            }
            var points=clean.ToArray();var inset=new Vector2[points.Length];
            for(int i=0;i<points.Length;i++)
            {
                var a=points[(i+points.Length-1)%points.Length];var b=points[i];var c=points[(i+1)%points.Length];
                var tangent=(c-a).normalized;var outward=new Vector2(-tangent.y,tangent.x);
                if(MapIslandOutline.SignedDistance(new Vector3(b.x+outward.x*.1f,0,b.y+outward.y*.1f),points)<0)outward=-outward;
                float nearEnd=1-Mathf.SmoothStep(0,1,Mathf.Abs(b.y-(b.x<0?34.9f:46.7f))/12);
                // Extra inset and local smoothing remove the projecting corners at the beach ends.
                inset[i]=Vector2.Lerp(b,(a+c)*.5f,.55f*nearEnd)-outward*(1.5f+1.5f*nearEnd);
            }
            outline.points=inset;File.WriteAllText(path,JsonUtility.ToJson(outline,true));
            var old=scene.GetRootGameObjects().Single(g=>g.name=="Sketch traced paving");var pos=old.transform.position;var rot=old.transform.rotation;var scale=old.transform.localScale;
            Object.DestroyImmediate(old);MapSketchExact.BuildPaving(inset);
            var go=GameObject.Find("Sketch traced paving");go.transform.SetPositionAndRotation(pos,rot);go.transform.localScale=scale;
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++){var world=go.transform.TransformPoint(vertices[i]);world.y=1.45f;vertices[i]=go.transform.InverseTransformPoint(world);}
            mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            go.GetComponent<MeshCollider>().sharedMesh=null;go.GetComponent<MeshCollider>().sharedMesh=mesh;
            Apply();ValidateJoin();
            File.WriteAllText(report+"/result.txt","PASS: floor inset 1.5m, up to 3m at projecting end corners; floor level retained; rounded beach ends with continuous slope.");
        }

        public static void ValidateJoin()
        {
            var outline=JsonUtility.FromJson<Outline>(File.ReadAllText("Docs/MapBlackLine/outline.json")).points;
            var paving=GameObject.Find("Sketch traced paving");
            float tileError=paving.GetComponent<MeshFilter>().sharedMesh.vertices.Max(v=>Mathf.Abs(paving.transform.TransformPoint(v).y-1.45f));
            var ground=GameObject.Find("Unified island ground");int samples=0;float gap=0;
            foreach(var local in ground.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                var p=ground.transform.TransformPoint(local);
                if(Mathf.Abs(MapIslandOutline.SignedDistance(p,outline))>.002f||PoolDistance(p)<1)continue;
                samples++;gap=Mathf.Max(gap,Mathf.Abs(p.y-1.45f));
            }
            if(samples<100||gap>.002f||tileError>.002f)throw new InvalidOperationException($"Beach join failed: samples={samples}, gap={gap}, tile error={tileError}");
            File.WriteAllText("Docs/MapBeachJoin/validation.txt",$"PASS: {samples} ground boundary vertices; maximum height mismatch={gap:F6}m; tile height error={tileError:F6}m; ground MeshCollider enabled={ground.GetComponent<MeshCollider>().enabled}.");
        }

        public static void RunAfterRestart()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Test/map.unity");
            EditorApplication.delayCall+=Apply;
        }
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying||Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode with no bake running.");
            Directory.CreateDirectory(Report);EditorSceneManager.SaveScene(scene,Report+"/before.unity",true);AssetDatabase.SaveAssets();
            var paths=new[]{Folder+"/IslandTerrain.asset",Folder+"/CoastDistance.asset"};var hashes=paths.Select(Hash).ToArray();
            var outline=JsonUtility.FromJson<Outline>(File.ReadAllText("Docs/MapBlackLine/outline.json")).points;
            var terrain=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true)).Single(t=>t.name=="Terrain"&&t.gameObject.activeInHierarchy);
            var paving=scene.GetRootGameObjects().Single(g=>g.name=="Sketch traced paving");
            var tileCollider=paving.GetComponent<MeshCollider>();var underlay=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Ground retained below tile edge");
            Physics.SyncTransforms();int overlaps=0;float closest=float.MaxValue;
            if(underlay&&underlay.GetComponent<MeshCollider>()&&Visible(underlay.GetComponent<Renderer>()))
            {
                var collider=underlay.GetComponent<MeshCollider>();
                for(int z=-65;z<=95;z+=5)for(int x=-60;x<=60;x+=5)
                {
                    var ray=new Ray(new Vector3(x,30,z),Vector3.down);
                    if(!tileCollider.Raycast(ray,out var a,60)||!collider.Raycast(ray,out var b,60))continue;
                    float gap=Mathf.Abs(a.point.y-b.point.y);if(gap<.05f){overlaps++;closest=Mathf.Min(closest,gap);}
                }
            }
            var audit=$"Near-coplanar tile/underlay samples={overlaps}; minimum separation={closest:F5}m\n";
            var allRenderers=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            foreach(var r in allRenderers.Where(Visible))
                if(r.name.Contains("Ocean")||r.name.Contains("ground")||r.name.Contains("paving"))audit+=$"Before: {r.name}; position={r.transform.position}; bounds={r.bounds}\n";
            File.WriteAllText(Report+"/audit-before.txt",audit);
            // Keep the original visible surfaces until all replacement geometry has been computed.
            Progress("Computing replacement ground before changing existing renderers");
            int generated=BuildGround(scene,terrain,outline);
            Progress("Removing stacked ground renderers and exact duplicate water/tile renderers");
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root.name=="Ground retained below tile edge")
                {foreach(var r in root.GetComponentsInChildren<Renderer>(true))r.enabled=false;foreach(var c in root.GetComponentsInChildren<Collider>(true))c.enabled=false;}
                if(root.name=="Raised island - ground surface"||root.name=="Raised island - rock edge")
                    foreach(var r in root.GetComponentsInChildren<Renderer>(true))r.enabled=false;
            }
            foreach(var t in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true)))
                if(t.terrainData==terrain.terrainData&&Vector3.Distance(t.transform.position,terrain.transform.position)<.01f)t.drawHeightmap=false;
            var ocean=scene.GetRootGameObjects().Single(g=>g.name=="Island Ocean");int duplicates=0;
            foreach(var r in allRenderers.Where(Visible))
            {
                bool duplicateOcean=r.gameObject!=ocean&&r.bounds.size.x>500&&r.sharedMaterials.Any(m=>m&&m.shader.name=="Rubber/Island Ocean");
                bool duplicateTile=r.gameObject!=paving&&r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh==paving.GetComponent<MeshFilter>().sharedMesh&&Vector3.Distance(r.transform.position,paving.transform.position)<.005f;
                if(r.name.StartsWith("Floor2x2",StringComparison.OrdinalIgnoreCase))
                {
                    var ray=new Ray(new Vector3(r.bounds.center.x,30,r.bounds.center.z),Vector3.down);
                    if(tileCollider.Raycast(ray,out var floorHit,60)&&Mathf.Abs(r.bounds.max.y-floorHit.point.y)<.04f)duplicateTile=true;
                }
                if(!duplicateOcean&&!duplicateTile)continue;r.enabled=false;duplicates++;foreach(var c in r.GetComponents<Collider>())c.enabled=false;
            }
            Physics.SyncTransforms();
            if(!tileCollider.Raycast(new Ray(new Vector3(0,20,60),Vector3.down),out _,40))throw new InvalidOperationException("Paving collider missing.");
            if(Visible(underlay?underlay.GetComponent<Renderer>():null))throw new InvalidOperationException("Old overlapping underlay still visible.");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            for(int i=0;i<paths.Length;i++)if(Hash(paths[i])!=hashes[i])throw new InvalidOperationException("Heightfield or shoreline changed.");
            string result=$"OK: {overlaps} near-coplanar samples found (min {closest:F5}m); old overlapping ground/underlay/rock renderers disabled; duplicate renderers disabled={duplicates}; unified ground triangles={generated}; ground is cut to exclude tile faces and retains pool opening; terrain/coast SHA256 unchanged.\n";
            File.WriteAllText(Report+"/result.txt",result);
            Progress("Saved; rendering both beach sides and nearby camera positions");
            MapRaisedIsland.Preview();MapSketchExact.CapturePlan();CaptureSides();Progress("COMPLETE");
        }

        // Beach ends at the two marked bends: west (-54,35), east (57,47).
        static float BeachEnd(Vector3 p)=>p.x<0?34.9f-p.z:46.7f-p.z;
        static float RoundedBeachEnd(Vector3 p,Vector2[] outline)
        {
            float d=Mathf.Max(0,FloorDistance(p,outline));
            float width=Mathf.Max(1,d-MapIslandOutline.CoastDistance(p));
            float cross=Mathf.Clamp01(d/width);
            // Sand reaches the marked upper corner and wraps around the lower rock face.
            return BeachEnd(p)+9*(1-Mathf.Exp(-4*cross));
        }

        public static void FinishStraightCliffs()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var outline=JsonUtility.FromJson<Outline>(File.ReadAllText("Docs/MapBlackLine/outline.json")).points;
            BuildStraightEndCliffs(scene,outline);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();CaptureSides();
        }
        internal static Vector3[] RockProfile(Vector2 q,Vector2 inner)
        {
            Vector3 At(Vector2 p,float y) => new Vector3(p.x,y,p.y);
            float noise=Mathf.PerlinNoise(q.x*.24f+91,q.y*.24f+47);
            float detail=Mathf.PerlinNoise(q.x*.57f+12,q.y*.57f+73);
            noise=Mathf.Clamp01((noise-.35f)*3.4f);detail=Mathf.Clamp01((detail-.35f)*3.4f);
            float chip=Mathf.Clamp01((Mathf.PerlinNoise(q.x*.93f+33,q.y*.93f+19)-.32f)*2.8f);
            float width=Vector2.Distance(q,inner);
            Vector2 Carve(float amount)=>Vector2.MoveTowards(q,inner,Mathf.Min(amount,width*.80f));
            return new[]{
                At(Carve(.45f+noise*1.95f+chip*.85f),1.46f),
                At(Carve(.05f+detail*1.12f+chip*.32f),.25f+noise*.72f+chip*.22f),
                At(Carve(.05f+noise*1.30f+(1-chip)*.38f),-.68f+detail*.65f+chip*.22f),
                At(Carve(.08f+detail*.25f),-1.2f)
            };
        }


        internal static void MatchWestCliff()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/_Project/Scenes/Test/map.unity" || Application.isPlaying)
                throw new InvalidOperationException("Open the map in Edit Mode.");
            var coast = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/CoastDistance.asset");
            var owner = GameObject.Find("West coastal rock outcrop");
            var mesh = owner.GetComponent<MeshFilter>().sharedMesh;
            var outline = JsonUtility.FromJson<Outline>(File.ReadAllText("Docs/MapBlackLine/outline.json")).points;
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            var center = new Vector2(0, 12);
            Vector2 Shore(float angle)
            {
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float lo = 0, hi = 175;
                for (int k = 0; k < 20; k++)
                {
                    float mid = (lo + hi) * .5f;
                    var q = center + direction * mid;
                    if (coast.GetPixelBilinear((q.x + 100) / 200, (q.y + 135) / 260).r < 0) lo = mid;
                    else hi = mid;
                }
                return center + direction * lo;
            }
            var path = new List<Vector2>();
            for (int step = 0; step <= 1000; step++)
            {
                var q = Shore(Mathf.Lerp(155, 268, step / 1000f) * Mathf.Deg2Rad);
                if (q.y > 35.15f) continue;
                if (path.Count == 0 || Vector2.Distance(path[path.Count-1], q) >= 1.65f || step == 1000)
                    path.Add(q);
            }
            Vector3[] previous = null;
            for (int i = 0; i < path.Count; i++)
            {
                var q = path[i];
                var tangent = (path[Math.Min(i+1,path.Count-1)] - path[Math.Max(0,i-1)]).normalized;
                var inland = new Vector2(-tangent.y,tangent.x);
                float width = Mathf.Clamp(MapIslandOutline.SignedDistance(new Vector3(q.x,0,q.y),outline)-.15f,.35f,7f);
                var inner = q + inland * width;
                var section = RockProfile(q,inner).ToList();
                const float deckHeight = 1.45f;
                const float top = deckHeight;
                var lip = section[0];
                lip.y = top;
                section[0] = lip;
                // Extend slightly under the shelf at matching height to cover the mesh seam.
                var inlandEdge=inner+inland*.7f;
                section.Insert(0,new Vector3(inlandEdge.x,top,inlandEdge.y));
                // Round the exposed corner above the sand, keeping the inland deck level.
                float tipDistance = Vector2.Distance(q,path[path.Count-1]);
                float rounding = 1f - Mathf.SmoothStep(0f,1f,Mathf.Clamp01(tipDistance/3.8f));
                for (int k=1;k<section.Count;k++)
                {
                    var v=section[k];
                    float crest = Mathf.InverseLerp(-.6f,deckHeight,v.y);
                    float cut = rounding * crest;
                    v.x -= tangent.x * .9f * cut;
                    v.z -= tangent.y * .9f * cut;
                    v.y -= .45f * cut;
                    section[k]=v;
                }
                var current=section.ToArray();
                if (previous != null)
                    for (int k=0; k+1<current.Length;k++)
                    {
                        int first=vertices.Count;
                        vertices.AddRange(new[]{previous[k],current[k],current[k+1],previous[k+1]});
                        indices.AddRange(new[]{first,first+2,first+1,first,first+3,first+2});
                    }
                previous=current;
            }
            // Each face has its own four vertices, as on the existing northern cliff.
            if (vertices.Count < 100) throw new InvalidOperationException("Incomplete cliff contour.");
            // Orient each quad towards the sky (cap) or away from the island (wall).
            for (int i=0;i<indices.Count;i+=6)
            {
                var a=vertices[indices[i]]; var b=vertices[indices[i+1]]; var c=vertices[indices[i+2]];
                var normal=Vector3.Cross(b-a,c-a);
                var expected = i%24==0 ? Vector3.up : new Vector3(a.x-center.x,0,a.z-center.y);
                if(Vector3.Dot(normal,expected)>=0) continue;
                for(int j=i;j<i+6;j+=3) (indices[j+1],indices[j+2])=(indices[j+2],indices[j+1]);
            }
            // Close the last section down to the beach instead of tapering a rock strip along it.
            int endStart = vertices.Count;
            vertices.AddRange(previous);
            var basePoint = previous[previous.Length-1];
            vertices.Add(new Vector3(previous[0].x,basePoint.y,previous[0].z));
            var endDirection = path[path.Count-1]-path[path.Count-2];
            var endNormal = new Vector3(endDirection.x,0,endDirection.y);
            for (int k=0;k<previous.Length-1;k++)
            {
                int a=endStart+previous.Length, b=endStart+k, c=b+1;
                if (Vector3.Dot(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]),endNormal)<0)
                    (b,c)=(c,b);
                indices.AddRange(new[]{a,b,c});
            }
            TrimBlockOverlap(vertices,indices);
            Directory.CreateDirectory("Temp/reference-coast-layout");
            string assetPath=AssetDatabase.GetAssetPath(mesh);
            File.Copy(assetPath,"Temp/reference-coast-layout/west-before-match.asset",true);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var collider=owner.GetComponent<MeshCollider>();
            collider.sharedMesh=null;
            collider.sharedMesh=mesh;
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            File.WriteAllText("Temp/reference-coast-layout/west-match.txt",$"{path.Count} shoreline sections, {indices.Count/3} triangles.");
        }

        static void TrimBlockOverlap(List<Vector3> vertices,List<int> indices)
        {
            var center = new Vector2(-51f,9f);
            var cuts = new List<(Rect bounds,Vector2[] triangle)>();
            void AddCut(Vector2 a,Vector2 b,Vector2 c)
            {
                if (Cross(b-a,c-a)<0) (b,c)=(c,b);
                var bounds=Rect.MinMaxRect(Mathf.Min(a.x,b.x,c.x),Mathf.Min(a.y,b.y,c.y),
                    Mathf.Max(a.x,b.x,c.x),Mathf.Max(a.y,b.y,c.y));
                cuts.Add((bounds,new[]{a,b,c}));
            }
            foreach (Transform tile in GameObject.Find("Individual floor tiles").transform)
            {
                var r=tile.GetComponent<Renderer>();
                if (!Visible(r)) continue;
                var p=tile.position;
                if (Vector2.Distance(new Vector2(p.x,p.z),center)>11f) continue;
                var a=new Vector2(p.x-1,p.z-1); var b=a+Vector2.right*2;
                var c=b+Vector2.up*2; var d=a+Vector2.up*2;
                AddCut(a,b,c); AddCut(a,c,d);
            }
            foreach (var name in new[]{"Sand filling removed tiles","Coast fill transitions","Unified island ground"})
            {
                var source=GameObject.Find(name).GetComponent<MeshFilter>();
                var pos=source.sharedMesh.vertices; var triangles=source.sharedMesh.triangles;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var a=pos[triangles[i]];var b=pos[triangles[i+1]];var c=pos[triangles[i+2]];
                    if(Mathf.Min(a.y,b.y,c.y)<1.449f || Mathf.Max(a.y,b.y,c.y)>1.451f) continue;
                    Vector2 XZ(Vector3 v)=>new Vector2(v.x,v.z);
                    if(Vector2.Distance(XZ((a+b+c)/3f),center)>11f) continue;
                    if(Mathf.Abs(Cross(XZ(b-a),XZ(c-a)))>.00001f) AddCut(XZ(a),XZ(b),XZ(c));
                }
            }
            var kept=new List<int>();
            for(int i=0;i<indices.Count;i+=3)
            {
                var ids=new[]{indices[i],indices[i+1],indices[i+2]};
                var pts=ids.Select(j=>vertices[j]).ToArray();
                if(pts.Any(p=>Mathf.Abs(p.y-1.45f)>.001f) ||
                    pts.All(p=>Vector2.Distance(new Vector2(p.x,p.z),center)>14f))
                { kept.AddRange(ids); continue; }
                var bounds=Rect.MinMaxRect(pts.Min(p=>p.x),pts.Min(p=>p.z),pts.Max(p=>p.x),pts.Max(p=>p.z));
                var pieces=new List<List<V>>{pts.Select(p=>new V(p,Vector3.up,0)).ToList()};
                foreach(var cut in cuts)
                    if(bounds.Overlaps(cut.bounds)) pieces=pieces.SelectMany(poly=>Subtract(poly,cut.triangle)).ToList();
                foreach(var poly in pieces)
                {
                    int first=vertices.Count;
                    vertices.AddRange(poly.Select(v=>v.p));
                    for(int j=1;j<poly.Count-1;j++) kept.AddRange(new[]{first,first+j,first+j+1});
                }
            }
            indices.Clear();indices.AddRange(kept);
        }

        static void BuildStraightEndCliffs(UnityEngine.SceneManagement.Scene scene,Vector2[] outline)
        {
            var vertices=new List<Vector3>();var indices=new List<int>();
            Vector2 NearestFloor(Vector2 p)
            {
                var crossings=new List<float>();
                for(int i=0;i<outline.Length;i++)
                {
                    var a=outline[i];var b=outline[(i+1)%outline.Length];
                    if((a.y>p.y)!=(b.y>p.y))crossings.Add(Mathf.Lerp(a.x,b.x,(p.y-a.y)/(b.y-a.y)));
                }
                if(crossings.Count>0)return new Vector2(p.x<0?crossings.Min():crossings.Max(),p.y);
                var best=outline[0];float distance=float.MaxValue;
                for(int i=0;i<outline.Length;i++)
                {
                    var start=outline[i];var edge=outline[(i+1)%outline.Length]-start;
                    var q=start+edge*Mathf.Clamp01(Vector2.Dot(p-start,edge)/edge.sqrMagnitude);
                    if((q-p).sqrMagnitude<distance){distance=(q-p).sqrMagnitude;best=q;}
                }
                return best;
            }
            Vector3 At(Vector2 p,float y)=>new Vector3(p.x,y,p.y);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d,d,c,b,a});
                indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3,n+4,n+5,n+6,n+4,n+6,n+7});
            }
            var controls=MapIslandOutline.GetShoreBoundary();
            var shore=controls.SelectMany((p,i)=>Enumerable.Range(0,Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(p,controls[(i+1)%controls.Length])/1.8f))).Select(k=>Vector2.Lerp(p,controls[(i+1)%controls.Length],k/(float)Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(p,controls[(i+1)%controls.Length])/1.8f))))).ToArray();int segments=0;
            
            for(int i=0;i<shore.Length;i++)
            {
                var a=shore[i];var b=shore[(i+1)%shore.Length];
                float da=BeachEnd(At(a,0)),db=BeachEnd(At(b,0));
                if(da>0&&db>0)continue;
                bool cutA=da>0,cutB=db>0;
                if(cutA)a=Vector2.Lerp(a,b,da/(da-db));
                else if(cutB)b=Vector2.Lerp(a,b,da/(da-db));
                var innerA=NearestFloor(a);var innerB=NearestFloor(b);
                var rockA=RockProfile(a,innerA);var rockB=RockProfile(b,innerB);
                // Different cuts at the shoulder, middle and foot create irregular planar facets.
                // Every cut moves inward; neither the beach nor the level paving is deformed.
                for(int band=0;band<3;band++)Quad(rockA[band],rockB[band],rockB[band+1],rockA[band+1]);
                Quad(At(innerA,1.46f),At(innerB,1.46f),rockB[0],rockA[0]);
                if(cutA)for(int band=0;band<3;band++)Quad(At(innerA,rockA[band].y),rockA[band],rockA[band+1],At(innerA,rockA[band+1].y));
                if(cutB)for(int band=0;band<3;band++)Quad(rockB[band],At(innerB,rockB[band].y),At(innerB,rockB[band+1].y),rockB[band+1]);
                segments++;
            }
            File.WriteAllText("Docs/MapContourCliffs/geometry.txt",$"Contour cliff segments={segments}; upper y=1.46, lower y=-1.2; follows original coast; no rectangular backing block.");
            string path=Folder+"/StraightBeachEndCliffs.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
            mesh.name="Vertical cliffs following island coast";mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Straight beach end cliffs");
            if(!go){go=new GameObject("Straight beach end cliffs");go.AddComponent<MeshFilter>();go.AddComponent<MeshRenderer>();go.AddComponent<MeshCollider>();}
            go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/CoastalRock.mat");go.GetComponent<MeshCollider>().sharedMesh=null;go.GetComponent<MeshCollider>().sharedMesh=mesh;
        }

        static int BuildGround(UnityEngine.SceneManagement.Scene scene,Terrain terrain,Vector2[] outline)
        {
            const float step=.8f,minX=-85,minZ=-125;const int columns=214,rows=294;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var data=terrain.terrainData;var origin=terrain.transform.position;
            var grid=new V[columns*rows];var floor=new float[grid.Length];
            for(int z=0;z<rows;z++)for(int x=0;x<columns;x++)
            {
                int i=z*columns+x;var p=new Vector3(minX+x*step,0,minZ+z*step);var local=p-origin;
                p.y=data.GetInterpolatedHeight(local.x/data.size.x,local.z/data.size.z)+origin.y+.025f;
                if(MapIslandOutline.RockWeight(p)>.15f&&MapIslandOutline.PavingDistance(p)>-.35f)
                    p.y=Mathf.Min(1.40f,p.y+Mathf.Sin(p.x*2.2f+p.z*1.1f)*.045f+Mathf.Sin(p.x*4.1f-p.z*2.7f)*.025f);
                float edgeDistance=FloorDistance(p,outline);
                // Meet the paving exactly; taper into the unchanged terrain over a short apron.
                if(PoolDistance(p)>1) p.y=Mathf.Lerp(1.45f,p.y,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.2f,3.2f,edgeDistance)));
                float coast=MapIslandOutline.CoastDistance(p);
                if(PoolDistance(p)>1)
                {
                    float width=Mathf.Max(.5f,edgeDistance-coast);
                    float t=Mathf.Clamp01(Mathf.Max(0,edgeDistance-1.2f)/Mathf.Max(.5f,width-1.2f));
                    float eased=t-Mathf.Sin(2*Mathf.PI*t)*.035f;
                    float sandHeight=coast>0?-.75f-coast*.30f:Mathf.Lerp(1.45f,-.75f,eased);
                    sandHeight=Mathf.Lerp(1.45f,sandHeight,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.2f,1.8f,edgeDistance)));
                    float seam=RoundedBeachEnd(p,outline);
                    float straightFace=coast>0?-.75f-coast*.30f:Mathf.Lerp(1.45f,-.75f,t);
                    straightFace=Mathf.Lerp(1.45f,straightFace,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.2f,1.8f,edgeDistance)));
                    // The rock stays on a straight profile. Only sand receives the rounded accumulation.
                    float sandOnly=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,3,seam));
                    float pile=Mathf.Exp(-seam*seam/40f)*Mathf.Sin(Mathf.PI*t)*.22f*sandOnly;
                    float endProfile=Mathf.Min(1.45f,straightFace+pile);
                    float endZone=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,22,Mathf.Abs(BeachEnd(p))));
                    float beachBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-8,2,seam));
                    p.y=Mathf.Lerp(Mathf.Lerp(p.y,sandHeight,beachBlend),endProfile,endZone);
                }
                grid[i]=new V(p,Vector3.up,coast);floor[i]=edgeDistance;
            }
            Progress("Ground heights sampled; cutting tile boundary triangles");
            for(int z=0;z<rows;z++)for(int x=0;x<columns;x++)
            {
                int i=z*columns+x;int left=z*columns+Mathf.Max(0,x-1),right=z*columns+Mathf.Min(columns-1,x+1);
                int down=Mathf.Max(0,z-1)*columns+x,up=Mathf.Min(rows-1,z+1)*columns+x;
                grid[i].n=new Vector3(-(grid[right].p.y-grid[left].p.y)/(2*step),1,-(grid[up].p.y-grid[down].p.y)/(2*step)).normalized;
            }
            var cuts=MapSketchExact.Triangulate(outline).Select(p=>new Cut{p=p,bounds=Rect.MinMaxRect(p.Min(v=>v.x),p.Min(v=>v.y),p.Max(v=>v.x),p.Max(v=>v.y))}).ToArray();
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
            void EmitMaterial(List<V> polygon,int material)
            {
                if(!HasArea(polygon))return;var center=Vector3.zero;foreach(var v in polygon)center+=v.p;center/=polygon.Count;

                for(int j=1;j<polygon.Count-1;j++)
                {
                    var a=polygon[0];var b=polygon[j];var c=polygon[j+1];var normal=Vector3.Cross(b.p-a.p,c.p-a.p);
                    if(normal.sqrMagnitude<1e-10f)continue;
                    if(normal.y<0){var temp=b;b=c;c=temp;normal=-normal;}normal.Normalize();
                    int start=vertices.Count;
                    foreach(var v in new[]{a,b,c}){vertices.Add(v.p);uv.Add(new Vector2(v.p.x*.5f,v.p.z*.5f));normals.Add(material==2?normal:v.n);}
                    triangles[material].Add(start);triangles[material].Add(start+1);triangles[material].Add(start+2);
                }
            }
            void Emit(List<V> polygon)
            {
                // Suppress old ground protruding behind/outside the new coastal cliff.
                polygon=Clip(polygon,v=>Mathf.Max(BeachEnd(v.p),-v.coast-.02f));
                if(!HasArea(polygon))return;
                // Cut the material boundary itself, rather than assigning long triangles by their centre.
                float Sand(V v)
                {
                    float seam=RoundedBeachEnd(v.p,outline);
                    // No dark cap on the flat apron: rock belongs to the exposed side face.
                    float apron=1.5f-FloorDistance(v.p,outline);
                    float endBand=12-Mathf.Abs(BeachEnd(v.p));
                    return BeachEnd(v.p);
                }
                EmitMaterial(Clip(polygon,Sand),0);
                EmitMaterial(Clip(polygon,v=>-Sand(v)),2);
            }
            void Triangle(int ia,int ib,int ic)
            {
                if(grid[ia].coast>6&&grid[ib].coast>6&&grid[ic].coast>6)return;
                var original=Clip(new List<V>{grid[ia],grid[ib],grid[ic]},v=>6-v.coast);if(!HasArea(original))return;
                if(floor[ia]>step*1.5f&&floor[ib]>step*1.5f&&floor[ic]>step*1.5f){Emit(original);return;}
                if(floor[ia]<-step*1.5f&&floor[ib]<-step*1.5f&&floor[ic]<-step*1.5f)return;
                var pieces=new List<List<V>>{original};
                var bounds=Rect.MinMaxRect(original.Min(v=>v.p.x),original.Min(v=>v.p.z),original.Max(v=>v.p.x),original.Max(v=>v.p.z));
                foreach(var cut in cuts)
                {
                    if(!cut.bounds.Overlaps(bounds,true))continue;
                    var remaining=new List<List<V>>();foreach(var piece in pieces)remaining.AddRange(Subtract(piece,cut.p));pieces=remaining;
                    if(pieces.Count>64)throw new InvalidOperationException("Excessive fragments while cutting the tile boundary; original surfaces were retained.");
                    if(pieces.Count==0)break;
                }
                foreach(var piece in pieces)Emit(piece);
                // The rectangular pool is a hole in the tile polygon, so retain its recessed ground.
                if(bounds.xMax>=-14.5f&&bounds.xMin<=-.5f&&bounds.yMax>=-.5f&&bounds.yMin<=18.5f)
                {
                    var pool=Clip(Clip(Clip(Clip(original,v=>v.p.x+14.5f),v=>-.5f-v.p.x),v=>v.p.z+.5f),v=>18.5f-v.p.z);Emit(pool);
                }
            }
            for(int z=0;z<rows-1;z++)
            {
                for(int x=0;x<columns-1;x++){int i=z*columns+x;Triangle(i,i+columns,i+columns+1);Triangle(i,i+columns+1,i+1);}
                if(z%60==0)File.WriteAllText(Report+"/progress.txt",$"Cutting ground row {z}/{rows-1}");
                if(timer.Elapsed.TotalSeconds>120)throw new TimeoutException("Surface generation exceeded its time limit; original surfaces were retained.");
            }
            // Remove isolated stone chips created by clipping at the sand contact.
            var rockIndices=triangles[2];int rockCount=rockIndices.Count/3;
            var parent=Enumerable.Range(0,rockCount).ToArray();
            int Find(int k){while(parent[k]!=k){parent[k]=parent[parent[k]];k=parent[k];}return k;}
            var owners=new Dictionary<Vector2Int,int>();
            for(int i=0;i<rockCount;i++)for(int k=0;k<3;k++)
            {
                var v=vertices[rockIndices[i*3+k]];var key=new Vector2Int(Mathf.RoundToInt(v.x*1000),Mathf.RoundToInt(v.z*1000));
                if(owners.TryGetValue(key,out int other))parent[Find(i)]=Find(other);else owners[key]=i;
            }
            var areas=new Dictionary<int,float>();
            for(int i=0;i<rockCount;i++){int component=Find(i);float area=Vector3.Cross(vertices[rockIndices[i*3+1]]-vertices[rockIndices[i*3]],vertices[rockIndices[i*3+2]]-vertices[rockIndices[i*3]]).magnitude*.5f;areas[component]=areas.TryGetValue(component,out var sum)?sum+area:area;}
            var retainedRock=new List<int>();
            for(int i=0;i<rockCount;i++){var target=areas[Find(i)]<2?triangles[0]:retainedRock;for(int k=0;k<3;k++)target.Add(rockIndices[i*3+k]);}
            triangles[2]=retainedRock;
            string path=Folder+"/UnifiedIslandGround.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
            mesh.name="UnifiedIslandGround";mesh.indexFormat=IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.subMeshCount=3;
            for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Unified island ground");if(!go){go=new GameObject("Unified island ground");go.AddComponent<MeshFilter>();go.AddComponent<MeshRenderer>();}
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var groundCollider=go.GetComponent<MeshCollider>();if(!groundCollider)groundCollider=go.AddComponent<MeshCollider>();groundCollider.sharedMesh=null;groundCollider.sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>(Folder+"/RaisedSand.mat"),AssetDatabase.LoadAssetAtPath<Material>(Folder+"/BareIslandGround.mat"),AssetDatabase.LoadAssetAtPath<Material>(Folder+"/CoastalRock.mat")};
            BuildStraightEndCliffs(scene,outline);
            return triangles.Sum(t=>t.Count)/3;
        }
        public static void CaptureOnly()=>CaptureSides();
        static void CaptureSides()
        {
            var go=new GameObject("Surface motion check camera"){hideFlags=HideFlags.HideAndDontSave};var camera=go.AddComponent<Camera>();camera.fieldOfView=48;camera.farClipPlane=1800;
            var rt=new RenderTexture(1200,900,24);var previous=RenderTexture.active;
            try
            {
                camera.targetTexture=rt;
                void Capture(Vector3 eye,Vector3 look,string name)
                {
                    go.transform.position=eye;go.transform.LookAt(look);camera.Render();RenderTexture.active=rt;
                    var image=new Texture2D(1200,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,900),0,0);image.Apply();File.WriteAllBytes(Report+"/"+name+".png",image.EncodeToPNG());Object.DestroyImmediate(image);
                }
                Capture(new Vector3(-78,9,40),new Vector3(-55,0,32),"left");
                Capture(new Vector3(-76,9,42),new Vector3(-55,0,32),"left-moved");
                Capture(new Vector3(80,9,58),new Vector3(57,0,43),"right");
                Capture(new Vector3(82,9,56),new Vector3(57,0,43),"right-moved");
            }
            finally{camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
        }
    }
}
