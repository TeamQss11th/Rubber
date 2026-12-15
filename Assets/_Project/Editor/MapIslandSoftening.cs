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
    public static class MapIslandSoftening
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        const string Report="Docs/MapIslandSoftening";
        const float Height=1.4f;
        static void Progress(string text){File.WriteAllText(Report+"/progress.txt",text);Debug.Log("MAP_SOFTEN: "+text);}

        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying||Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode with no bake running.");
            Directory.CreateDirectory(Report);EditorSceneManager.SaveScene(scene,Report+"/before.unity",true);
            File.Copy(Folder+"/IslandTerrain.asset",Report+"/terrain-before.asset.backup",true);
            var state=scene.GetRootGameObjects().Single(g=>g.name=="Island Elevation State");
            float delta=Height-state.transform.position.y;
            var terrain=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true)).Single(t=>t.name=="Terrain"&&t.gameObject.activeInHierarchy);
            var data=terrain.terrainData;var origin=terrain.transform.position;int n=data.heightmapResolution;
            var heights=data.GetHeights(0,0,n,n);var before=(float[,])heights.Clone();
            float Sample(float[,] map,Vector3 p)
            {
                float fx=Mathf.Clamp01((p.x-origin.x)/data.size.x)*(n-1),fz=Mathf.Clamp01((p.z-origin.z)/data.size.z)*(n-1);
                int x=Mathf.Min(n-2,Mathf.FloorToInt(fx)),z=Mathf.Min(n-2,Mathf.FloorToInt(fz));
                return origin.y+Mathf.Lerp(Mathf.Lerp(map[z,x],map[z,x+1],fx-x),Mathf.Lerp(map[z+1,x],map[z+1,x+1],fx-x),fz-z)*data.size.y;
            }
            Progress("Lowering plateau from "+state.transform.position.y+"m to "+Height+"m and easing the whole beach slope");
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                var p=origin+new Vector3(x/(float)(n-1)*data.size.x,0,z/(float)(n-1)*data.size.z);
                float paving=MapIslandOutline.PavingDistance(p),coast=MapIslandOutline.CoastDistance(p);
                bool preserve=(p.x>=-18&&p.x<=18&&p.z>=-1&&p.z<=31)||(p.x>=24&&p.x<=36&&p.z>=9&&p.z<=29);
                float y;
                if(paving<=0)y=preserve?origin.y+heights[z,x]*data.size.y+delta:Height+.025f;
                else if(MapIslandOutline.RockWeight(p)>.15f)y=Mathf.Lerp(Height+.025f,-4,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.6f,1.0f,coast)));
                else
                {
                    float baseY=coast<=3?Mathf.Lerp(.025f,-1.325f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-3,3,coast)))
                        :Mathf.Lerp(-1.325f,-4,Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,10,coast)));
                    float progress=Mathf.Clamp01(paving/Mathf.Max(.1f,paving-coast));
                    // Spread the reduced rise over the entire beach instead of its inner 72%.
                    y=baseY+Height*(1-Mathf.SmoothStep(0,1,progress));
                }
                heights[z,x]=(y-origin.y)/data.size.y;
            }
            data.SetHeights(0,0,heights);terrain.Flush();EditorUtility.SetDirty(data);
            Progress("Moving architecture and grounding beach objects on the shallower slope");
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root==state||root.GetComponent<Terrain>()||root.GetComponent<Light>()||root.name.StartsWith("Island Ocean")||root.name=="Raised island - ground surface"||root.name=="Raised island - rock edge")continue;
                root.transform.position+=Vector3.up*delta;
            }
            var prefabs=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
                .Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&(!t.parent||!PrefabUtility.IsPartOfPrefabInstance(t.parent.gameObject))).ToArray();
            foreach(var t in prefabs)
            {
                var rs=t.GetComponentsInChildren<Renderer>(true);if(rs.Length==0)continue;
                var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
                t.position+=Vector3.up*(Sample(heights,b.center)-Sample(before,b.center)-delta);
            }
            foreach(var component in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if(!component)continue;var serialized=new SerializedObject(component);var property=serialized.GetIterator();
                while(property.Next(true))
                {
                    if(property.propertyType==SerializedPropertyType.Vector3&&
                        (property.propertyPath.EndsWith(".feet")||property.propertyPath.EndsWith(".approach")||
                        property.propertyPath.StartsWith("spots.Array.data[")&&property.propertyPath.EndsWith(".position")||property.propertyPath=="poolReturnPoint"))
                    {var p=property.vector3Value;p.y+=Sample(heights,p)-Sample(before,p);property.vector3Value=p;}
                    if(component.GetType().Name=="VillaPoolWater"&&property.propertyPath=="bottom")property.floatValue+=delta;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            state.transform.position=Vector3.up*Height;
            Progress("Building irregular faceted rock faces below the ground");
            MapRaisedIsland.BuildGroundSurface(scene,terrain);BuildRockFace(scene);
            Physics.SyncTransforms();
            var pavingCollider=scene.GetRootGameObjects().Single(g=>g.name=="Sketch traced paving").GetComponent<MeshCollider>();
            var sample=new Vector3(2.25f,20,90.25f);
            if(!pavingCollider.Raycast(new Ray(sample,Vector3.down),out var hit,40)||Mathf.Abs(hit.point.y-(Height+.05f))>.02f)
                throw new InvalidOperationException("Lowered floor collider verification failed.");
            var rock=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/RaisedRockEdge.asset");
            if(rock.bounds.max.y>=hit.point.y)throw new InvalidOperationException("Rock must remain below the floor.");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            var ocean=scene.GetRootGameObjects().Single(g=>g.name=="Island Ocean");
            if(Mathf.Abs(ocean.transform.position.y+.65f)>.001f)throw new InvalidOperationException("Ocean level changed.");
            string result=$"OK: plateau=1.4m (was 3.2m), paving collider={hit.point.y:F2}m; shoreline unchanged; gentler full-width beach; irregular rock facets top={rock.bounds.max.y:F2}m below ground.\n";
            foreach(var p in new[]{new Vector3(5,0,-32),new Vector3(15,0,-32),new Vector3(25,0,-32)})
                result+=$"Beach {p}: old={Sample(before,p):F3}m, new={Sample(heights,p):F3}m\n";
            File.WriteAllText(Report+"/result.txt",result);
            Progress("Saved; capturing slope and rock detail");MapRaisedIsland.Preview();MapSketchExact.CapturePlan();Progress("COMPLETE");
        }

        internal static void BuildRockFace(UnityEngine.SceneManagement.Scene scene)
        {
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Raised island - rock edge");if(old)Object.DestroyImmediate(old);
            var boundary=MapIslandOutline.GetPavingBoundary();var vertices=new List<Vector3>();var triangles=new List<int>();
            void Tri(Vector3 a,Vector3 b,Vector3 c){int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);}
            Vector3[] Profile(int index)
            {
                var p=new Vector3(boundary[index].x,0,boundary[index].y);
                float dx=MapIslandOutline.PavingDistance(p+Vector3.right*.2f)-MapIslandOutline.PavingDistance(p-Vector3.right*.2f);
                float dz=MapIslandOutline.PavingDistance(p+Vector3.forward*.2f)-MapIslandOutline.PavingDistance(p-Vector3.forward*.2f);
                var outward=new Vector3(dx,0,dz).normalized;var tangent=Vector3.Cross(Vector3.up,outward);
                float noise=Mathf.Sin(index*1.71f),noise2=Mathf.Sin(index*2.37f+.8f);
                return new[]{p-outward*.45f+Vector3.up*(Height+.015f),
                    p+outward*(.10f+.16f*noise)+tangent*(.15f*noise2)+Vector3.up*(Height-.18f+.06f*noise2),
                    p+outward*(.38f+.27f*noise2)+tangent*(.23f*noise)+Vector3.up*(.18f+.18f*noise),
                    p+outward*(.28f+.2f*noise)+Vector3.up*-1.1f};
            }
            var active=new bool[boundary.Length];
            for(int i=0;i<boundary.Length;i++)
            {
                var midpoint=(boundary[i]+boundary[(i+1)%boundary.Length])*.5f;
                active[i]=MapIslandOutline.RockWeight(new Vector3(midpoint.x,0,midpoint.y))>=.15f;
            }
            for(int i=0;i<boundary.Length;i++)
            {
                int next=(i+1)%boundary.Length;var midpoint=(boundary[i]+boundary[next])*.5f;
                if(!active[i])continue;
                var a=Profile(i);var b=Profile(next);
                var outward=(new Vector3(midpoint.x,0,midpoint.y)-new Vector3(0,0,25)).normalized;
                for(int band=0;band<3;band++)
                {
                    var center=(a[band]+a[band+1]+b[band]+b[band+1])*.25f;
                    if(band>0)center+=outward*(.10f+.08f*Mathf.Sin(i*2.1f+band));
                    Tri(a[band],center,b[band]);Tri(b[band],center,b[band+1]);Tri(b[band+1],center,a[band+1]);Tri(a[band+1],center,a[band]);
                }
                // Close both ends rather than leaving the sea visible through the open rock cross-section.
                if(!active[(i+boundary.Length-1)%boundary.Length])
                {Tri(a[0],a[1],a[2]);Tri(a[0],a[2],a[3]);Tri(a[0],a[2],a[1]);Tri(a[0],a[3],a[2]);}
                if(!active[next])
                {Tri(b[0],b[2],b[1]);Tri(b[0],b[3],b[2]);Tri(b[0],b[1],b[2]);Tri(b[0],b[2],b[3]);}
            }
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/RaisedRockEdge.asset");mesh.Clear();mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=new GameObject("Raised island - rock edge");go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/CoastalRock.mat");go.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
    }
}
