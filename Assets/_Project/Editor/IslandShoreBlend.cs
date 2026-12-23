using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

namespace Rubber.EditorTools
{
    public static class IslandShoreBlend
    {
        const int N=1024;
        const float Cell=.21875f;
        const string Folder="Assets/_Project/Art/MapIsland/";
        // RGB = metres to lawn, rock, sand. Saturates at 8m.
        static void Distance(float[] d)
        {
            for(int step=1;step>=-1;step-=2)
            for(int k=0;k<d.Length;k++)
            {
                int i=step==1?k:d.Length-1-k, x=i%N, row=i-step*N;
                if(x-step>=0 && x-step<N)d[i]=Mathf.Min(d[i],d[i-step]+Cell);
                if(row<0||row>=d.Length)continue;
                d[i]=Mathf.Min(d[i],d[row]+Cell);
                if(x>0)d[i]=Mathf.Min(d[i],d[row-1]+Cell*1.414214f);
                if(x+1<N)d[i]=Mathf.Min(d[i],d[row+1]+Cell*1.414214f);
            }
        }

        [MenuItem("Rubber/Coast/Update shoreline transitions")]
        public static void Bake()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.name!="GameplayScene")return;
            var ground=GameObject.Find("Island terrain - lawns, rock and promenade").GetComponent<MeshCollider>();
            var renderer=ground.GetComponent<MeshRenderer>();
            var mats=renderer.sharedMaterials;
            var mesh=ground.sharedMesh;
            if(mesh.subMeshCount!=4||mats[0].name!="MeadowEdges"||mats[1].name!="ShoreLimestone"||mats[3].name!="RaisedSand")
                throw new System.InvalidOperationException("Build coast rocks before baking transitions.");
            int rock=(int)mesh.GetIndexStart(1)/3, path=(int)mesh.GetIndexStart(2)/3, sand=(int)mesh.GetIndexStart(3)/3;
            float[] lawnD=new float[N*N],rockD=new float[N*N],sandD=new float[N*N];
            var coast=new List<(MeshCollider collider,Bounds bounds,int first,int last)>();
            foreach(var c in Object.FindObjectsByType<MeshCollider>())
            {
                if(c==ground||!c.enabled||!c.sharedMesh||!c.TryGetComponent<MeshRenderer>(out var r)||!r.enabled)continue;
                int slot=System.Array.IndexOf(r.sharedMaterials,mats[1]);
                if(slot<0||slot>=c.sharedMesh.subMeshCount)continue;
                int first=(int)c.sharedMesh.GetIndexStart(slot)/3;
                coast.Add((c,c.bounds,first,first+(int)c.sharedMesh.GetIndexCount(slot)/3));
            }
            for(int i=0;i<N*N;i++)
            {
                lawnD[i]=rockD[i]=sandD[i]=8;
                var ray=new Ray(new Vector3((i%N+.5f-N/2)*Cell,18,(i/N+.5f-N/2)*Cell),Vector3.down);
                if(!ground.Raycast(ray,out var hit,22))
                {
                    float highest=-.75f;
                    foreach(var layer in coast)
                    {
                        if(!layer.bounds.IntersectRay(ray)||!layer.collider.Raycast(ray,out var h,22)||h.point.y<=highest)continue;
                        highest=h.point.y;
                        bool stone=h.triangleIndex>=layer.first&&h.triangleIndex<layer.last;
                        rockD[i]=stone?0:8;
                        sandD[i]=stone?8:0;
                    }
                    continue;
                }
                int j=hit.triangleIndex;
                if(j<rock)lawnD[i]=0;
                else if(j<path)rockD[i]=0;
                else if(j>=sand)sandD[i]=0;
            }
            Distance(lawnD);Distance(rockD);Distance(sandD);
            var pixels=new Color32[N*N];
            for(int i=0;i<N*N;i++)pixels[i]=new Color(lawnD[i]/8,rockD[i]/8,sandD[i]/8,1);
            string file=Folder+"ShoreDistances.asset";
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            if(!tex){
                tex=new Texture2D(N,N,TextureFormat.RGB24,true,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                AssetDatabase.CreateAsset(tex,file);
            }
            tex.SetPixels32(pixels);tex.Apply();
            EditorUtility.SetDirty(tex);AssetDatabase.SaveAssetIfDirty(tex);
            string dir=Folder+"Gameplay";
            if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder(Folder.TrimEnd('/'),"Gameplay");
            string materialPath=dir+"/MeadowEdges.mat";
            if(!AssetDatabase.LoadAssetAtPath<Material>(materialPath))
                AssetDatabase.CopyAsset(Folder+"MeadowEdges.mat",materialPath);
            mats[0]=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            mats[0].SetTexture("_Grain",mats[1].GetTexture("_Stone"));
            mats[1].SetTexture("_Sand",mats[3].GetTexture("_BaseMap"));
            mats[1].SetTexture("_Grain",mats[1].GetTexture("_Stone"));
            mats[1].SetTexture("_ShoreGrass",mats[0].GetTexture("_BaseMap"));
            mats[1].SetVector("_ShoreTint",mats[0].GetColor("_BaseColor").linear);
            for(int i=0;i<2;i++){
                mats[i].SetTexture("_ShoreDistances",tex);
                mats[i].EnableKeyword("_SHORE_BLEND");
                EditorUtility.SetDirty(mats[i]);AssetDatabase.SaveAssetIfDirty(mats[i]);
            }
            renderer.sharedMaterials=mats;
            EditorUtility.SetDirty(renderer);
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}

