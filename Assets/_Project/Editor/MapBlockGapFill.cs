using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Rubber.EditorTools
{
    public static class MapBlockGapFill
    {
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying)throw new InvalidOperationException("Open map in Edit Mode.");
            const string report="Docs/MapBlock30_19";Directory.CreateDirectory(report);EditorSceneManager.SaveScene(scene,report+"/before.unity",true);
            var root=GameObject.Find("Individual floor tiles");var tile=root.transform.Cast<Transform>().FirstOrDefault(t=>t.name=="Floor2x2 (30, 19)");
            if(!tile)throw new InvalidOperationException("Tile (30,19) not found; no guessed location was changed.");
            var bounds=tile.GetComponent<Renderer>().bounds;float top=bounds.min.y+.002f;
            var occupied=new HashSet<Vector2Int>(root.transform.Cast<Transform>().Where(t=>t.gameObject.activeInHierarchy).Select(t=>new Vector2Int(Mathf.FloorToInt(t.position.x/2),Mathf.FloorToInt(t.position.z/2))));
            var verts=new List<Vector3>();var uv=new List<Vector2>();var ids=new List<int>();int sides=0;
            void Wall(Vector3 a,Vector3 b)
            {
                var c=b;c.y=-1.2f;var d=a;d.y=-1.2f;int n=verts.Count;verts.AddRange(new[]{a,b,c,d,d,c,b,a});
                uv.AddRange(new[]{new Vector2(0,top*.5f),new Vector2(1,top*.5f),new Vector2(1,-.6f),new Vector2(0,-.6f),new Vector2(0,-.6f),new Vector2(1,-.6f),new Vector2(1,top*.5f),new Vector2(0,top*.5f)});
                ids.AddRange(new[]{n,n+1,n+2,n,n+2,n+3,n+4,n+5,n+6,n+4,n+6,n+7});sides++;
            }
            const float x=60,z=38;
            if(!occupied.Contains(new Vector2Int(29,19)))Wall(new Vector3(x,top,z),new Vector3(x,top,z+2));
            if(!occupied.Contains(new Vector2Int(31,19)))Wall(new Vector3(x+2,top,z+2),new Vector3(x+2,top,z));
            if(!occupied.Contains(new Vector2Int(30,18)))Wall(new Vector3(x+2,top,z),new Vector3(x,top,z));
            if(!occupied.Contains(new Vector2Int(30,20)))Wall(new Vector3(x,top,z+2),new Vector3(x+2,top,z+2));
            if(sides==0)throw new InvalidOperationException("Tile has no exposed edges; inspect before filling.");
            const string path="Assets/_Project/Art/MapIsland/Block30_19SandFill.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
            mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetTriangles(ids,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=GameObject.Find("Sand fill below block (30, 19)");if(!go){go=new GameObject("Sand fill below block (30, 19)");go.AddComponent<MeshFilter>();go.AddComponent<MeshRenderer>();go.AddComponent<MeshCollider>();}
            go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/MapIsland/RaisedSand.mat");go.GetComponent<MeshCollider>().sharedMesh=null;go.GetComponent<MeshCollider>().sharedMesh=mesh;
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(report+"/result.txt",$"PASS: block (30,19) at {tile.position}; tile bounds {bounds}; {sides} exposed underside edges closed with sand; fill top={top}; tile top unchanged={bounds.max.y}.");
        }
    }
}
