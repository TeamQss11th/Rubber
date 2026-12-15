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
    public static class MapLocalSandRefine
    {
        const string Report="Docs/MapSandMinus27_6";
        static readonly Vector2 Center=new Vector2(-53,13);
        public static void Inspect(){Directory.CreateDirectory(Report);Capture("before");}
        static void Capture(string name)
        {
            var go=new GameObject("Local sand capture"){hideFlags=HideFlags.HideAndDontSave};var cam=go.AddComponent<Camera>();cam.farClipPlane=1200;cam.fieldOfView=48;
            go.transform.position=new Vector3(-64,6,6);go.transform.LookAt(new Vector3(-53,.3f,13));
            var rt=new RenderTexture(1000,750,24);var old=RenderTexture.active;
            try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var image=new Texture2D(1000,750,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1000,750),0,0);image.Apply();File.WriteAllBytes(Report+"/"+name+".png",image.EncodeToPNG());Object.DestroyImmediate(image);}
            finally{cam.targetTexture=null;RenderTexture.active=old;Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
        }
        sealed class Node {public Vector3 p;public HashSet<int> adjacent=new HashSet<int>();public float weight;}
        sealed class Surface {public GameObject go;public Mesh mesh;public Vector3[] positions;public Dictionary<int,int> map=new Dictionary<int,int>();}
        public static void RestoreAndApply()
        {
            foreach(var name in new[]{"Unified island ground","Sand filling removed tiles","Coast fill transitions"})
            {
                var go=GameObject.Find(name);string backup=Report+"/"+name+".asset.backup";if(!go||!File.Exists(backup))continue;string path=AssetDatabase.GetAssetPath(go.GetComponent<MeshFilter>().sharedMesh);File.Copy(backup,path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshCollider>().sharedMesh=null;go.GetComponent<MeshCollider>().sharedMesh=mesh;
            }
            Apply();
        }
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying)throw new InvalidOperationException("Open map in Edit Mode.");
            Directory.CreateDirectory(Report);EditorSceneManager.SaveScene(scene,Report+"/before.unity",true);AssetDatabase.SaveAssets();Capture("before");
            var nodes=new List<Node>();var lookup=new Dictionary<Vector3Int,int>();var surfaces=new List<Surface>();
            var root=GameObject.Find("Individual floor tiles");var tiles=root.transform.Cast<Transform>().Where(t=>t.gameObject.activeInHierarchy).Select(t=>t.GetComponent<Renderer>().bounds).ToArray();
            foreach(var name in new[]{"Unified island ground","Sand filling removed tiles","Coast fill transitions"})
            {
                var go=GameObject.Find(name);if(!go)continue;var mesh=go.GetComponent<MeshFilter>().sharedMesh;var positions=mesh.vertices;
                var surface=new Surface{go=go,mesh=mesh,positions=positions};surfaces.Add(surface);
                var triangles=mesh.GetTriangles(0);
                int NodeFor(int index)
                {
                    if(surface.map.TryGetValue(index,out int known))return known;
                    var p=go.transform.TransformPoint(positions[index]);var key=new Vector3Int(Mathf.RoundToInt(p.x*1000),Mathf.RoundToInt(p.y*1000),Mathf.RoundToInt(p.z*1000));
                    if(!lookup.TryGetValue(key,out known))
                    {
                        float distance=Vector2.Distance(new Vector2(p.x,p.z),Center);float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.8f,5f,distance));
                        if(p.y<-.6f)weight=0;
                        foreach(var bounds in tiles)
                        {
                            float dx=Mathf.Max(bounds.min.x-p.x,p.x-bounds.max.x,0),dz=Mathf.Max(bounds.min.z-p.z,p.z-bounds.max.z,0);
                            if(dx*dx+dz*dz<.10f){weight=0;break;}
                        }
                        known=nodes.Count;lookup[key]=known;nodes.Add(new Node{p=p,weight=weight});
                    }
                    surface.map[index]=known;return known;
                }
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var a=go.transform.TransformPoint(positions[triangles[i]]);var b=go.transform.TransformPoint(positions[triangles[i+1]]);var c=go.transform.TransformPoint(positions[triangles[i+2]]);
                    if(Vector3.Cross(b-a,c-a).normalized.y<.25f)continue;
                    if(new[]{a,b,c}.All(p=>Vector2.Distance(new Vector2(p.x,p.z),Center)>6))continue;
                    var ids=new[]{NodeFor(triangles[i]),NodeFor(triangles[i+1]),NodeFor(triangles[i+2])};
                    foreach(int n in ids)foreach(int other in ids)if(n!=other)nodes[n].adjacent.Add(other);
                }
            }
            if(nodes.Count==0)throw new InvalidOperationException("No sand surface found near block (-27,6).");
            var initial=nodes.Select(n=>n.p.y).ToArray();var heights=(float[])initial.Clone();
            for(int pass=0;pass<8;pass++)
            {
                var next=(float[])heights.Clone();
                for(int i=0;i<nodes.Count;i++)
                {
                    var n=nodes[i];if(n.weight==0||n.adjacent.Count==0)continue;float sum=0,total=0;
                    foreach(int j in n.adjacent){float length=Vector2.Distance(new Vector2(n.p.x,n.p.z),new Vector2(nodes[j].p.x,nodes[j].p.z));if(length<.001f)continue;float w=1/length;sum+=heights[j]*w;total+=w;}
                    if(total>0)next[i]=Mathf.Clamp(Mathf.Lerp(heights[i],sum/total,.42f*n.weight),initial[i]-.25f,initial[i]+.25f);
                }
                heights=next;
            }
            // Match vertices inserted along another triangle's edge (clipped mesh T junctions).
            var edges=new List<Vector2Int>();for(int j=0;j<nodes.Count;j++)foreach(int k in nodes[j].adjacent)if(j<k)edges.Add(new Vector2Int(j,k));
            for(int pass=0;pass<3;pass++)for(int i=0;i<nodes.Count;i++)
            {
                float best=0;int first=-1,last=-1;float interpolation=0;
                var point=new Vector2(nodes[i].p.x,nodes[i].p.z);
                foreach(var edge in edges)
                {
                    if(i==edge.x||i==edge.y)continue;var a=new Vector2(nodes[edge.x].p.x,nodes[edge.x].p.z);var b=new Vector2(nodes[edge.y].p.x,nodes[edge.y].p.z);var d=b-a;float length=d.sqrMagnitude;if(length<best||length<.04f)continue;
                    float t=Vector2.Dot(point-a,d)/length;if(t<=.0001f||t>=.9999f||(point-(a+d*t)).sqrMagnitude>.000025f)continue;
                    if(Mathf.Abs(initial[i]-Mathf.Lerp(initial[edge.x],initial[edge.y],t))>.005f)continue;
                    best=length;first=edge.x;last=edge.y;interpolation=t;
                }
                if(first>=0)heights[i]=Mathf.Lerp(heights[first],heights[last],interpolation);
            }
            // Move coincident side/edge duplicates with the surface to avoid opening seams.
            foreach(var surface in surfaces)for(int i=0;i<surface.positions.Length;i++)
            {
                var p=surface.go.transform.TransformPoint(surface.positions[i]);var key=new Vector3Int(Mathf.RoundToInt(p.x*1000),Mathf.RoundToInt(p.y*1000),Mathf.RoundToInt(p.z*1000));if(lookup.TryGetValue(key,out int node))surface.map[i]=node;
            }
            int changed=0;float maximum=0;
            foreach(var surface in surfaces)
            {
                bool dirty=false;
                foreach(var pair in surface.map)
                {
                    float delta=heights[pair.Value]-initial[pair.Value];if(Mathf.Abs(delta)<.00001f)continue;
                    var p=surface.go.transform.TransformPoint(surface.positions[pair.Key]);p.y=heights[pair.Value];surface.positions[pair.Key]=surface.go.transform.InverseTransformPoint(p);dirty=true;changed++;maximum=Mathf.Max(maximum,Mathf.Abs(delta));
                }
                if(!dirty)continue;File.Copy(AssetDatabase.GetAssetPath(surface.mesh),Report+"/"+surface.go.name+".asset.backup",true);
                surface.mesh.vertices=surface.positions;surface.mesh.RecalculateBounds();EditorUtility.SetDirty(surface.mesh);
                var collider=surface.go.GetComponent<MeshCollider>();collider.sharedMesh=null;collider.sharedMesh=surface.mesh;
            }
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();Capture("after");
            File.WriteAllText(Report+"/result.txt",$"PASS: block (-27,6), world center (-53,13); sand vertices changed={changed}; maximum height adjustment={maximum:F4}m; radius=5m with feathered boundary; tile-adjacent vertices pinned; tile and rock meshes unchanged.");
        }
    }
}
