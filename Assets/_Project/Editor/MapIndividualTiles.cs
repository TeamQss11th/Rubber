using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Rubber.EditorTools
{
    public static class MapIndividualTiles
    {
        static string Hash(string p){using var sha=SHA256.Create();return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(p)));}
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying)throw new InvalidOperationException("Open map in Edit Mode.");
            const string report="Docs/MapIndividualTiles";Directory.CreateDirectory(report);
            if(GameObject.Find("Individual floor tiles"))throw new InvalidOperationException("Individual tiles already restored.");
            EditorSceneManager.SaveScene(scene,report+"/before.unity",true);AssetDatabase.SaveAssets();
            var protectedPaths=new[]{"Assets/_Project/Art/MapIsland/UnifiedIslandGround.asset","Assets/_Project/Art/MapIsland/CliffFootSand.asset","Assets/_Project/Art/MapIsland/IslandTerrain.asset"};
            var hashes=protectedPaths.Select(Hash).ToArray();
            var old=GameObject.Find("Sketch traced paving");var combined=old.GetComponent<MeshFilter>().sharedMesh;
            var v=combined.vertices;var uv=combined.uv;var tr=combined.triangles;
            var groups=new Dictionary<Vector2Int,List<int>>();float originalArea=0;
            for(int i=0;i<tr.Length;i+=3)
            {
                var a=old.transform.TransformPoint(v[tr[i]]);var b=old.transform.TransformPoint(v[tr[i+1]]);var c=old.transform.TransformPoint(v[tr[i+2]]);
                var center=(a+b+c)/3;var cell=new Vector2Int(Mathf.FloorToInt(center.x/2),Mathf.FloorToInt(center.z/2));
                if(!groups.TryGetValue(cell,out var list)){list=new List<int>();groups[cell]=list;}list.AddRange(new[]{tr[i],tr[i+1],tr[i+2]});
                originalArea+=Vector3.Cross(b-a,c-a).magnitude*.5f;
            }
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/floors/Floor2x2.prefab");var source=prefab.GetComponent<MeshFilter>().sharedMesh;
            var root=new GameObject("Individual floor tiles");int full=0,edges=0;float restoredArea=0;
            const string edgeAsset="Assets/_Project/Art/MapIsland/IndividualTileEdges.asset";bool assetCreated=false;
            foreach(var pair in groups)
            {
                var cell=pair.Key;var ids=pair.Value;float area=0;
                for(int k=0;k<ids.Count;k+=3)area+=Vector3.Cross(v[ids[k+1]]-v[ids[k]],v[ids[k+2]]-v[ids[k]]).magnitude*.5f;
                var center=new Vector3(cell.x*2+1,0,cell.y*2+1);GameObject tile;
                if(Mathf.Abs(area-4)<.002f)
                {
                    tile=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);tile.transform.SetParent(root.transform,false);
                    tile.transform.SetPositionAndRotation(center+Vector3.up*(1.45f-source.bounds.max.y),Quaternion.identity);tile.transform.localScale=Vector3.one;full++;
                }
                else
                {
                    tile=new GameObject("Edge tile");tile.transform.SetParent(root.transform,false);tile.transform.position=center;
                    var points=new List<Vector3>();var tex=new List<Vector2>();var indices=new List<int>();
                    foreach(int index in ids){points.Add(old.transform.TransformPoint(v[index])-center);tex.Add(uv[index]);indices.Add(indices.Count);}
                    var mesh=new Mesh{name=$"Edge_{cell.x}_{cell.y}"};mesh.SetVertices(points);mesh.SetUVs(0,tex);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                    if(!assetCreated){AssetDatabase.CreateAsset(mesh,edgeAsset);assetCreated=true;}else AssetDatabase.AddObjectToAsset(mesh,edgeAsset);
                    tile.AddComponent<MeshFilter>().sharedMesh=mesh;tile.AddComponent<MeshRenderer>().sharedMaterials=old.GetComponent<MeshRenderer>().sharedMaterials;tile.AddComponent<MeshCollider>().sharedMesh=mesh;edges++;
                }
                tile.name=$"Floor2x2 ({cell.x}, {cell.y})";restoredArea+=area;
            }
            if(Mathf.Abs(restoredArea-originalArea)>.2f)throw new InvalidOperationException("Floor area changed.");
            old.GetComponent<MeshRenderer>().enabled=false;old.GetComponent<MeshCollider>().enabled=false;
            MapSurfaceCleanup.FinishStraightCliffs();
            for(int i=0;i<protectedPaths.Length;i++)if(Hash(protectedPaths[i])!=hashes[i])throw new InvalidOperationException("Sand or terrain asset changed.");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(report+"/result.txt",$"PASS: {full} individual original floor prefab instances + {edges} individually clipped edge tiles; original area={originalArea:F3}, restored area={restoredArea:F3}; sand and terrain SHA256 unchanged; combined renderer/collider disabled.");
        }
    }
}
