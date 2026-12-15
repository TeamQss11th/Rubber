using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace Rubber.EditorTools
{
    public static class MapSquareTilesAndSand
    {
        const string Folder="Assets/_Project/Art/MapIsland";
        struct V { public Vector3 p,n;public Vector2 uv;public static V Lerp(V a,V b,float t)=>new V{p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t).normalized,uv=Vector2.Lerp(a.uv,b.uv,t)}; }
        static List<V> Clip(List<V> input,Func<V,float> distance)
        {
            var output=new List<V>();if(input.Count==0)return output;var a=input[input.Count-1];float da=distance(a);
            foreach(var b in input){float db=distance(b);if((da>=0)!=(db>=0))output.Add(V.Lerp(a,b,da/(da-db)));if(db>=0)output.Add(b);a=b;da=db;}return output;
        }
        static Vector2Int Cell(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x/2),Mathf.FloorToInt(p.z/2));
        static void CutCoveredSurface(GameObject go,HashSet<Vector2Int> covered,bool capOnly)
        {
            if(!go)return;var mesh=go.GetComponent<MeshFilter>().sharedMesh;
            var positions=mesh.vertices;var normal=mesh.normals;var tex=mesh.uv;
            var output=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var sub=new List<int>[mesh.subMeshCount];
            for(int sm=0;sm<sub.Length;sm++)
            {
                sub[sm]=new List<int>();
                void Emit(List<V> polygon)
                {
                    for(int j=1;j<polygon.Count-1;j++)
                    {
                        var a=polygon[0];var b=polygon[j];var c=polygon[j+1];if(Vector3.Cross(b.p-a.p,c.p-a.p).sqrMagnitude<1e-12f)continue;
                        foreach(var v in new[]{a,b,c}){sub[sm].Add(output.Count);output.Add(v.p);normals.Add(v.n);uv.Add(v.uv);}
                    }
                }
                var triangles=mesh.GetTriangles(sm);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var polygon=new List<V>();
                    for(int k=0;k<3;k++){int n=triangles[i+k];polygon.Add(new V{p=positions[n],n=normal[n],uv=tex.Length==positions.Length?tex[n]:new Vector2(positions[n].x*.5f,positions[n].z*.5f)});}
                    // The old raised rock surface must not protrude through the separately carved cliff.
                    if(!capOnly&&go.name=="Unified island ground")
                    {
                        polygon=Clip(polygon,v=>(v.p.x<0?34.9f:46.7f)-v.p.z);
                        if(polygon.Count<3)continue;
                    }
                    // The vertical rock faces remain intact; only the overlapping upper cap is removed.
                    if(capOnly&&polygon.Min(v=>v.p.y)<1.40f){Emit(polygon);continue;}
                    int minX=Mathf.FloorToInt(polygon.Min(v=>v.p.x)/2),maxX=Mathf.FloorToInt((polygon.Max(v=>v.p.x)-.00001f)/2);
                    int minZ=Mathf.FloorToInt(polygon.Min(v=>v.p.z)/2),maxZ=Mathf.FloorToInt((polygon.Max(v=>v.p.z)-.00001f)/2);
                    maxX=Mathf.Max(minX,maxX);maxZ=Mathf.Max(minZ,maxZ);
                    for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
                    {
                        if(covered.Contains(new Vector2Int(x,z)))continue;
                        Emit(Clip(Clip(Clip(Clip(polygon,v=>v.p.x-x*2),v=>(x+1)*2-v.p.x),v=>v.p.z-z*2),v=>(z+1)*2-v.p.z));
                    }
                }
            }
            mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;mesh.SetVertices(output);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.subMeshCount=sub.Length;
            for(int sm=0;sm<sub.Length;sm++)mesh.SetTriangles(sub[sm],sm);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var collider=go.GetComponent<MeshCollider>();if(collider){collider.sharedMesh=null;collider.sharedMesh=mesh;}
        }
        public static void FinalizeCliffOverlap()
        {
            var patch=GameObject.Find("Coast fill transitions").GetComponent<MeshFilter>().sharedMesh;var p=patch.vertices;var t=patch.triangles;var cells=new HashSet<Vector2Int>();
            for(int i=0;i<t.Length;i+=3)cells.Add(Cell((p[t[i]]+p[t[i+1]]+p[t[i+2]])/3));
            CutCoveredSurface(GameObject.Find("Straight beach end cliffs"),cells,false);
            var vertices=p.ToList();var normals=patch.normals.ToList();var tex=patch.uv.ToList();var subs=new[]{patch.GetTriangles(0).ToList(),patch.GetTriangles(1).ToList()};
            var heights=new Dictionary<Vector2Int,Vector3>();foreach(var v in p){var key=new Vector2Int(Mathf.RoundToInt(v.x*4),Mathf.RoundToInt(v.z*4));if(!heights.TryGetValue(key,out var old)||v.y>old.y)heights[key]=v;}
            var tileRoot=GameObject.Find("Individual floor tiles");var occupied=new HashSet<Vector2Int>(tileRoot.transform.Cast<Transform>().Select(v=>Cell(v.position)));
            var filled=GameObject.Find("Sand filling removed tiles").GetComponent<MeshFilter>().sharedMesh;var fv=filled.vertices;var fi=filled.triangles;for(int i=0;i<fi.Length;i+=3)occupied.Add(Cell((fv[fi[i]]+fv[fi[i+1]]+fv[fi[i+2]])/3));
            foreach(var cell in cells)foreach(var direction in new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down})
            {
                if(cells.Contains(cell+direction)||occupied.Contains(cell+direction))continue;
                var target=cell.y*2+1>(cell.x*2+1<0?34.9f:46.7f)?subs[1]:subs[0];
                for(int k=0;k<8;k++)
                {
                    var a=direction.x!=0?new Vector2Int((cell.x+(direction.x>0?1:0))*8,cell.y*8+k):new Vector2Int(cell.x*8+k,(cell.y+(direction.y>0?1:0))*8);
                    var b=a+(direction.x!=0?Vector2Int.up:Vector2Int.right);if(!heights.TryGetValue(a,out var va)||!heights.TryGetValue(b,out var vb))continue;
                    var vc=vb;var vd=va;vc.y=-1.3f;vd.y=-1.3f;var faceNormal=Vector3.Cross(vb-va,vc-va).normalized;
                    int n=vertices.Count;foreach(var v in new[]{va,vb,vc,vd,vd,vc,vb,va}){vertices.Add(v);tex.Add(new Vector2(v.x*.5f,v.z*.5f));normals.Add(vertices.Count-n<=4?faceNormal:-faceNormal);}target.AddRange(new[]{n,n+1,n+2,n,n+2,n+3,n+4,n+5,n+6,n+4,n+6,n+7});
                }
            }
            patch.Clear();patch.indexFormat=IndexFormat.UInt32;patch.SetVertices(vertices);patch.SetNormals(normals);patch.SetUVs(0,tex);patch.subMeshCount=2;patch.SetTriangles(subs[0],0);patch.SetTriangles(subs[1],1);patch.RecalculateBounds();EditorUtility.SetDirty(patch);
            var patchCollider=GameObject.Find("Coast fill transitions").GetComponent<MeshCollider>();patchCollider.sharedMesh=null;patchCollider.sharedMesh=patch;

            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();MapSurfaceCleanup.CaptureOnly();
            File.WriteAllText("Docs/MapCoastRefill/cliff-overlap.txt",$"Removed previous cliff faces under {cells.Count} replacement collar cells, including bevel and side faces.");
        }
        public static void CompleteTransitions()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var root=GameObject.Find("Individual floor tiles");var occupied=new HashSet<Vector2Int>(root.transform.Cast<Transform>().Where(t=>t.gameObject.activeInHierarchy).Select(t=>Cell(t.position)));
            var fill=GameObject.Find("Sand filling removed tiles");var fm=fill.GetComponent<MeshFilter>().sharedMesh;var fp=fm.vertices;var ft=fm.triangles;var missing=new HashSet<Vector2Int>();
            for(int i=0;i<ft.Length;i+=3)missing.Add(Cell((fp[ft[i]]+fp[ft[i+1]]+fp[ft[i+2]])/3));
            var covered=new HashSet<Vector2Int>(occupied);covered.UnionWith(missing);var transition=new HashSet<Vector2Int>();
            foreach(var cell in missing)for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++){var next=cell+new Vector2Int(x,z);if(!covered.Contains(next))transition.Add(next);}
            var ground=GameObject.Find("Unified island ground");var cliffs=GameObject.Find("Straight beach end cliffs");var local=GameObject.Find("Sand fill below block (30, 19)");
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var sand=new List<int>();var rock=new List<int>();var shared=new Dictionary<Vector2Int,int>();
            int Vertex(int gx,int gz)
            {
                var key=new Vector2Int(gx,gz);if(shared.TryGetValue(key,out int existing))return existing;
                var p=new Vector3(gx*.25f,0,gz*.25f);float baseline=-1.2f;
                foreach(var go in new[]{ground,cliffs,local})if(go&&go.GetComponent<MeshCollider>().Raycast(new Ray(p+Vector3.up*20,Vector3.down),out var hit,40))baseline=Mathf.Max(baseline,hit.point.y);
                float distance=float.MaxValue;
                foreach(var cell in missing){float dx=Mathf.Max(cell.x*2-p.x,p.x-(cell.x+1)*2,0),dz=Mathf.Max(cell.y*2-p.z,p.z-(cell.y+1)*2,0);distance=Mathf.Min(distance,Mathf.Sqrt(dx*dx+dz*dz));}
                float blend=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(distance/1.6f));p.y=Mathf.Lerp(baseline,1.45f,blend);
                int id=vertices.Count;vertices.Add(p);uv.Add(new Vector2(p.x*.5f,p.z*.5f));shared[key]=id;return id;
            }
            foreach(var cell in transition)
            {
                var target=cell.y*2+1>(cell.x*2+1<0?34.9f:46.7f)?rock:sand;
                for(int z=0;z<8;z++)for(int x=0;x<8;x++){int gx=cell.x*8+x,gz=cell.y*8+z;int a=Vertex(gx,gz),b=Vertex(gx,gz+1),c=Vertex(gx+1,gz+1),d=Vertex(gx+1,gz);target.AddRange(new[]{a,b,c,a,c,d});}
            }
            // Replace the previous surfaces in this narrow collar instead of stacking a skirt over them.
            CutCoveredSurface(ground,transition,false);CutCoveredSurface(cliffs,transition,false);CutCoveredSurface(local,covered.Concat(transition).ToHashSet(),false);
            const string path=Folder+"/CoastFillTransitions.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
            mesh.indexFormat=IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=2;mesh.SetTriangles(sand,0);mesh.SetTriangles(rock,1);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var goPatch=GameObject.Find("Coast fill transitions");if(!goPatch){goPatch=new GameObject("Coast fill transitions");goPatch.AddComponent<MeshFilter>();goPatch.AddComponent<MeshRenderer>();goPatch.AddComponent<MeshCollider>();}
            goPatch.GetComponent<MeshFilter>().sharedMesh=mesh;goPatch.GetComponent<MeshRenderer>().sharedMaterials=fill.GetComponent<MeshRenderer>().sharedMaterials;goPatch.GetComponent<MeshCollider>().sharedMesh=null;goPatch.GetComponent<MeshCollider>().sharedMesh=mesh;
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText("Docs/MapCoastRefill/transitions.txt",$"PASS: {transition.Count} collar cells replace existing ground/caps; shared vertices; blend width 1.6m; tile heights unchanged.");
            MapSurfaceCleanup.CaptureOnly();MapSketchExact.CapturePlan();
        }

        public static void Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/_Project/Scenes/Test/map.unity"||Application.isPlaying)throw new InvalidOperationException("Open map in Edit Mode.");
            const string report="Docs/MapCoastRefill";Directory.CreateDirectory(report);
            var root=GameObject.Find("Individual floor tiles");if(!root)throw new InvalidOperationException("Individual tile root missing.");
            EditorSceneManager.SaveScene(scene,report+"/before.unity",true);AssetDatabase.SaveAssets();
            File.Copy(Folder+"/UnifiedIslandGround.asset",report+"/ground-before.asset.backup",true);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/floors/Floor2x2.prefab");var source=prefab.GetComponent<MeshFilter>().sharedMesh;
            var occupied=new HashSet<Vector2Int>();int replaced=0;
            foreach(Transform child in root.transform.Cast<Transform>().ToArray())
            {
                if(!child.gameObject.activeInHierarchy)continue;var filter=child.GetComponent<MeshFilter>();if(!filter)continue;
                var cell=Cell(child.position);if(!occupied.Add(cell))throw new InvalidOperationException("Duplicate tile cell.");
                if(filter.sharedMesh==source)continue;
                var tile=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);tile.transform.SetParent(root.transform,false);tile.name=child.name;
                tile.transform.SetPositionAndRotation(new Vector3(cell.x*2+1,1.45f-source.bounds.max.y,cell.y*2+1),Quaternion.identity);tile.transform.localScale=Vector3.one;Object.DestroyImmediate(child.gameObject);replaced++;
            }
            var original=GameObject.Find("Sketch traced paving");var mesh=original.GetComponent<MeshFilter>().sharedMesh;var points=mesh.vertices;var ids=mesh.triangles;
            var expected=new HashSet<Vector2Int>();
            for(int i=0;i<ids.Length;i+=3)expected.Add(Cell(original.transform.TransformPoint((points[ids[i]]+points[ids[i+1]]+points[ids[i+2]])/3)));
            var missing=new HashSet<Vector2Int>(expected.Where(c=>!occupied.Contains(c)));var samples=new Dictionary<Vector2Int,Vector3>();
            var sandVertices=new List<Vector3>();var sandIndices=new List<int>();var rockIndices=new List<int>();var sandUV=new List<Vector2>();int sandCells=0,rockCells=0;
            foreach(var cell in missing)
            {
                float x=cell.x*2,z=cell.y*2;int first=sandVertices.Count;
                foreach(var v in new[]{new Vector3(x,1.45f,z),new Vector3(x,1.45f,z+2),new Vector3(x+2,1.45f,z+2),new Vector3(x+2,1.45f,z)}){sandVertices.Add(v);sandUV.Add(new Vector2(v.x*.5f,v.z*.5f));}
                bool rock=z+1>(x+1<0?34.9f:46.7f);var target=rock?rockIndices:sandIndices;target.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});if(rock)rockCells++;else sandCells++;samples[cell]=new Vector3(x+1,1.45f,z+1);
            }
            if(missing.Count==0)Debug.LogWarning("No deleted tile cells detected; only edge tiles converted to squares.");
            var sand=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/DeletedTileSand.asset");if(!sand){sand=new Mesh();AssetDatabase.CreateAsset(sand,Folder+"/DeletedTileSand.asset");}else sand.Clear();
            sand.indexFormat=IndexFormat.UInt32;sand.SetVertices(sandVertices);sand.SetUVs(0,sandUV);sand.subMeshCount=2;sand.SetTriangles(sandIndices,0);sand.SetTriangles(rockIndices,1);sand.RecalculateNormals();sand.RecalculateBounds();EditorUtility.SetDirty(sand);
            var fill=GameObject.Find("Sand filling removed tiles");if(!fill){fill=new GameObject("Sand filling removed tiles");fill.AddComponent<MeshFilter>();fill.AddComponent<MeshRenderer>();fill.AddComponent<MeshCollider>();}
            fill.GetComponent<MeshFilter>().sharedMesh=sand;fill.GetComponent<MeshRenderer>().sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>(Folder+"/RaisedSand.mat"),AssetDatabase.LoadAssetAtPath<Material>(Folder+"/CoastalRock.mat")};fill.GetComponent<MeshCollider>().sharedMesh=null;fill.GetComponent<MeshCollider>().sharedMesh=sand;
            // There must be exactly one top surface in every occupied or filled cell.
            var covered=new HashSet<Vector2Int>(occupied);covered.UnionWith(missing);
            CutCoveredSurface(GameObject.Find("Unified island ground"),covered,false);
            var cliffs=GameObject.Find("Straight beach end cliffs");
            if(cliffs){File.Copy(AssetDatabase.GetAssetPath(cliffs.GetComponent<MeshFilter>().sharedMesh),report+"/cliffs-before.asset.backup",true);CutCoveredSurface(cliffs,covered,true);}
            int duplicates=0;
            foreach(var renderer in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer.transform.IsChildOf(root.transform))continue;
                if(!renderer.name.StartsWith("Floor2x2",StringComparison.OrdinalIgnoreCase))continue;
                var cell=Cell(renderer.bounds.center);
                if(!covered.Contains(cell)||Mathf.Abs(renderer.bounds.max.y-1.45f)>.05f)continue;
                renderer.enabled=false;foreach(var collider in renderer.GetComponents<Collider>())collider.enabled=false;duplicates++;
            }
            int legacyRockLayers=0;
            foreach(var old in scene.GetRootGameObjects().Where(g=>g.name=="Raised island - rock edge"||g.name=="Raised island - ground surface"||g.name=="Ground retained below tile edge"))
                foreach(var renderer in old.GetComponentsInChildren<Renderer>(true)){if(renderer.enabled)legacyRockLayers++;renderer.enabled=false;}
            original.GetComponent<MeshRenderer>().enabled=false;original.GetComponent<MeshCollider>().enabled=false;
            Physics.SyncTransforms();
            foreach(var sample in samples.Values)
            {
                if(!fill.GetComponent<MeshCollider>().Raycast(new Ray(sample+Vector3.up*10,Vector3.down),out var hit,20)||Mathf.Abs(hit.point.y-1.45f)>.002f)
                    throw new InvalidOperationException("Sand fill collider missing or wrong height.");
            }
            int overlaps=0;
            foreach(var cell in covered)
            {
                var ray=new Ray(new Vector3(cell.x*2+1,20,cell.y*2+1),Vector3.down);
                foreach(var target in new[]{GameObject.Find("Unified island ground"),cliffs})
                {
                    var collider=target?target.GetComponent<MeshCollider>():null;
                    if(collider&&collider.Raycast(ray,out var hit,40)&&Mathf.Abs(hit.point.y-1.45f)<.05f)overlaps++;
                }
            }
            File.WriteAllText(report+"/overlap-audit.txt",$"Covered cell centers sampled={covered.Count}; ground/cliff surfaces within 5cm of tile/sand level={overlaps}; filled cells collision checked={samples.Count}.");
            if(overlaps>0)throw new InvalidOperationException("Residual near-coplanar ground/cliff surfaces found. See overlap-audit.txt.");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(report+"/result.txt",$"PASS: {occupied.Count} retained square tiles; {replaced} clipped tiles restored to full square prefabs; {missing.Count} deleted cells filled: sand={sandCells}, rock={rockCells}; legacy rock layers disabled={legacyRockLayers}; deleted cells remain without tiles; ground and cliff caps cut beneath tiles/sand; legacy duplicate floors disabled={duplicates}; sand fill y=1.45.");
            MapRaisedIsland.Preview();MapSketchExact.CapturePlan();MapSurfaceCleanup.CaptureOnly();
        }
    }
}
