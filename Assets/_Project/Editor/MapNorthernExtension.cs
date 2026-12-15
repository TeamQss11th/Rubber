using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Rubber.EditorTools
{
    public static class MapNorthernExtension
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying)
                throw new InvalidOperationException("Open map in Edit Mode.");
            Directory.CreateDirectory("Temp/MapExtensionBackup");
            EditorSceneManager.SaveScene(scene,"Temp/MapExtensionBackup/map.unity",true);
            File.Copy(Folder+"/IslandTerrain.asset","Temp/MapExtensionBackup/IslandTerrain.asset",true);
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Northern tile extension");
            if(old)Object.DestroyImmediate(old);
            var floorRenderers=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>())
                .Where(r=>r.gameObject.activeInHierarchy&&r.name.StartsWith("Floor2x2",StringComparison.OrdinalIgnoreCase)
                    &&Mathf.Abs(r.bounds.max.y-.05f)<.1f&&r.bounds.size.y<1.2f).ToArray();
            foreach(var r in floorRenderers)
                if(MapIslandOutline.TileDistance(r.bounds.center)>1)r.gameObject.SetActive(false);
            var existing=floorRenderers.Where(r=>r.gameObject.activeInHierarchy).Select(r=>r.bounds).ToArray();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/floors/Floor2x2.prefab");
            var source=prefab.GetComponent<MeshFilter>().sharedMesh;
            var materials=prefab.GetComponent<MeshRenderer>().sharedMaterials;
            var group=new GameObject("Northern tile extension");
            int tileCount=0,rowCount=0;
            for(int row=0;row<73;row++)
            {
                float z=-47+row*2;
                var combine=new List<CombineInstance>();
                for(int x=-43;x<=43;x+=2)
                {
                    if(MapIslandOutline.TileDistance(new Vector3(x,0,z))>0)continue;
                    // Keep the original building and pool openings free of new paving.
                    if(x>=-18&&x<=36&&z>=-10&&z<=34)continue;
                    if(existing.Any(b=>x>b.min.x-.01f&&x<b.max.x+.01f&&z>b.min.z-.01f&&z<b.max.z+.01f))continue;
                    combine.Add(new CombineInstance{mesh=source,transform=Matrix4x4.TRS(new Vector3(x,.05f-source.bounds.max.y,z),Quaternion.identity,Vector3.one)});
                }
                if(combine.Count==0)continue;
                string path=Folder+"/NorthPavingRow"+row.ToString("D2")+".asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
                mesh.name="Northern paving row "+row;
                mesh.indexFormat=IndexFormat.UInt32;
                mesh.CombineMeshes(combine.ToArray(),true,true);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
                var go=new GameObject("Floor2x2 - Northern row "+row);go.transform.SetParent(group.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=materials;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveGI=ReceiveGI.LightProbes;
                go.AddComponent<MeshCollider>().sharedMesh=mesh;
                tileCount+=combine.Count;rowCount++;
            }
            // Retain the previous sand, daylight and edge treatment around the enlarged footprint.
            MapShorelineFinish.Apply();
            File.WriteAllText("Temp/map-extension-result.txt",$"OK: sketch-shaped paving with broad north and tapered south; {tileCount} tile modules in {rowCount} row renderers; saved.");
        }
    }
}
