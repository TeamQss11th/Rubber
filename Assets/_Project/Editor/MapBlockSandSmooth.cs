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
    public static class MapBlockSandSmooth
    {
        struct V { public Vector3 p,n;public Vector2 uv;public static V Lerp(V a,V b,float t)=>new V{p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t).normalized,uv=Vector2.Lerp(a.uv,b.uv,t)}; }
        static List<V> Clip(List<V> input,Func<V,float> d)
        {var output=new List<V>();if(input.Count==0)return output;var a=input[input.Count-1];float da=d(a);foreach(var b in input){float db=d(b);if((da>=0)!=(db>=0))output.Add(V.Lerp(a,b,da/(da-db)));if(db>=0)output.Add(b);a=b;da=db;}return output;}
        static void CutRect(GameObject go)
        {
            if(!go)return;var mesh=go.GetComponent<MeshFilter>().sharedMesh;var p=mesh.vertices;var n=mesh.normals;var u=mesh.uv;
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var tex=new List<Vector2>();var sub=new List<int>[mesh.subMeshCount];
            for(int sm=0;sm<sub.Length;sm++)
            {
                sub[sm]=new List<int>();
                void Emit(List<V> poly){for(int j=1;j<poly.Count-1;j++){if(Vector3.Cross(poly[j].p-poly[0].p,poly[j+1].p-poly[0].p).sqrMagnitude<1e-12f)continue;foreach(var v in new[]{poly[0],poly[j],poly[j+1]}){sub[sm].Add(vertices.Count);vertices.Add(v.p);normals.Add(v.n);tex.Add(v.uv);}}}
                var indices=mesh.GetTriangles(sm);
                for(int i=0;i<indices.Length;i+=3)
                {
                    var poly=new List<V>();for(int k=0;k<3;k++){int id=indices[i+k];poly.Add(new V{p=p[id],n=n[id],uv=u[id]});}
                    foreach(Func<V,float> plane in new Func<V,float>[]{v=>v.p.x-58.8f,v=>63.2f-v.p.x,v=>v.p.z-36.8f,v=>41.2f-v.p.z}){Emit(Clip(poly,v=>-plane(v)));poly=Clip(poly,plane);if(poly.Count<3)break;}
                }
            }
            mesh.Clear();mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,tex);mesh.subMeshCount=sub.Length;for(int i=0;i<sub.Length;i++)mesh.SetTriangles(sub[i],i);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);var collider=go.GetComponent<MeshCollider>();collider.sharedMesh=null;collider.sharedMesh=mesh;
        }
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying)throw new InvalidOperationException("Open map in Edit Mode.");
            const string folder="Assets/_Project/Art/MapIsland";const string report="Docs/MapBlock30_19Smooth";Directory.CreateDirectory(report);EditorSceneManager.SaveScene(scene,report+"/before.unity",true);AssetDatabase.SaveAssets();
            var root=GameObject.Find("Individual floor tiles");var tile=root.transform.Cast<Transform>().Single(t=>t.name=="Floor2x2 (30, 19)");float peak=tile.GetComponent<Renderer>().bounds.min.y+.002f;
            var occupied=new HashSet<Vector2Int>(root.transform.Cast<Transform>().Where(t=>t.gameObject.activeInHierarchy).Select(t=>new Vector2Int(Mathf.FloorToInt(t.position.x/2),Mathf.FloorToInt(t.position.z/2))));
            var ground=GameObject.Find("Unified island ground");var fill=GameObject.Find("Sand filling removed tiles");
            foreach(var go in new[]{ground,fill})if(go)File.Copy(AssetDatabase.GetAssetPath(go.GetComponent<MeshFilter>().sharedMesh),report+"/"+go.name+".asset.backup",true);
            float Sample(Vector3 p)
            {
                float best=-1.2f;foreach(var go in new[]{ground,fill})if(go&&go.GetComponent<MeshCollider>().Raycast(new Ray(p+Vector3.up*20,Vector3.down),out var hit,40))best=Mathf.Max(best,hit.point.y);return best;
            }
            const int count=23;const float step=.2f;var vertices=new Vector3[count*count];var uv=new Vector2[vertices.Length];var triangles=new List<int>();
            for(int z=0;z<count;z++)for(int x=0;x<count;x++)
            {
                int i=z*count+x;var p=new Vector3(58.8f+x*step,0,36.8f+z*step);float baseline=Sample(p);
                float dx=Mathf.Max(60-p.x,p.x-62,0),dz=Mathf.Max(38-p.z,p.z-40,0);float distance=Mathf.Sqrt(dx*dx+dz*dz);
                float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(distance/1.2f));
                p.y=Mathf.Lerp(peak,baseline,blend);vertices[i]=p;uv[i]=new Vector2(p.x*.5f,p.z*.5f);
            }
            for(int z=0;z<count-1;z++)for(int x=0;x<count-1;x++)
            {
                int i=z*count+x;var center=(vertices[i]+vertices[i+count+1])*.5f;var cell=new Vector2Int(Mathf.FloorToInt(center.x/2),Mathf.FloorToInt(center.z/2));
                if(occupied.Contains(cell)&&cell!=new Vector2Int(30,19))continue;
                triangles.AddRange(new[]{i,i+count,i+count+1,i,i+count+1,i+1});
            }
            CutRect(ground);CutRect(fill);
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(folder+"/Block30_19SandFill.asset");mesh.Clear();mesh.vertices=vertices;mesh.uv=uv;mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var patch=GameObject.Find("Sand fill below block (30, 19)");patch.GetComponent<MeshFilter>().sharedMesh=mesh;patch.GetComponent<MeshCollider>().sharedMesh=null;patch.GetComponent<MeshCollider>().sharedMesh=mesh;
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(report+"/result.txt",$"PASS: vertical plug replaced with rounded 1.2m transition sampled from surrounding sand; old surfaces removed under patch; tile top remains {tile.GetComponent<Renderer>().bounds.max.y}; patch peak={peak}.");
            Capture();
        }
        static void Capture()
        {
            var go=new GameObject("Local sand preview"){hideFlags=HideFlags.HideAndDontSave};var camera=go.AddComponent<Camera>();camera.farClipPlane=1000;camera.fieldOfView=48;go.transform.position=new Vector3(66,4,34);go.transform.LookAt(new Vector3(61,.3f,39));
            var rt=new RenderTexture(1000,750,24);var old=RenderTexture.active;try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var tex=new Texture2D(1000,750,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1000,750),0,0);tex.Apply();File.WriteAllBytes("Docs/MapBlock30_19Smooth/preview.png",tex.EncodeToPNG());Object.DestroyImmediate(tex);}finally{camera.targetTexture=null;RenderTexture.active=old;Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
        }
    }
}
