using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Rubber.EditorTools
{
    public static class MapSketchExact
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        const string Report="Docs/MapSketchExact";
        struct Vertex { public Vector3 p; public Vector2 uv; public Vertex(Vector3 p,Vector2 uv){this.p=p;this.uv=uv;} }
        static void Progress(string text){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/progress.txt",text);Debug.Log("MAP_SKETCH: "+text);}

        public static void BuryStoneBand()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying)
                throw new InvalidOperationException("Open map in Edit Mode.");
            Directory.CreateDirectory(Report);
            EditorSceneManager.SaveScene(scene,Report+"/before-stone-cap.unity",true);
            File.Copy(Folder+"/SketchPaving.asset",Report+"/paving-before-stone-cap.asset.backup",true);
            Progress("Covering the stone band with walkable ground");
            foreach(var old in scene.GetRootGameObjects().Where(g=>g.name=="Sketch traced paving").ToArray())Object.DestroyImmediate(old);
            BuildPaving();BuildStoneBand(scene);Physics.SyncTransforms();
            var paving=GameObject.Find("Sketch traced paving").GetComponent<MeshCollider>();
            var sample=new Vector3((220-215)*.45f,20,25+(215-70)*.45f);
            if(!paving.Raycast(new Ray(sample,Vector3.down),out var hit,40)||Mathf.Abs(hit.point.y-3.25f)>.01f)
                throw new InvalidOperationException("Ground above the former stone band is missing.");
            var stone=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/RaisedRockEdge.asset");
            if(stone.bounds.max.y>=3.25f)throw new InvalidOperationException("Stone must remain below the ground.");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            MapRaisedIsland.Preview();CapturePlan();
            File.WriteAllText(Report+"/stone-cap-result.txt",$"OK: former stone band covered by ground at {hit.point.y:F2}m; stone top={stone.bounds.max.y:F2}m; stone only exposed on the island side; existing sand and sea unchanged.\n");
            Progress("STONE_CAP_COMPLETE");
        }

        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying||Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode with no light bake running.");
            Progress("Backing up current scene");
            EditorSceneManager.SaveScene(scene,Report+"/before.unity",true);
            File.Copy(Folder+"/IslandTerrain.asset",Report+"/terrain-before.asset.backup",true);
            var terrain=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true)).Single(t=>t.name=="Terrain"&&t.gameObject.activeInHierarchy);
            var data=terrain.terrainData;var origin=terrain.transform.position;int n=data.heightmapResolution;
            var heights=data.GetHeights(0,0,n,n);var original=(float[,])heights.Clone();
            Progress("Tracing terrain heights from the separate floor and shore contours");
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                var p=origin+new Vector3(x/(float)(n-1)*data.size.x,0,z/(float)(n-1)*data.size.z);
                float tile=MapIslandOutline.TileDistance(p),coast=MapIslandOutline.CoastDistance(p);
                bool preserve=(p.x>=-18&&p.x<=18&&p.z>=-1&&p.z<=31)||(p.x>=24&&p.x<=36&&p.z>=9&&p.z<=29);
                if(tile<=0&&preserve)continue;
                float y;
                if(tile<=0)y=3.225f;
                else if(MapIslandOutline.RockWeight(p)>.5f)y=Mathf.Lerp(3.225f,-4,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-1,1.2f,coast)));
                else
                {
                    float baseY=coast<=4?Mathf.Lerp(.025f,-1.325f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-4,4,coast)))
                        :Mathf.Lerp(-1.325f,-4,Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,11,coast)));
                    float progress=Mathf.Clamp01(tile/Mathf.Max(.1f,tile-coast));
                    y=baseY+3.2f*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(progress/.72f)));
                }
                heights[z,x]=(y-origin.y)/data.size.y;
            }
            data.SetHeights(0,0,heights);terrain.Flush();EditorUtility.SetDirty(data);
            Progress("Rebuilding paving with the traced edge, preserving the pool opening");
            foreach(var root in scene.GetRootGameObjects().Where(g=>g.name=="Northern tile extension"||g.name=="Sketch traced paving").ToArray())Object.DestroyImmediate(root);
            foreach(var r in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)))
                if(r.name.StartsWith("Floor2x2",StringComparison.OrdinalIgnoreCase)&&Mathf.Abs(r.bounds.max.y-3.25f)<.12f)r.gameObject.SetActive(false);
            var fringe=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Windblown sand over paving");if(fringe)fringe.SetActive(false);
            BuildPaving();
            Progress("Grounding existing beach props and vegetation");
            float OldHeight(Vector3 p)
            {
                float fx=Mathf.Clamp01((p.x-origin.x)/data.size.x)*(n-1),fz=Mathf.Clamp01((p.z-origin.z)/data.size.z)*(n-1);
                int x=Mathf.Min(n-2,Mathf.FloorToInt(fx)),z=Mathf.Min(n-2,Mathf.FloorToInt(fz));
                return origin.y+Mathf.Lerp(Mathf.Lerp(original[z,x],original[z,x+1],fx-x),Mathf.Lerp(original[z+1,x],original[z+1,x+1],fx-x),fz-z)*data.size.y;
            }
            var prefabs=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>())
                .Where(t=>t.gameObject.activeInHierarchy&&PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&(!t.parent||!PrefabUtility.IsPartOfPrefabInstance(t.parent.gameObject))).ToArray();
            foreach(var t in prefabs)
            {
                var rs=t.GetComponentsInChildren<Renderer>();if(rs.Length==0)continue;
                var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
                var p=b.center;var before=p;
                for(int i=0;i<8&&MapIslandOutline.CoastDistance(p)>-3;i++)
                {
                    float dx=MapIslandOutline.CoastDistance(p+Vector3.right*.2f)-MapIslandOutline.CoastDistance(p-Vector3.right*.2f);
                    float dz=MapIslandOutline.CoastDistance(p+Vector3.forward*.2f)-MapIslandOutline.CoastDistance(p-Vector3.forward*.2f);
                    p-=new Vector3(dx,0,dz).normalized*Mathf.Max(.5f,MapIslandOutline.CoastDistance(p)+3.2f);
                }
                var local=p-origin;float y=data.GetInterpolatedHeight(local.x/data.size.x,local.z/data.size.z)+origin.y;
                t.position+=new Vector3(p.x-before.x,y-OldHeight(before),p.z-before.z);
            }
            Progress("Building the sand surface and under-ground stone band");
            MapRaisedIsland.BuildGroundSurface(scene,terrain);
            BuildStoneBand(scene);
            Progress("Updating the ocean to the independently traced shoreline");
            MapShorelineFinish.BakeCoastMap();
            Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Progress("Saved; rendering plan and side checks");
            MapRaisedIsland.Preview();
            CapturePlan();
            File.WriteAllText(Report+"/result.txt","OK: traced original sketch with independent floor/shore splines; clipped paving follows floor curve; pool retained; stone kept below the floor; sea follows outer contour. Scene saved.\n");
            Progress("COMPLETE");
        }

        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        internal static List<Vector2[]> Triangulate(Vector2[] input)
        {
            var p=input.ToList();float area=0;for(int i=0;i<p.Count;i++)area+=Cross(p[i],p[(i+1)%p.Count]);if(area<0)p.Reverse();
            var result=new List<Vector2[]>();int safety=0;
            while(p.Count>3&&safety++<input.Length*input.Length)
            {
                bool found=false;
                for(int i=0;i<p.Count;i++)
                {
                    var a=p[(i+p.Count-1)%p.Count];var b=p[i];var c=p[(i+1)%p.Count];if(Cross(b-a,c-b)<=.00001f)continue;
                    bool contains=false;
                    for(int j=0;j<p.Count;j++)
                    {
                        if(j==i||j==(i+1)%p.Count||j==(i+p.Count-1)%p.Count)continue;var q=p[j];
                        if(Cross(b-a,q-a)>.00001f&&Cross(c-b,q-b)>.00001f&&Cross(a-c,q-c)>.00001f){contains=true;break;}
                    }
                    if(contains)continue;result.Add(new[]{a,b,c});p.RemoveAt(i);found=true;break;
                }
                if(!found)throw new InvalidOperationException("Could not triangulate the traced floor outline.");
            }
            if(p.Count==3)result.Add(p.ToArray());return result;
        }
        static List<Vertex> Clip(List<Vertex> input,Func<Vector3,float> signed)
        {
            var output=new List<Vertex>();if(input.Count==0)return output;
            var a=input[input.Count-1];float da=signed(a.p);
            foreach(var b in input)
            {
                float db=signed(b.p);
                if((da>=-.00001f)!=(db>=-.00001f))
                {float t=da/(da-db);output.Add(new Vertex(Vector3.Lerp(a.p,b.p,t),Vector2.Lerp(a.uv,b.uv,t)));}
                if(db>=-.00001f)output.Add(b);a=b;da=db;
            }
            return output;
        }
        internal static void BuildPaving(Vector2[] outline=null)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/floors/Floor2x2.prefab");var source=prefab.GetComponent<MeshFilter>().sharedMesh;
            using var read=Mesh.AcquireReadOnlyMeshData(source);var md=read[0];
            using var positions=new NativeArray<Vector3>(md.vertexCount,Allocator.Temp);using var uvs=new NativeArray<Vector2>(md.vertexCount,Allocator.Temp);
            md.GetVertices(positions);md.GetUVs(0,uvs);
            using var indices=new NativeArray<int>((int)source.GetIndexCount(0),Allocator.Temp);md.GetIndices(indices,0,true);
            var top=new List<int[]>();
            for(int i=0;i<indices.Length;i+=3)if(positions[indices[i]].y>source.bounds.max.y-.01f&&positions[indices[i+1]].y>source.bounds.max.y-.01f&&positions[indices[i+2]].y>source.bounds.max.y-.01f)
                top.Add(new[]{indices[i],indices[i+1],indices[i+2]});
            if(top.Count==0)throw new InvalidOperationException("Floor source has no top face.");
            var boundaryPoints=outline??MapIslandOutline.GetPavingBoundary();
            var boundary=Triangulate(boundaryPoints);var vertices=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
            void Emit(List<Vertex> polygon)
            {
                if(polygon.Count<3)return;int start=vertices.Count;
                foreach(var v in polygon){vertices.Add(v.p);uv.Add(v.uv);}
                for(int i=1;i<polygon.Count-1;i++)
                {
                    int b=start+i,c=start+i+1;
                    if(Vector3.Cross(vertices[b]-vertices[start],vertices[c]-vertices[start]).y<0){int swap=b;b=c;c=swap;}
                    tris.Add(start);tris.Add(b);tris.Add(c);
                }
            }
            void EmitOutsidePool(List<Vertex> polygon)
            {
                Emit(Clip(polygon,p=>-14.5f-p.x));Emit(Clip(polygon,p=>p.x+.5f));
                var band=Clip(Clip(polygon,p=>p.x+14.5f),p=>-.5f-p.x);
                Emit(Clip(band,p=>-.5f-p.z));Emit(Clip(band,p=>p.z-18.5f));
            }
            for(int z=-79;z<=103;z+=2)for(int x=-67;x<=65;x+=2)
            {
                float distance=MapIslandOutline.SignedDistance(new Vector3(x,0,z),boundaryPoints);if(distance>1.5f)continue;
                foreach(var face in top)
                {
                    var polygon=new List<Vertex>();foreach(int index in face)polygon.Add(new Vertex(positions[index]+new Vector3(x,3.25f-source.bounds.max.y,z),uvs[index]));
                    if(distance<-1.5f){EmitOutsidePool(polygon);continue;}
                    foreach(var triangle in boundary)
                    {
                        var clipped=polygon;
                        for(int side=0;side<3&&clipped.Count>0;side++)
                        {var a=triangle[side];var b=triangle[(side+1)%3];clipped=Clip(clipped,p=>Cross(b-a,new Vector2(p.x,p.z)-a));}
                        EmitOutsidePool(clipped);
                    }
                }
            }
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/SketchPaving.asset");if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Folder+"/SketchPaving.asset");}else mesh.Clear();
            mesh.name="SketchPaving";mesh.indexFormat=IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=new GameObject("Sketch traced paving");go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=prefab.GetComponent<MeshRenderer>().sharedMaterials;go.AddComponent<MeshCollider>().sharedMesh=mesh;
        }

        internal static void BuildStoneBand(UnityEngine.SceneManagement.Scene scene)
        {
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Raised island - rock edge");if(old)Object.DestroyImmediate(old);
            var boundary=MapIslandOutline.GetPavingBoundary();var vertices=new List<Vector3>();var triangles=new List<int>();
            void Tri(Vector3 a,Vector3 b,Vector3 c){int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);}
            Vector3[] Profile(int i)
            {
                var p=boundary[i];var inner=new Vector3(p.x,0,p.y);
                float dx=MapIslandOutline.PavingDistance(inner+Vector3.right*.2f)-MapIslandOutline.PavingDistance(inner-Vector3.right*.2f);
                float dz=MapIslandOutline.PavingDistance(inner+Vector3.forward*.2f)-MapIslandOutline.PavingDistance(inner-Vector3.forward*.2f);
                var outward=new Vector3(dx,0,dz).normalized;
                return new[]{inner-outward*.35f+Vector3.up*3.22f,inner+outward*.05f+Vector3.up*3.20f,inner+outward*.15f+Vector3.up*1.3f,inner+outward*.35f+Vector3.up*-1.15f};
            }
            for(int i=0;i<boundary.Length;i++)
            {
                int next=(i+1)%boundary.Length;var mid=(boundary[i]+boundary[next])*.5f;
                if(MapIslandOutline.RockWeight(new Vector3(mid.x,0,mid.y))<.15f)continue;var a=Profile(i);var b=Profile(next);
                // Traced floor is clockwise after image-to-world conversion.
                for(int band=0;band<3;band++){Tri(a[band],b[band+1],b[band]);Tri(a[band],a[band+1],b[band+1]);}
            }
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/RaisedRockEdge.asset");mesh.Clear();mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=new GameObject("Raised island - rock edge");go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/CoastalRock.mat");go.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        internal static void CapturePlan()
        {
            var go=new GameObject("Sketch plan preview"){hideFlags=HideFlags.HideAndDontSave};var camera=go.AddComponent<Camera>();
            go.transform.position=new Vector3(-4.05f,200,.7f);go.transform.rotation=Quaternion.Euler(90,0,0);camera.orthographic=true;camera.orthographicSize=121.05f;camera.farClipPlane=500;
            var rt=new RenderTexture(824,1076,24);var previous=RenderTexture.active;
            try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(824,1076,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,824,1076),0,0);image.Apply();File.WriteAllBytes(Report+"/plan.png",image.EncodeToPNG());Object.DestroyImmediate(image);}
            finally{camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
        }
    }
}
