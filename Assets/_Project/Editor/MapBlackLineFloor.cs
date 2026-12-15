using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Rubber.EditorTools
{
    public static class MapBlackLineFloor
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        const string Report="Docs/MapBlackLine";
        [Serializable] sealed class Outline { public Vector2[] points; }
        static string Hash(string path){using var hash=SHA256.Create();return Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path)));}
        static float Area(Mesh mesh,Transform transform)
        {
            var vertices=mesh.vertices;var triangles=mesh.triangles;float area=0;
            for(int i=0;i<triangles.Length;i+=3)
            {
                var a=transform.TransformPoint(vertices[triangles[i]]);var b=transform.TransformPoint(vertices[triangles[i+1]]);var c=transform.TransformPoint(vertices[triangles[i+2]]);
                area+=Mathf.Abs((b.x-a.x)*(c.z-a.z)-(b.z-a.z)*(c.x-a.x))*.5f;
            }
            return area;
        }
        static void Progress(string text){File.WriteAllText(Report+"/progress.txt",text);Debug.Log("MAP_BLACK_LINE: "+text);}
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying||Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode with no bake running.");
            var outline=JsonUtility.FromJson<Outline>(File.ReadAllText(Report+"/outline.json"));
            if(outline.points==null||outline.points.Length<3)throw new InvalidOperationException("Traced black line outline missing.");
            Directory.CreateDirectory(Report);EditorSceneManager.SaveScene(scene,Report+"/before.unity",true);AssetDatabase.SaveAssets();
            var protectedPaths=new[]{Folder+"/IslandTerrain.asset",Folder+"/CoastDistance.asset",Folder+"/RaisedRockEdge.asset"};
            var hashes=protectedPaths.Select(Hash).ToArray();
            var old=scene.GetRootGameObjects().Single(g=>g.name=="Sketch traced paving");
            var oldMesh=old.GetComponent<MeshFilter>().sharedMesh;float oldArea=Area(oldMesh,old.transform);
            File.Copy(AssetDatabase.GetAssetPath(oldMesh),Report+"/paving-before.asset.backup",true);
            var position=old.transform.position;var rotation=old.transform.rotation;var scale=old.transform.localScale;
            Progress("Rebuilding only the tile floor from the traced black line");
            Object.DestroyImmediate(old);MapSketchExact.BuildPaving(outline.points);
            var go=scene.GetRootGameObjects().Single(g=>g.name=="Sketch traced paving");
            go.transform.SetPositionAndRotation(position,rotation);go.transform.localScale=scale;
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;var vertices=mesh.vertices;
            var terrain=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true)).Single(t=>t.name=="Terrain"&&t.gameObject.activeInHierarchy);
            var data=terrain.terrainData;var origin=terrain.transform.position;
            Progress("Following the existing ground at the new tile fringe without changing island heights");
            float maximumOutside=0;
            for(int i=0;i<vertices.Length;i++)
            {
                var p=go.transform.TransformPoint(vertices[i]);
                maximumOutside=Mathf.Max(maximumOutside,MapIslandOutline.SignedDistance(p,outline.points));
                if(MapIslandOutline.PavingDistance(p)<=0)continue;
                var local=p-origin;
                p.y=data.GetInterpolatedHeight(local.x/data.size.x,local.z/data.size.z)+origin.y+.025f;
                vertices[i]=go.transform.InverseTransformPoint(p);
            }
            mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            go.GetComponent<MeshCollider>().sharedMesh=null;go.GetComponent<MeshCollider>().sharedMesh=mesh;Physics.SyncTransforms();
            if(maximumOutside>.03f)throw new InvalidOperationException("A tile extends beyond the traced boundary.");
            var collider=go.GetComponent<MeshCollider>();
            if(!collider.Raycast(new Ray(new Vector3(0,20,60),Vector3.down),out _,40))throw new InvalidOperationException("Northern floor collider missing.");
            if(collider.Raycast(new Ray(new Vector3(-7,20,9),Vector3.down),out _,40))throw new InvalidOperationException("The pool opening was filled.");
            float newArea=Area(mesh,go.transform);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            for(int i=0;i<protectedPaths.Length;i++)if(Hash(protectedPaths[i])!=hashes[i])throw new InvalidOperationException("Island height, coast or rocks changed unexpectedly.");
            File.WriteAllText(Report+"/result.txt",$"OK: floor follows the extracted black line; northern edge retained; vertices outside boundary <= {maximumOutside:F4}m; area {oldArea:F1} -> {newArea:F1}m2; pool opening and floor collision verified; terrain, coast and rock SHA256 unchanged.\n");
            Progress("Saved; rendering plan for comparison");MapRaisedIsland.Preview();MapSketchExact.CapturePlan();
            File.Copy("Docs/MapSketchExact/plan.png",Report+"/plan.png",true);Progress("COMPLETE");
        }
    }
}
