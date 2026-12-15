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
    public static class MapTileEdgeRefinement
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        const string Report="Docs/MapTileEdgeRefinement";
        const float Inset=2;
        struct Vertex { public Vector3 p;public Vector2 uv;public Vertex(Vector3 p,Vector2 uv){this.p=p;this.uv=uv;} }
        static string Hash(string path){using var hash=SHA256.Create();return Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path)));}
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying||Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode with no light bake running.");
            Directory.CreateDirectory(Report);EditorSceneManager.SaveScene(scene,Report+"/before.unity",true);AssetDatabase.SaveAssets();
            string terrainHash=Hash(Folder+"/IslandTerrain.asset"),coastHash=Hash(Folder+"/CoastDistance.asset");
            File.WriteAllText(Report+"/progress.txt","Closing cliff ends and filling the beach transition");
            var terrain=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true)).Single(t=>t.name=="Terrain"&&t.gameObject.activeInHierarchy);
            MapRaisedIsland.BuildGroundSurface(scene,terrain);MapIslandSoftening.BuildRockFace(scene);
            File.WriteAllText(Report+"/progress.txt","Insetting the tile surface only; retaining walkable ground underneath");
            var go=scene.GetRootGameObjects().Single(g=>g.name=="Sketch traced paving");
            var source=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/SketchPaving.asset");
            var sourceVertices=source.vertices;var sourceUV=source.uv;var sourceTriangles=source.triangles;
            var transform=go.transform;var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            float oldArea=0,newArea=0;
            foreach(int start in Enumerable.Range(0,sourceTriangles.Length/3).Select(i=>i*3))
            {
                var input=new List<Vertex>();for(int k=0;k<3;k++){int index=sourceTriangles[start+k];input.Add(new Vertex(sourceVertices[index],sourceUV[index]));}
                oldArea+=Vector3.Cross(input[1].p-input[0].p,input[2].p-input[0].p).magnitude*.5f;
                var output=new List<Vertex>();var a=input[input.Count-1];
                float da=-MapIslandOutline.PavingDistance(transform.TransformPoint(a.p))-Inset;
                foreach(var b in input)
                {
                    float db=-MapIslandOutline.PavingDistance(transform.TransformPoint(b.p))-Inset;
                    if((da>=0)!=(db>=0)){float t=da/(da-db);output.Add(new Vertex(Vector3.Lerp(a.p,b.p,t),Vector2.Lerp(a.uv,b.uv,t)));}
                    if(db>=0)output.Add(b);a=b;da=db;
                }
                if(output.Count<3)continue;int first=vertices.Count;
                foreach(var v in output){vertices.Add(v.p);uv.Add(v.uv);}
                for(int k=1;k<output.Count-1;k++)
                {
                    triangles.Add(first);triangles.Add(first+k);triangles.Add(first+k+1);
                    newArea+=Vector3.Cross(output[k].p-output[0].p,output[k+1].p-output[0].p).magnitude*.5f;
                }
            }
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/InsetSketchPaving.asset");
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Folder+"/InsetSketchPaving.asset");}else mesh.Clear();
            mesh.name="InsetSketchPaving";mesh.indexFormat=IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshCollider>().sharedMesh=mesh;
            BuildUnderlyingGround(scene,source,transform);
            Physics.SyncTransforms();
            if(newArea>=oldArea)throw new InvalidOperationException("Tile area did not decrease.");
            var sample=new Vector3(2.25f,20,90.25f);
            if(!go.GetComponent<MeshCollider>().Raycast(new Ray(sample,Vector3.down),out var hit,40))throw new InvalidOperationException("Inner paving collider is missing.");
            var boundary=MapIslandOutline.GetPavingBoundary()[0];var p=new Vector3(boundary.x,0,boundary.y);
            float dx=MapIslandOutline.PavingDistance(p+Vector3.right*.2f)-MapIslandOutline.PavingDistance(p-Vector3.right*.2f);
            float dz=MapIslandOutline.PavingDistance(p+Vector3.forward*.2f)-MapIslandOutline.PavingDistance(p-Vector3.forward*.2f);
            var border=p-new Vector3(dx,0,dz).normalized*.6f+Vector3.up*20;
            if(go.GetComponent<MeshCollider>().Raycast(new Ray(border,Vector3.down),out _,40))throw new InvalidOperationException("Tiles still cover the removed perimeter strip.");
            var cap=scene.GetRootGameObjects().Single(g=>g.name=="Ground retained below tile edge").GetComponent<MeshCollider>();
            if(!cap.Raycast(new Ray(border,Vector3.down),out _,40))throw new InvalidOperationException("Ground was lost when shrinking tiles.");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            if(Hash(Folder+"/IslandTerrain.asset")!=terrainHash||Hash(Folder+"/CoastDistance.asset")!=coastHash)
                throw new InvalidOperationException("Terrain height or coastline unexpectedly changed.");
            File.WriteAllText(Report+"/result.txt",$"OK: cliff ends capped; beach transition ground filled; tiles inset {Inset:F1}m, area {oldArea:F1} -> {newArea:F1}m2; exposed border remains walkable; terrain and coastline SHA256 unchanged.\n");
            File.WriteAllText(Report+"/progress.txt","Saved; checking transition and tile borders");
            MapRaisedIsland.Preview();MapSketchExact.CapturePlan();CaptureTransition();
            File.WriteAllText(Report+"/progress.txt","COMPLETE");
        }

        static void BuildUnderlyingGround(UnityEngine.SceneManagement.Scene scene,Mesh source,Transform tileTransform)
        {
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Ground retained below tile edge");if(old)Object.DestroyImmediate(old);
            var vertices=source.vertices;var uv=new Vector2[vertices.Length];var all=source.triangles;
            for(int i=0;i<vertices.Length;i++){vertices[i]=tileTransform.TransformPoint(vertices[i])-Vector3.up*.012f;uv[i]=new Vector2(vertices[i].x*.5f,vertices[i].z*.5f);}
            var sand=new List<int>();var ground=new List<int>();
            for(int i=0;i<all.Length;i+=3)
            {
                var center=(vertices[all[i]]+vertices[all[i+1]]+vertices[all[i+2]])/3;
                var target=MapIslandOutline.RockWeight(center)>.15f?ground:sand;target.Add(all[i]);target.Add(all[i+1]);target.Add(all[i+2]);
            }
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/TileBorderGround.asset");if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Folder+"/TileBorderGround.asset");}else mesh.Clear();
            mesh.name="TileBorderGround";mesh.indexFormat=IndexFormat.UInt32;mesh.vertices=vertices;mesh.uv=uv;mesh.subMeshCount=2;mesh.SetTriangles(sand,0);mesh.SetTriangles(ground,1);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/BareIslandGround.mat");
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.SetColor("_BaseColor",new Color(.54f,.55f,.50f));material.SetFloat("_Smoothness",.02f);AssetDatabase.CreateAsset(material,Folder+"/BareIslandGround.mat");}
            var go=new GameObject("Ground retained below tile edge");go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>(Folder+"/RaisedSand.mat"),material};go.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        static void CaptureTransition()
        {
            var go=new GameObject("Cliff beach seam preview"){hideFlags=HideFlags.HideAndDontSave};var camera=go.AddComponent<Camera>();
            go.transform.position=new Vector3(79,11,76);go.transform.LookAt(new Vector3(57,1,63));camera.fieldOfView=48;camera.farClipPlane=1800;
            var target=new RenderTexture(1200,900,24);var previous=RenderTexture.active;
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;var image=new Texture2D(1200,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,900),0,0);image.Apply();File.WriteAllBytes(Report+"/transition.png",image.EncodeToPNG());Object.DestroyImmediate(image);}
            finally{camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(target);Object.DestroyImmediate(go);}
        }
    }
}
