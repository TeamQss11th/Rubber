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
    public static class MapShorelineFinish
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        static float Distance(Vector3 p)
        {
            return MapIslandOutline.TileDistance(p);
        }
        static float Width(Vector3 p)
        {
            return MapIslandOutline.BeachWidth(p);
        }
        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity" || Application.isPlaying)
                throw new InvalidOperationException("Open map in Edit Mode.");
            Directory.CreateDirectory("Temp/MapShorelineBackup");
            EditorSceneManager.SaveScene(scene,"Temp/MapShorelineBackup/map.unity",true);
            var terrain=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true))
                .Single(t=>t.name=="Terrain" && t.gameObject.activeInHierarchy);
            var data=terrain.terrainData;
            terrain.heightmapPixelError=2;
            if(AssetDatabase.GetAssetPath(data)!=Folder+"/IslandTerrain.asset")throw new InvalidOperationException("Map terrain expected.");
            File.Copy(Folder+"/IslandTerrain.asset","Temp/MapShorelineBackup/IslandTerrain.asset",true);
            int n=data.heightmapResolution;var h=data.GetHeights(0,0,n,n);var origin=terrain.transform.position;
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                var p=origin+new Vector3(x/(float)(n-1)*data.size.x,0,z/(float)(n-1)*data.size.z);
                // Keep the original building, pool and garden heights intact.
                if((p.x>=-18&&p.x<=18&&p.z>=-1&&p.z<=31)||(p.x>=24&&p.x<=36&&p.z>=9&&p.z<=29))continue;
                float d=Distance(p);
                if(d<=0)
                {
                    h[z,x]=(.025f-origin.y)/data.size.y;
                    continue;
                }
                float width=Width(p);
                float y=d<=width+4?Mathf.Lerp(.025f,-1.325f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(width-4,width+4,d)))
                    :Mathf.Lerp(-1.325f,-4,Mathf.SmoothStep(0,1,Mathf.InverseLerp(width+4,width+11,d)));
                h[z,x]=(y-origin.y)/data.size.y;
            }
            data.SetHeights(0,0,h);EditorUtility.SetDirty(data);
            // Keep existing palms grounded when the new shoreline cuts into the old outline.
            var palms=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>())
                .Where(t=>t.gameObject.activeInHierarchy&&t.name.StartsWith("Palm",StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach(var palm in palms)
            {
                if(palm.parent&&palm.parent.name.StartsWith("Palm",StringComparison.OrdinalIgnoreCase))continue;
                var renderers=palm.GetComponentsInChildren<Renderer>();if(renderers.Length==0)continue;
                var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                var p=bounds.center;if(MapIslandOutline.CoastDistance(p)<-2)continue;
                var original=p;
                for(int iteration=0;iteration<8;iteration++)
                {
                    float d=MapIslandOutline.CoastDistance(p);if(d<-4)break;
                    float dx=MapIslandOutline.CoastDistance(p+Vector3.right*.2f)-MapIslandOutline.CoastDistance(p-Vector3.right*.2f);
                    float dz=MapIslandOutline.CoastDistance(p+Vector3.forward*.2f)-MapIslandOutline.CoastDistance(p-Vector3.forward*.2f);
                    p-=new Vector3(dx,0,dz).normalized*Mathf.Max(.5f,d+4.2f);
                }
                float ground=terrain.SampleHeight(p)+origin.y;
                palm.position+=new Vector3(p.x-original.x,ground-bounds.min.y,p.z-original.z);
            }
            BakeCoastMap();
            AddSandFringe(scene);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText("Temp/map-shoreline-result.txt","OK: sketch outline; narrow northern/western sand and broad southern/eastern beach; saved.");
            MapBeachSetup.Preview();
        }

        internal static void BakeCoastMap()
        {
            const int resolution=512;
            const string path=Folder+"/CoastDistance.asset";
            var map=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!map){map=new Texture2D(resolution,resolution,TextureFormat.RFloat,false,true);AssetDatabase.CreateAsset(map,path);}
            map.name="CoastDistance";map.wrapMode=TextureWrapMode.Clamp;map.filterMode=FilterMode.Bilinear;
            var pixels=new Color[resolution*resolution];
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
            {
                var p=new Vector3(-100+(x+.5f)/resolution*200,0,-135+(z+.5f)/resolution*260);
                pixels[z*resolution+x]=new Color(MapIslandOutline.CoastDistance(p),0,0,1);
            }
            map.SetPixels(pixels);map.Apply(false,false);EditorUtility.SetDirty(map);
            var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Ocean.mat");
            material.SetTexture("_CoastMap",map);material.SetVector("_CoastBounds",new Vector4(-100,-135,200,260));EditorUtility.SetDirty(material);
        }

        static void AddSandFringe(UnityEngine.SceneManagement.Scene scene)
        {
            var floors=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>())
                .Where(r=>r.gameObject.activeInHierarchy && r.name.StartsWith("Floor2x2",StringComparison.OrdinalIgnoreCase)
                    && Mathf.Abs(r.bounds.max.y-.05f)<.1f && r.bounds.size.y<1.2f).Select(r=>r.bounds).ToArray();
            if(floors.Length==0)throw new InvalidOperationException("No exterior paving found.");
            // Flood fill only the outside. Pool holes and enclosed courtyards keep their original edges.
            const int size=340;const float step=.5f;const float x0=-80,z0=-65;
            var occupied=new bool[size,size];var exterior=new bool[size,size];var distance=new float[size,size];
            for(int z=0;z<size;z++)for(int x=0;x<size;x++)
            {
                distance[z,x]=100;
            }
            foreach(var b in floors)
            {
                int minX=Mathf.Clamp(Mathf.CeilToInt((b.min.x-x0)/step-.5f),0,size-1),maxX=Mathf.Clamp(Mathf.FloorToInt((b.max.x-x0)/step-.5f),0,size-1);
                int minZ=Mathf.Clamp(Mathf.CeilToInt((b.min.z-z0)/step-.5f),0,size-1),maxZ=Mathf.Clamp(Mathf.FloorToInt((b.max.z-z0)/step-.5f),0,size-1);
                for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)occupied[z,x]=true;
            }
            var queue=new Queue<Vector2Int>();
            void Seed(int x,int z){if(!occupied[z,x]&&!exterior[z,x]){exterior[z,x]=true;queue.Enqueue(new Vector2Int(x,z));}}
            for(int i=0;i<size;i++){Seed(i,0);Seed(i,size-1);Seed(0,i);Seed(size-1,i);}
            var directions=new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
            while(queue.Count>0)
            {
                var p=queue.Dequeue();foreach(var d in directions){var q=p+d;if(q.x>=0&&q.y>=0&&q.x<size&&q.y<size)Seed(q.x,q.y);}
            }
            // Distance to the open sand, using a two-pass chamfer distance transform.
            for(int z=0;z<size;z++)for(int x=0;x<size;x++)if(exterior[z,x])distance[z,x]=0;
            for(int pass=0;pass<2;pass++)for(int iz=0;iz<size;iz++)for(int ix=0;ix<size;ix++)
            {
                int z=pass==0?iz:size-1-iz,x=pass==0?ix:size-1-ix;
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                {
                    int nx=x+dx,nz=z+dz;if(nx<0||nz<0||nx>=size||nz>=size)continue;
                    distance[z,x]=Mathf.Min(distance[z,x],distance[nz,nx]+step*(dx!=0&&dz!=0?1.414214f:1));
                }
            }
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            float At(int x,int z)
            {
                float value=100;
                for(int dz=-1;dz<=0;dz++)for(int dx=-1;dx<=0;dx++)
                    if(x+dx>=0&&z+dz>=0&&x+dx<size&&z+dz<size)value=Mathf.Min(value,distance[z+dz,x+dx]);
                return value;
            }
            for(int z=0;z<size;z++)for(int x=0;x<size;x++)
            {
                if(!occupied[z,x]||distance[z,x]>3.6f)continue;
                int start=vertices.Count;
                foreach(var corner in new[]{new Vector2Int(0,0),new Vector2Int(0,1),new Vector2Int(1,1),new Vector2Int(1,0)})
                {vertices.Add(new Vector3(x0+(x+corner.x)*step,.067f,z0+(z+corner.y)*step));uv.Add(new Vector2(At(x+corner.x,z+corner.y),0));}
                triangles.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
            }
            string path=Folder+"/PavingSandFringe.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
            mesh.name="Paving sand fringe";mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var shader=Shader.Find("Rubber/Shore Sand");if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Sand shader failed.");
            string matPath=Folder+"/PavingSandFringe.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,matPath);}
            var sand=AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Modern Villa/Materials/terrain/Terrrain_SandLayer.terrainlayer");
            material.SetTexture("_BaseMap",sand.diffuseTexture);EditorUtility.SetDirty(material);
            var go=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Windblown sand over paving");
            if(!go){go=new GameObject("Windblown sand over paving");go.AddComponent<MeshFilter>();go.AddComponent<MeshRenderer>();}
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
    }
}
