using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Rubber.EditorTools
{
    public static class MapCliffCorrection
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        public static void RunBatch()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Test/map.unity");
            Apply();
        }
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying||Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode with no bake running.");
            Directory.CreateDirectory("Docs/MapCliffCorrection");
            EditorSceneManager.SaveScene(scene,"Docs/MapCliffCorrection/before.unity",true);
            var terrain=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true)).Single(t=>t.name=="Terrain"&&t.gameObject.activeInHierarchy);
            var data=terrain.terrainData;var origin=terrain.transform.position;
            File.Copy(Folder+"/IslandTerrain.asset","Docs/MapCliffCorrection/terrain-before.asset.backup",true);
            int n=data.heightmapResolution;var heights=data.GetHeights(0,0,n,n);
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                var p=origin+new Vector3(x/(float)(n-1)*data.size.x,0,z/(float)(n-1)*data.size.z);
                float weight=MapIslandOutline.RockWeight(p);if(weight<=0)continue;
                float d=MapIslandOutline.TileDistance(p);if(d<=-.8f)continue;
                float target=Mathf.Lerp(3.225f,-4,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.7f,2.5f,d)));
                heights[z,x]=Mathf.Lerp(heights[z,x],(target-origin.y)/data.size.y,Mathf.Clamp01(weight*2));
            }
            data.SetHeights(0,0,heights);terrain.Flush();EditorUtility.SetDirty(data);
            MapRaisedIsland.BuildGroundSurface(scene,terrain);
            BuildRockWall(scene);
            RemoveSandFringe(scene);
            MapShorelineFinish.BakeCoastMap();
            Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/RaisedRockEdge.asset");
            if(mesh.bounds.max.y>3.226f)throw new InvalidOperationException("Stone rises above the ground.");
            if(mesh.bounds.min.y>-.65f)throw new InvalidOperationException("Cliff must meet the water below.");
            File.WriteAllText("Docs/MapCliffCorrection/result.txt",$"OK: continuous rock face beneath ground; stone top={mesh.bounds.max.y:F3}m < paving=3.25m; bottom={mesh.bounds.min.y:F2}m; sand surface and sand fringe removed along the rock coast; ocean coastline refreshed.\n");
            MapRaisedIsland.Preview();
            Debug.Log("MAP_CLIFF_CORRECTION_COMPLETE");
        }

        internal static void BuildRockWall(UnityEngine.SceneManagement.Scene scene)
        {
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Raised island - rock edge");if(old)Object.DestroyImmediate(old);
            var vertices=new List<Vector3>();var triangles=new List<int>();
            void Triangle(Vector3 a,Vector3 b,Vector3 c){int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);}
            var boundary=MapIslandOutline.GetBoundary();
            Vector3[] Profile(int i)
            {
                var point=boundary[i];var p=new Vector3(point.x,0,point.y);
                float dx=MapIslandOutline.TileDistance(p+Vector3.right*.2f)-MapIslandOutline.TileDistance(p-Vector3.right*.2f);
                float dz=MapIslandOutline.TileDistance(p+Vector3.forward*.2f)-MapIslandOutline.TileDistance(p-Vector3.forward*.2f);
                var outward=new Vector3(dx,0,dz).normalized;
                float jut=.12f*Mathf.Sin(i*1.71f);
                return new[]{p-outward*1.1f+Vector3.up*3.22f,
                    p+outward*(.65f+jut)+Vector3.up*(3.12f+.07f*Mathf.Sin(i*.8f)),
                    p+outward*(1.25f+jut)+Vector3.up*1.3f,
                    p+outward*(1.8f+jut)+Vector3.up*-1.15f};
            }
            int segments=0;
            for(int i=0;i<boundary.Length;i++)
            {
                int next=(i+1)%boundary.Length;var middle=(boundary[i]+boundary[next])*.5f;
                if(MapIslandOutline.RockWeight(new Vector3(middle.x,0,middle.y))<.5f)continue;
                var a=Profile(i);var b=Profile(next);
                for(int band=0;band<3;band++){Triangle(a[band],b[band],b[band+1]);Triangle(a[band],b[band+1],a[band+1]);}
                segments++;
            }
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/RaisedRockEdge.asset");
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Folder+"/RaisedRockEdge.asset");}else mesh.Clear();
            mesh.name="RaisedRockEdge";mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=new GameObject("Raised island - rock edge");go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/CoastalRock.mat");
            go.AddComponent<MeshCollider>().sharedMesh=mesh;
        }

        static void RemoveSandFringe(UnityEngine.SceneManagement.Scene scene)
        {
            var go=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Windblown sand over paving");if(!go)return;
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;var vertices=mesh.vertices;var old=mesh.triangles;var triangles=new List<int>();
            for(int i=0;i<old.Length;i+=3)
            {
                var p=go.transform.TransformPoint((vertices[old[i]]+vertices[old[i+1]]+vertices[old[i+2]])/3);
                if(MapIslandOutline.RockWeight(p)>.5f)continue;
                triangles.Add(old[i]);triangles.Add(old[i+1]);triangles.Add(old[i+2]);
            }
            mesh.SetTriangles(triangles,0);EditorUtility.SetDirty(mesh);
        }
    }
}
