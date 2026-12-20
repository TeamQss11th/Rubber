using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    public static class FinduckTerrainBase
    {
        const string Source = "Assets/_Project/Scenes/Test/map.unity";
        const string Output = "Assets/_Project/Scenes/Test/Finduck Terrain Base.unity";
        const string Art = "Assets/_Project/Art/MapIsland/";
        const string MeshPath = Art + "FinduckTerrainSurface.asset";
        const int X0=-90,Z0=-115,Width=209,Depth=225;
        internal static List<Vector2> Curve(params Vector2[] stops){
            var result=new List<Vector2>();
            for(int i=0;i<stops.Length-1;i++){
                var a=stops[Math.Max(0,i-1)];var b=stops[i];var c=stops[i+1];var d=stops[Math.Min(stops.Length-1,i+2)];
                for(int j=0;j<10;j++){float t=j*.1f;result.Add(.5f*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t));}
            }
            result.Add(stops[stops.Length-1]);
            return result;
        }
        static float Segment(Vector2 p,Vector2 a,Vector2 b){
            var d=b-a;
            if(d.sqrMagnitude<.000001f)return Vector2.Distance(p,a);
            return Vector2.Distance(p,a+d*Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude));
        }
        static float TerraceDistance(Vector2 p,Vector2[] terrace){
            bool inside=false;
            float distance=200f;
            for(int i=0;i<terrace.Length;i++){
                var a=terrace[i];
                var b=terrace[(i+1)%terrace.Length];
                if((a.y>p.y)!=(b.y>p.y) && p.x<a.x+(p.y-a.y)*(b.x-a.x)/(b.y-a.y))inside=!inside;
                distance=Mathf.Min(distance,Segment(p,a,b));
            }
            return inside?-distance:distance;
        }
        static float[] WalkRadii(FinduckTerrainSettings.Route route,int count){
            var radii=new float[count];
            float Scale(int i)=>route.widthScale!=null && i<route.widthScale.Length &&
                route.widthScale[i]>0 ? Mathf.Clamp(route.widthScale[i],.6f,1.6f):1;
            for(int i=0;i<count;i++){
                float t=i*(route.points.Length-1f)/(count-1);
                int k=Mathf.FloorToInt(t);
                radii[i]=Mathf.Max(.75f,route.width*.5f*Mathf.SmoothStep(Scale(k),Scale(k+1),t-k));
            }
            return radii;
        }
        static float Walk(Vector2 p,List<Vector2> route,float[] radius){
            float distance=200f;
            for(int k=1;k<route.Count;k++){
                var d=route[k]-route[k-1];
                float t=Mathf.Clamp01(Vector2.Dot(p-route[k-1],d)/Mathf.Max(.000001f,d.sqrMagnitude));
                distance=Mathf.Min(distance,Vector2.Distance(p,route[k-1]+d*t)-Mathf.Lerp(radius[k-1],radius[k],t));
            }
            return distance;
        }
        [MenuItem("Tools/Finduck/Create terrain base copy")]
        public static void Build(){
            if(Application.isPlaying||File.Exists(Output)||File.Exists(MeshPath))throw new InvalidOperationException("Terrain output already exists or Editor is playing.");
            if(!AssetDatabase.CopyAsset(Source,Output))throw new IOException(Output);
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.OpenScene(Output,OpenSceneMode.Additive);
            try{
                SceneManager.SetActiveScene(scene);
                Physics.SyncTransforms();
                PreparePool(scene);
                var mesh=Surface(scene);
                AssetDatabase.CreateAsset(mesh,MeshPath);
                var ground=new GameObject("Island terrain - lawns, rock and promenade");
                ground.AddComponent<MeshFilter>().sharedMesh=mesh;
                ground.AddComponent<MeshRenderer>().sharedMaterials=SurfaceMaterials();
                UpdateOcean(scene);
                ground.AddComponent<MeshCollider>().sharedMesh=mesh;
                ground.isStatic=true;
                if(!EditorSceneManager.SaveScene(scene))throw new IOException(Output);
                Debug.Log("Finduck terrain: "+mesh.vertexCount+" vertices, bounds "+mesh.bounds);
            } finally{SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
        }
        internal static Material[] SurfaceMaterials(){
            Material Finish(string name,string template,Color tint){
                string path=Art+name+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(mat)return mat;
                mat=new Material(AssetDatabase.LoadAssetAtPath<Material>(Art+template+".mat"));
                mat.SetColor("_BaseColor",tint);
                AssetDatabase.CreateAsset(mat,path);
                return mat;
            }
            var meadow=Finish("IslandMeadow","GardenTurf",new Color(1.65f,2.05f,1.05f));
            var rock=AssetDatabase.LoadAssetAtPath<Material>(Art+"CoastalRock.mat");
            var walk=Finish("IslandPromenade","RaisedSand",new Color(.84f,.79f,.71f));
            var sand=AssetDatabase.LoadAssetAtPath<Material>(Art+"RaisedSand.mat");
            var edge=Finish("MeadowEdges","IslandMeadow",meadow.GetColor("_BaseColor"));
            edge.shader=AssetDatabase.LoadAssetAtPath<Shader>(Art+"MeadowEdges.shader");
            edge.SetTexture("_Sand",sand.GetTexture("_BaseMap"));
            edge.SetColor("_RockTint",rock.GetColor("_BaseColor"));
            edge.SetColor("_WalkTint",walk.GetColor("_BaseColor"));
            EditorUtility.SetDirty(edge);
            return new[]{edge,rock,walk,sand};
        }
        // Filter the coastline along its tangent before shaping the sandy bay. The
        // two ends blend back into the existing shore instead of cutting a strip off.
        sealed class BeachProfile
        {
            const int Count=360;
            readonly float[] shore=new float[Count];
            readonly float[] outer=new float[Count];
            static readonly Vector2 Center=new Vector2(0,12);
            readonly float[] sandWeight=new float[Count];
            public Vector2 Direction(int i){
                float angle=i*2*Mathf.PI/Count;
                return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            }
            public Vector2 Edge(int i)=>Center+Direction(i)*shore[i];
            public bool Rock(int i){
                var p=Edge(i);
                // Limits used to build Straight beach end cliffs and West coastal rock outcrop.
                return p.y >= (p.x<0?34.9f:46.7f) || (i>=155 && i<=268);
            }
            public BeachProfile(Texture2D distance,Vector4 box){
                for(int i=0;i<Count;i++){
                    float angle=i*Mathf.PI*2/Count;
                    var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    float lo=0,hi=150;
                    for(int n=0;n<14;n++){
                        float r=(lo+hi)*.5f;var p=Center+dir*r;
                        if(distance.GetPixelBilinear((p.x-box.x)/box.z,(p.y-box.y)/box.w).r<0)lo=r;else hi=r;
                    }
                    shore[i]=(lo+hi)*.5f;
                }
                for(int i=0;i<Count;i++){
                    float sum=0,weights=0;
                    for(int k=-16;k<=16;k++){
                        float w=Mathf.Exp(-k*k/90f);sum+=w*shore[(i+k+Count)%Count];weights+=w;
                    }
                    int gap=0;
                    while(gap<16 && !Rock((i+gap)%Count) && !Rock((i-gap+Count)%Count))gap++;
                    float strength=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,16,gap));
                    sandWeight[i]=strength;
                    float eastTip=Mathf.DeltaAngle(i,-5f)/24f;
                    float widening=13.5f-10.5f*Mathf.Exp(-eastTip*eastTip);
                    outer[i]=Mathf.Lerp(shore[i],sum/weights+widening,strength);
                }
                // Filter along the finished beach, pinning both ends at the rock face.
                var radii=(float[])outer.Clone();
                for(int i=0;i<Count;i++){
                    float sum=0,weight=0;
                    for(int k=-6;k<=6;k++){
                        float w=7-Mathf.Abs(k);
                        sum+=radii[(i+k+Count)%Count]*w;
                        weight+=w;
                    }
                    outer[i]=Mathf.Lerp(radii[i],sum/weight,Mathf.Clamp01(sandWeight[i]*4));
                }
            }
            public void Sample(float x,float z,out float extension,out float depth,out float strength){
                var d=new Vector2(x,z)-Center;float angle=Mathf.Atan2(d.y,d.x);
                float index=Mathf.Repeat(angle*Count/(2*Mathf.PI),Count);
                int i=(int)index,j=(i+1)%Count;float t=index-i;
                float radius=Mathf.Lerp(outer[i],outer[j],t);
                extension=radius-Mathf.Lerp(shore[i],shore[j],t);
                depth=radius-d.magnitude;strength=Mathf.Lerp(sandWeight[i],sandWeight[j],t);
            }
        }
        static void JoinCliffRim(Scene scene,BeachProfile profile){
            var rocks=scene.GetRootGameObjects().Where(g=>g.name=="West coastal rock outcrop" || g.name=="Straight beach end cliffs")
                .SelectMany(g=>g.GetComponentsInChildren<MeshCollider>()).ToArray();
            if(rocks.Length==0)throw new InvalidOperationException("Original cliff colliders are missing.");
            var vertices=new List<Vector3>();var triangles=new List<int>();
            for(int i=0;i<360;i++){
                var edge=profile.Edge(i);var direction=profile.Direction(i);
                Vector2 lip=edge-direction;float crest=1.45f;
                for(float offset=4;offset>=-12;offset-=.25f){
                    var p=edge+direction*offset;
                    var ray=new Ray(new Vector3(p.x,7,p.y),Vector3.down);
                    var hits=rocks.Select(c=>c.Raycast(ray,out var h,10)?h.point.y:-10).Max();
                    if(hits<1.05f)continue;
                    lip=p;crest=hits;break;
                }
                var toe=edge+direction*.25f;
                if(Vector2.Dot(toe-lip,direction)<.65f)toe=lip+direction*.65f;
                Vector3 At(Vector2 q,float y)=>new Vector3(q.x,y,q.y);
                // Vary the bedding along the coast while retaining the surveyed foot.
                float strata=Mathf.PerlinNoise(edge.x*.13f+18,edge.y*.13f+29);
                float bench=Mathf.Lerp(.14f,.62f,strata);
                float cap=crest+.12f+.34f*strata;
                vertices.Add(At(lip-direction*1.8f,crest-.15f));
                vertices.Add(At(lip+direction*.13f,cap));
                vertices.Add(At(Vector2.Lerp(lip,toe,.32f),Mathf.Lerp(crest,bench,.78f)));
                vertices.Add(At(Vector2.Lerp(lip,toe,.38f+.34f*strata),bench));
                vertices.Add(At(Vector2.Lerp(lip,toe,.82f),-.32f+.13f*Mathf.Sin(i*.75f)));
                vertices.Add(At(toe,-1.35f));
            }
            for(int i=0;i<360;i++){
                if(!profile.Rock(i))continue;
                int a=i*6,b=((i+1)%360)*6;
                for(int k=0;k<5;k++){triangles.AddRange(new[]{a+k,b+k,a+k+1,b+k,b+k+1,a+k+1});}
            }
            const string file=Art+"TerrainBaseCliffJoin.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(file);
            if(!mesh){mesh=new Mesh{name="Coastal cliff joins"};AssetDatabase.CreateAsset(mesh,file);}
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var go=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Coastal cliff joins");
            if(!go){go=new GameObject("Coastal cliff joins",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));SceneManager.MoveGameObjectToScene(go,scene);}
            go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"CoastalRock.mat");
            go.GetComponent<MeshCollider>().sharedMesh=mesh;
        }
        static void UpdateOcean(Scene scene){
            var renderer=scene.GetRootGameObjects().Single(g=>g.name=="Island Ocean").GetComponent<Renderer>();
            var original=AssetDatabase.LoadAssetAtPath<Material>(Art+"Ocean.mat");
            var source=(Texture2D)original.GetTexture("_CoastMap");
            var tex=new Texture2D(source.width,source.height,TextureFormat.RFloat,false,true){name="Widened shore distance",wrapMode=TextureWrapMode.Clamp};
            var pixels=source.GetPixels();var bounds=original.GetVector("_CoastBounds");
            var profile=new BeachProfile(source,bounds);
            JoinCliffRim(scene,profile);
            for(int j=0;j<tex.height;j++)for(int i=0;i<tex.width;i++){
                profile.Sample(bounds.x+(i+.5f)*bounds.z/tex.width,bounds.y+(j+.5f)*bounds.w/tex.height,out _,out float depth,out float strength);
                int k=j*tex.width+i;pixels[k].r=Mathf.Lerp(pixels[k].r,-depth,Mathf.SmoothStep(0,1,strength*5));
            }
            tex.SetPixels(pixels);tex.Apply();
            const string path=Art+"WidenedCoast.asset";
            var old=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(old){EditorUtility.CopySerialized(tex,old);UnityEngine.Object.DestroyImmediate(tex);tex=old;}else AssetDatabase.CreateAsset(tex,path);
            const string oceanPath=Art+"TerrainBaseOcean.mat";
            var ocean=AssetDatabase.LoadAssetAtPath<Material>(oceanPath);
            if(!ocean){ocean=new Material(original);AssetDatabase.CreateAsset(ocean,oceanPath);}
            ocean.SetTexture("_CoastMap",tex);EditorUtility.SetDirty(ocean);renderer.sharedMaterial=ocean;
        }
        internal static bool Shifted(Scene scene)=>scene.IsValid() && scene.isLoaded &&
            scene.GetRootGameObjects().Any(g=>g.name=="PoolLevel" && Mathf.Abs(g.transform.position.x+12)<.06f);

        [MenuItem("Tools/Finduck/Set villa back 10m")]
        public static void SetBack(){
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=Output || Application.isPlaying || Shifted(scene))
                throw new InvalidOperationException("Expected original Terrain Base in edit mode.");
            var roots=scene.GetRootGameObjects();
            Transform Root(string name)=>roots.Single(g=>g.name==name).transform;
            if(Mathf.Abs(Root("BuildingD").position.x)>.06f || Mathf.Abs(Root("PoolLevel").position.x+2)>.06f)
                throw new InvalidOperationException("Unexpected villa position.");
            var tiles=Root("Individual floor tiles").Cast<Transform>().Where(t=>{
                var p=t.position;
                return t.name.StartsWith("Floor2x2 (") && p.x>-24 && p.x<-14 && p.z>0 && p.z<18;
            }).ToArray();
            if(tiles.Length!=45)throw new InvalidOperationException("Pool tile grid changed.");
            var moving=new HashSet<Transform>(new[]{"Floor","BuildingD","PoolLevel","FloorLevelTerrace",
                "Plants","FireBox","PavillonC","LoungeArea","Front Area","Cameras","Foliage",
                "CarpetA","CarpetA (1)","CarpetB","Orange","Peach","Apple","VaseB",
                "APV - terrace and pool","APV - villa interior","Beach Villa - Walkthrough",
                "Beach Villa - Pool Lounge Detail"}.Select(Root));
            var revision=Root("Beach Villa - Layout Revision");
            moving.Add(revision.Find("Original pool deck junction"));
            foreach(var group in new[]{revision.Find("Interior living and reading details"),
                revision.Find("Inspected finishing details"),Root("Beach Villa - Ground Repair"),
                Root("Beach Villa - Expanded Grounds").Find("Furniture and lived-in details")}){
                foreach(Transform t in group){
                    var p=t.position;
                    if(!t.name.StartsWith("Floor2x2") && p.x>=-18 && p.x<=18 && p.z>=-9 && p.z<=32)
                        moving.Add(t);
                }
            }
            var surface=Root("Island terrain - lawns, rock and promenade");
            var ground=Root("Unified island ground");
            var settings=AssetDatabase.LoadAssetAtPath<FinduckTerrainSettings>(FinduckTerrainSettings.SetbackPath);
            if(!settings){
                settings=UnityEngine.Object.Instantiate(FinduckTerrainSettings.Load());
                settings.TraceWalks();
                AssetDatabase.CreateAsset(settings,FinduckTerrainSettings.SetbackPath);
            }
            Undo.IncrementCurrentGroup();
            int groupId=Undo.GetCurrentGroup();
            try{
                void Move(Transform t,float dx){
                    Undo.RecordObject(t,"Villa setback");
                    t.position+=Vector3.right*dx;
                    if(PrefabUtility.IsPartOfPrefabInstance(t))PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                foreach(var t in moving)Move(t,-10);
                // Reuse five full rows to close the exposed end of the old pool.
                foreach(var t in tiles)Move(t,12);
                foreach(var t in new[]{ground,surface}){
                    Undo.RecordObject(t.GetComponent<MeshFilter>(),"Setback mesh");
                    Undo.RecordObject(t.GetComponent<MeshCollider>(),"Setback collider");
                }
                PreparePool(scene);
                ClearSetbackBasin(scene);
                var mesh=Surface(scene,settings);
                const string path=Art+"SetbackSurface.asset";
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!saved){saved=mesh;AssetDatabase.CreateAsset(saved,path);}
                else{Undo.RegisterCompleteObjectUndo(saved,"Update setback");EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);}
                surface.GetComponent<MeshFilter>().sharedMesh=saved;
                surface.GetComponent<MeshCollider>().sharedMesh=saved;
                Physics.SyncTransforms();
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(groupId);
                Selection.activeObject=settings;
                SceneView.RepaintAll();
            }catch{Undo.FlushUndoRecordObjects();Undo.RevertAllDownToGroup(groupId);throw;}
        }
        internal static void ClearSetbackBasin(Scene scene){
            if(!Shifted(scene))throw new InvalidOperationException("Expected shifted pool.");
            var roots=scene.GetRootGameObjects();
            var terrain=roots.Single(g=>g.name=="Terrain");
            var collider=terrain.GetComponent<TerrainCollider>();
            if(!collider)throw new InvalidOperationException("Expected TerrainCollider: "+terrain.GetComponent<Collider>()?.GetType());
            const string path=Art+"SetbackTerrain.asset";
            var data=AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if(!data){
                data=UnityEngine.Object.Instantiate(collider.terrainData);
                var floor=roots.Single(g=>g.name=="PoolLevel").GetComponentsInChildren<Renderer>()
                    .Where(r=>r.name.StartsWith("PoolBottom")).ToArray();
                var b=floor[0].bounds;
                foreach(var r in floor)b.Encapsulate(r.bounds);
                var origin=terrain.transform.position;
                var step=data.heightmapScale;
                int x=Mathf.FloorToInt((b.min.x-origin.x)/step.x);
                int z=Mathf.FloorToInt((b.min.z-origin.z)/step.z);
                int w=Mathf.CeilToInt((b.max.x-origin.x)/step.x)-x+1;
                int h=Mathf.CeilToInt((b.max.z-origin.z)/step.z)-z+1;
                var heights=data.GetHeights(x,z,w,h);
                float bottom=(b.min.y-.1f-origin.y)/data.size.y;
                for(int j=0;j<h;j++)for(int i=0;i<w;i++)heights[j,i]=Mathf.Min(heights[j,i],bottom);
                data.SetHeights(x,z,heights);
                AssetDatabase.CreateAsset(data,path);
            }
            var visual=terrain.GetComponent<Terrain>();
            Undo.RecordObject(collider,"Lower ground under pool");
            if(visual){Undo.RecordObject(visual,"Lower ground under pool");visual.terrainData=data;}
            collider.terrainData=data;
            Physics.SyncTransforms();
        }
        static void PreparePool(Scene scene){
            var roots=scene.GetRootGameObjects();
            var pool=roots.Single(g=>g.name=="PoolLevel");
            var floor=pool.GetComponentsInChildren<Renderer>().Where(r=>r.name.StartsWith("PoolBottom")).ToArray();
            if(floor.Length==0)throw new InvalidOperationException("Pool bottom missing.");
            var bounds=floor[0].bounds;
            foreach(var tile in floor)bounds.Encapsulate(tile.bounds);

            // Recess only the terrain copy under the basin. Keep the original island asset intact.
            var ground=roots.Single(g=>g.name=="Unified island ground");
            var filter=ground.GetComponent<MeshFilter>();
            string bedPath=Art+(Shifted(scene)?"SetbackPoolBed.asset":"TerrainBasePoolBed.asset");
            if(AssetDatabase.GetAssetPath(filter.sharedMesh)!=bedPath){
                var bed=UnityEngine.Object.Instantiate(Shifted(scene)?
                    AssetDatabase.LoadAssetAtPath<Mesh>(Art+"UnifiedIslandGround.asset"):filter.sharedMesh);
                var points=bed.vertices;
                for(int i=0;i<points.Length;i++){
                    var world=ground.transform.TransformPoint(points[i]);
                    if(world.x<bounds.min.x-.45f || world.x>bounds.max.x+.45f ||
                       world.z<bounds.min.z-.45f || world.z>bounds.max.z+.45f)continue;
                    world.y=Mathf.Min(world.y,bounds.min.y-.05f);
                    points[i]=ground.transform.InverseTransformPoint(world);
                }
                bed.vertices=points;
                bed.RecalculateNormals();
                bed.RecalculateBounds();
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(bedPath);
                if(saved){
                    EditorUtility.CopySerialized(bed,saved);
                    UnityEngine.Object.DestroyImmediate(bed);
                }else{
                    saved=bed;
                    AssetDatabase.CreateAsset(saved,bedPath);
                }
                filter.sharedMesh=saved;
                ground.GetComponent<MeshCollider>().sharedMesh=saved;
            }

            // Fit the estate's original L-shaped water surface to the existing pool root.
            const string waterPath=Art+"TerrainBaseBasin.asset";
            var water=pool.GetComponent<MeshFilter>();
            if(water && AssetDatabase.GetAssetPath(water.sharedMesh)!=waterPath)
                throw new InvalidOperationException("PoolLevel already has a custom surface.");
            if(!water)water=pool.AddComponent<MeshFilter>();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"VillaBasinSurface.obj").GetComponentInChildren<MeshFilter>().sharedMesh;
            var basin=AssetDatabase.LoadAssetAtPath<Mesh>(waterPath);
            if(!basin){
                basin=UnityEngine.Object.Instantiate(source);
                AssetDatabase.CreateAsset(basin,waterPath);
            }
            var center=new Vector3(bounds.center.x,1.48f,bounds.center.z);
            float scale=bounds.size.x/source.bounds.size.x;
            basin.vertices=source.vertices.Select(v=>pool.transform.InverseTransformPoint(center+(v-source.bounds.center)*scale)).ToArray();
            basin.RecalculateBounds();
            EditorUtility.SetDirty(basin);
            water.sharedMesh=basin;
            var renderer=pool.GetComponent<MeshRenderer>();
            if(!renderer)renderer=pool.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/VillaEstate/Pool water prototype.mat");
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            Physics.SyncTransforms();
        }

        [MenuItem("Tools/Finduck/Refine terrain base shoreline")]
        public static void Refine(){
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=Output||scene.isDirty||Application.isPlaying)throw new InvalidOperationException("Open the saved terrain base in Edit Mode.");
            var ground=scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade");
            PreparePool(scene);
            var mesh=Surface(scene);var saved=ground.GetComponent<MeshFilter>().sharedMesh;
            if(AssetDatabase.GetAssetPath(saved)!=(Shifted(scene)?Art+"SetbackSurface.asset":MeshPath))
                throw new InvalidOperationException("Unexpected surface asset");
            saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.uv=mesh.uv;
            saved.normals=mesh.normals;saved.colors32=mesh.colors32;saved.subMeshCount=mesh.subMeshCount;
            for(int i=0;i<mesh.subMeshCount;i++)saved.SetTriangles(mesh.GetTriangles(i),i);
            saved.RecalculateBounds();UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);
            ground.GetComponent<MeshFilter>().sharedMesh=saved;
            var collider=ground.GetComponent<MeshCollider>();collider.sharedMesh=null;collider.sharedMesh=saved;
            ground.GetComponent<MeshRenderer>().sharedMaterials=SurfaceMaterials();UpdateOcean(scene);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }

        struct Sample {public Vector3 point; public Vector4 field; public float bluff;}
        static List<Sample> Clip(List<Sample> input,int axis,float sign,bool joinLand=false){
            var output=new List<Sample>();if(input.Count==0)return output;
            var a=input[input.Count-1];float da=sign*a.field[axis];
            foreach(var b in input){
                float db=sign*b.field[axis];
                if((da>0)!=(db>0)){
                    float t=da/(da-db);
                    var point=Vector3.Lerp(a.point,b.point,t);
                    var field=Vector4.Lerp(a.field,b.field,t);
                    if(joinLand)point.y=field.z;
                    output.Add(new Sample{point=point,field=field,bluff=Mathf.Lerp(a.bluff,b.bluff,t)});
                }
                if(db>0)output.Add(b);a=b;da=db;
            }
            return output;
        }
        static float PlazaSandEdge(float x,float z){
            float offset=x-55f;
            float bend=Mathf.Max(0,offset-3f);
            return z-39f-.6f*offset-.104f*offset*offset+.095f*bend*bend;
        }
        static float RoundedUnion(float a,float b,float radius){
            float overlap=Mathf.Max(radius-Mathf.Abs(a-b),0);
            return Mathf.Min(a,b)-overlap*overlap/(4*radius);
        }
        internal static void ApplySettings(FinduckTerrainSettings settings){
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=Output || Application.isPlaying)
                throw new InvalidOperationException("Open Finduck Terrain Base in Edit Mode.");
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(Shifted(scene)?Art+"SetbackSurface.asset":MeshPath);
            var ground=scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade");
            var collider=ground.GetComponent<MeshCollider>();
            if(!saved || ground.GetComponent<MeshFilter>().sharedMesh!=saved || collider.sharedMesh!=saved)
                throw new InvalidOperationException("Unexpected terrain mesh or collider.");
            Physics.SyncTransforms();
            var mesh=Surface(scene,settings);
            try{
                Undo.RegisterCompleteObjectUndo(saved,"Apply Finduck terrain");
                saved.Clear();
                saved.indexFormat=mesh.indexFormat;
                saved.vertices=mesh.vertices;
                saved.uv=mesh.uv;
                saved.normals=mesh.normals;
                saved.colors32=mesh.colors32;
                saved.subMeshCount=mesh.subMeshCount;
                for(int i=0;i<mesh.subMeshCount;i++)saved.SetTriangles(mesh.GetTriangles(i),i);
                saved.RecalculateBounds();
                collider.sharedMesh=null;
                collider.sharedMesh=saved;
                EditorUtility.SetDirty(saved);
                if(Shifted(scene)){
                    if(settings.resortFloors)LevelWalks(settings,collider);
                    FinduckResortFloors.Update(scene,settings,collider);
                }
                SceneView.RepaintAll();
            }finally{UnityEngine.Object.DestroyImmediate(mesh);}
        }

        // Cut a level bed after the last rock and shoreline edits, before laying paving.
        // Join each branch at the elevation of its parent walk.
        static void LevelWalks(FinduckTerrainSettings settings,MeshCollider ground){
            var mesh=ground.sharedMesh;
            var vertices=mesh.vertices;
            var normals=mesh.normals;
            var changed=new HashSet<int>();
            var beds=new List<(Vector2 a,Vector2 d,float r0,float r1,float y0,float y1)>();
            (float edge,float height) Project(Vector2 p){
                float best=10,y=0;
                foreach(var s in beds){
                    float t=Mathf.Clamp01(Vector2.Dot(p-s.a,s.d)/Mathf.Max(.00001f,s.d.sqrMagnitude));
                    float edge=(p-s.a-t*s.d).magnitude-Mathf.Lerp(s.r0,s.r1,t);
                    if(edge>=best)continue;
                    best=edge;
                    y=Mathf.Lerp(s.y0,s.y1,t);
                }
                return (best,y);
            }
            float Height(Vector2 p){
                if(TerraceDistance(p,settings.terrace)<=0)return 1.45f;
                var bed=Project(p);
                if(bed.edge<.5f)return bed.height;
                if(!ground.Raycast(new Ray(new Vector3(p.x,20,p.y),Vector3.down),out var hit,25))
                    throw new InvalidOperationException("No path surface at "+p);
                return hit.point.y;
            }
            foreach(var route in settings.routes.Where(r=>r.enabled && r.name!="Sand access")
                .OrderBy(r=>r.name=="Pool gate" || r.name=="Rock lookout" || r.name=="Garden rise")){
                var line=Curve(route.points);
                var radius=WalkRadii(route,line.Count);
                var chain=new float[line.Count];
                for(int i=1;i<line.Count;i++)chain[i]=chain[i-1]+Vector2.Distance(line[i],line[i-1]);
                // Split the long walks at the lookout and pool junctions. Hold
                // junctions flat, then ease into a constant longitudinal grade.
                var stops=new List<int>{0};
                for(int i=10;i<line.Count-1;i+=10)
                    if(settings.routes.Any(r=>r.enabled && r!=route &&
                        (r.points[0]==line[i] || r.points.Last()==line[i])))stops.Add(i);
                stops.Add(line.Count-1);
                var elevations=stops.Select(i=>Height(line[i])).ToArray();
                for(int k=1;k<stops.Count;k++){
                    int a=stops[k-1],b=stops[k];
                    float run=chain[b]-chain[a];
                    // Reach the monument apron before the front edge of its plinth.
                    if(route.name=="Rock lookout" && b==line.Count-1)
                        run-=Mathf.Min(13f,run*.45f);
                    float ease=Mathf.Min(5,run*.25f);
                    float Grade(int i){
                        float x=Mathf.Min(run,chain[i]-chain[a]);
                        float t=x<ease ? x*x/(2*ease) : x>run-ease ?
                            run-ease-(run-x)*(run-x)/(2*ease) : x-ease*.5f;
                        return Mathf.Lerp(elevations[k-1],elevations[k],t/(run-ease));
                    }
                    for(int i=a;i<b;i++)
                        beds.Add((line[i],line[i+1]-line[i],radius[i],radius[i+1],Grade(i),Grade(i+1)));
                }
            }
            for(int i=0;i<vertices.Length;i++){
                var v=vertices[i];
                var p=new Vector2(v.x,v.z);
                var bed=Project(p);
                if(bed.edge>=4 || v.y<1 || TerraceDistance(p,settings.terrace)<=0)continue;
                float weight=1-Mathf.SmoothStep(0,1,(bed.edge-.65f)/3.35f);
                float y=Mathf.Lerp(v.y,bed.height,weight);
                if(Mathf.Abs(y-v.y)<.00001f)continue;
                vertices[i].y=y;
                changed.Add(i);
            }
            mesh.vertices=vertices;
            mesh.RecalculateNormals();
            var fresh=mesh.normals;
            foreach(int i in changed)normals[i]=fresh[i];
            mesh.normals=normals;
            mesh.RecalculateBounds();
            ground.sharedMesh=null;
            ground.sharedMesh=mesh;
            EditorUtility.SetDirty(mesh);
        }

        [MenuItem("Tools/Finduck/Level Review Walks")]
        internal static void LevelReview(){
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/Finduck Environment Review.unity" || Application.isPlaying)
                throw new InvalidOperationException("Open Finduck Environment Review in Edit Mode.");
            var roots=scene.GetRootGameObjects();
            var ground=roots.Single(g=>g.name=="Island terrain - lawns, rock and promenade");
            var floor=roots.Single(g=>g.name=="Villa terraces - limestone and timber").GetComponent<MeshFilter>();
            var filter=ground.GetComponent<MeshFilter>();
            var collider=ground.GetComponent<MeshCollider>();
            var layout=FinduckTerrainSettings.Load();
            var source=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"SetbackSurface.asset");
            const string target=Art+"ReviewWalkSurface.asset";
            var copy=AssetDatabase.LoadAssetAtPath<Mesh>(target);
            if(!source || filter.sharedMesh!=collider.sharedMesh ||
                (filter.sharedMesh!=source && filter.sharedMesh!=copy))
                throw new InvalidOperationException("Unexpected review surface.");
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[]{filter,collider,floor},"Level review paths");
            if(!copy){
                copy=UnityEngine.Object.Instantiate(source);
                AssetDatabase.CreateAsset(copy,target);
            }else{
                Undo.RegisterCompleteObjectUndo(copy,"Level review paths");
                EditorUtility.CopySerialized(source,copy);
            }
            filter.sharedMesh=collider.sharedMesh=copy;
            LevelWalks(layout,collider);
            AssetDatabase.SaveAssetIfDirty(copy);
            floor.sharedMesh=FinduckResortFloors.ReviewPaving(layout,collider);
            EditorSceneManager.MarkSceneDirty(scene);
            SceneView.RepaintAll();
        }

        internal static Mesh Surface(Scene scene,FinduckTerrainSettings settings=null){
            if(!settings)settings=FinduckTerrainSettings.Load();
            settings.ValidateLayout();
            var roots=scene.GetRootGameObjects();
            var names=new HashSet<string>{"Individual floor tiles","Unified island ground","West coastal rock outcrop","Sand filling removed tiles","Coast fill transitions","Terrain","Sand around cliff foot"};
            var obstacles=roots.Where(g=>!names.Contains(g.name)).SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>()).Where(r=>r.enabled && r.bounds.max.y>1.65f && r.bounds.size.x<40 && r.bounds.size.z<40).Select(r=>r.bounds).ToArray();
            var obstacleDistance=new float[Width,Depth];
            for(int i=0;i<Width;i++)for(int j=0;j<Depth;j++)obstacleDistance[i,j]=8;
            foreach(var b in obstacles){
                for(int i=Mathf.Max(0,Mathf.FloorToInt(b.min.x-X0-8));i<Mathf.Min(Width,b.max.x-X0+9);i++)
                for(int j=Mathf.Max(0,Mathf.FloorToInt(b.min.z-Z0-8));j<Mathf.Min(Depth,b.max.z-Z0+9);j++){
                    var p=new Vector3(X0+i,b.center.y,Z0+j);
                    obstacleDistance[i,j]=Mathf.Min(obstacleDistance[i,j],Mathf.Sqrt(b.SqrDistance(p)));
                }
            }
            var heights=new float[Width,Depth];var shore=new float[Width,Depth];
            var cliffHeights=new float[Width,Depth];
            for(int i=0;i<Width;i++)for(int j=0;j<Depth;j++){
                var hits=Physics.RaycastAll(new Vector3(X0+i,12,Z0+j),Vector3.down,18,~0,QueryTriggerInteraction.Ignore);
                cliffHeights[i,j]=-5f;
                foreach(var hit in hits){
                    if(hit.collider.gameObject.scene==scene && hit.collider.transform.root.name=="Straight beach end cliffs")
                        cliffHeights[i,j]=Mathf.Max(cliffHeights[i,j],hit.point.y);
                }
                heights[i,j]=hits.Where(h=>h.collider.gameObject.scene==scene && names.Contains(h.collider.transform.root.name)).Select(h=>h.point.y).DefaultIfEmpty(-5).Max();
                shore[i,j]=heights[i,j]<.1f?0:100;
            }
            // Distance from water feathers the new surface into the original dry beach.
            for(int pass=0;pass<2;pass++)for(int u=1;u<Width;u++)for(int v=1;v<Depth;v++){
                int d=pass==0?1:-1,i=pass==0?u:Width-1-u,j=pass==0?v:Depth-1-v;
                shore[i,j]=Mathf.Min(shore[i,j],1+Mathf.Min(shore[i-d,j],shore[i,j-d]));
            }
            var verts=new List<Vector3>();var uv=new List<Vector2>();var indices=new[]{new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            var coastMat=AssetDatabase.LoadAssetAtPath<Material>(Art+"Ocean.mat");
            var coastTex=(Texture2D)coastMat.GetTexture("_CoastMap");var coastBox=coastMat.GetVector("_CoastBounds");
            var profile=new BeachProfile(coastTex,coastBox);
            var surface=new Sample[Width,Depth];var beach=new Sample[Width,Depth];
            float poolOffset=Shifted(scene)?-10:0;
            // Inland limit traced from the west cove to the plaza cliff (world X,Z).
            // Keep the offshore profile and the beach access independent of this cut.
            var sandLine=Curve(new(-9,-68),new(-3,-62),new(1,-59),new(4,-53),new(9,-48),
                new(19,-44),new(24,-38),new(25.6f,-31),new(29,-23),new(35,-15),
                new(41,-5),new(45,6),new(46,13),new(49,20),new(52,27),new(53,34),new(54,39),new(55,43));
            var edgeX=new float[Depth];
            for(int j=0,k=1;j<Depth;j++){
                int z=Z0+j;
                while(k<sandLine.Count-1 && sandLine[k].y<z)k++;
                var a=sandLine[k-1];var b=sandLine[k];
                edgeX[j]=Mathf.Lerp(a.x,b.x,Mathf.InverseLerp(a.y,b.y,z));
                // Pocket beaches and two projecting grassy shoulders. Pin the
                // boardwalk and both cliff junctions to the existing survey.
                if(poolOffset!=0 && z>-59 && z<39){
                    float Bay(float center,float span)=>Mathf.Exp(-Mathf.Pow((z-center)/span,2));
                    float margin=Mathf.SmoothStep(0,1,(z+59)/6)*Mathf.SmoothStep(0,1,(39-z)/5)
                        *Mathf.SmoothStep(0,1,(Mathf.Abs(z-13)-2)/5);
                    edgeX[j]+=margin*(2.4f*Bay(-44,4.8f)-2.1f*Bay(-34,4.5f)+2.5f*Bay(-25,5.1f)
                        -1.25f*Bay(-16,4)+1.6f*Bay(-8,5)+2.1f*Bay(21,4)-2.4f*Bay(30,5)
                        -2.2f*Bay(35,3.7f)+1.7f*Bay(-52,4)
                        +1.15f*(Mathf.PerlinNoise(6.3f,17+z*.13f)-.5f));
                }
            }
            var walks=settings.routes.Where(r=>r.enabled)
                .Select(r=>{
                    var curve=Curve(r.points);
                    return (curve,radius:WalkRadii(r,curve.Count),r.junctionRadius,r.name);
                }).ToArray();
            // Keep the dry beach independent of edits to the promenade.
            var beachGuide=Curve(new(-6,-25),new(9,-28),new(28,-18),new(42,-3),new(47,13),new(44,28),new(37,35),new(30,39));
            for(int i=0;i<Width;i++)for(int j=0;j<Depth;j++){
                float x=X0+i,z=Z0+j;var p=new Vector2(x,z);float path=100;
                foreach(var walk in walks)
                    path=RoundedUnion(path,Walk(p,walk.curve,walk.radius),walk.junctionRadius);
                float court=TerraceDistance(p,settings.terrace);
                // Keep the existing basin clear even if the terrace is moved.
                float basin=Mathf.Max(Mathf.Abs(x-poolOffset+7.5f)-7f,Mathf.Abs(z-9f)-9.5f);
                court=Mathf.Min(court,basin);
                float sand=settings.beachWidth+Mathf.Max(0,-z-12)*.17f+Mathf.Max(0,x-19)*.12f;
                float coast=coastTex.GetPixelBilinear((x-coastBox.x)/coastBox.z,(z-coastBox.y)/coastBox.w).r;
                // Pull the two lawn tips back toward the loop with gently tapered shoulders.
                float eastTip=(p-new Vector2(74,3)).sqrMagnitude/(19f*19f);
                float southTip=(p-new Vector2(14,-65)).sqrMagnitude/(17f*17f);
                float bay=2.1f*Mathf.Sin(.16f*z+.06f*x)+1.4f*Mathf.Sin(.22f*x-.09f*z);
                float inland=-coast-sand-8f*Mathf.Exp(-eastTip)-7f*Mathf.Exp(-southTip)-bay*settings.bayVariation;
                // Follow the seaward side of the promenade from the palm to the plaza.
                float apron=100f;
                for(int k=20;k<beachGuide.Count-1;k++){
                    var a=beachGuide[k];var b=beachGuide[k+1];
                    if(z<a.y || z>b.y)continue;
                    float roadX=Mathf.Lerp(a.x,b.x,Mathf.InverseLerp(a.y,b.y,z));
                    float startOffset=Mathf.Max(0,-14-z);
                    float endOffset=Mathf.Max(0,z-25f);
                    apron=roadX+.11f*startOffset*startOffset+.075f*endOffset*endOffset+2.8f*Mathf.Sin(z*.21f)-x;
                    break;
                }
                float cut=edgeX[j]-x;
                float trace=poolOffset==0?0:Mathf.SmoothStep(0,1,(z+68)/8)*
                    Mathf.SmoothStep(0,1,(43-z)/5)*Mathf.SmoothStep(0,1,(x+8)/8);
                // Keep the existing support footprint underneath the new sand.
                float dryMargin=Mathf.Lerp(inland,cut,trace);
                float lane=RoundedUnion(court,path,3.5f);
                // End the trail under the last boards so the sand meets the wood.
                if(settings.resortFloors && Mathf.Abs(z-13)<4 && x>43)
                    lane=Mathf.Max(lane,x-46);
                // Broad grades cross the walks. Only local ledges fade out at the path.
                float broad=Mathf.PerlinNoise(17+x*.021f,23+z*.021f);
                float noise=Mathf.PerlinNoise(x*.068f+10,z*.068f+10);
                float west=Mathf.SmoothStep(0,1,(-z-9)/23)*Mathf.SmoothStep(0,1,(4-x)/23);
                float clear=Mathf.SmoothStep(0,1,(obstacleDistance[i,j]-.6f)/7);
                float inlandMask=Mathf.SmoothStep(0,1,dryMargin/9)*Mathf.SmoothStep(0,1,apron/5);
                float setback=Mathf.SmoothStep(0,1,(court-1)/12)*clear;
                float offPath=Mathf.SmoothStep(0,1,lane/settings.pathFalloff);
                float knoll=Segment(p,new Vector2(-39,42),new Vector2(-15,66));
                float gardenHill=Mathf.Exp(-knoll*knoll/465f);
                float rise=settings.meadowScale*(.12f+.58f*broad+.22f*noise*offPath)
                    +settings.gardenHeight*gardenHill*(.52f+.3f*broad);
                float spine=Segment(p,new Vector2(-42,-30),new Vector2(-27,-52));
                float spur=Segment(p,new Vector2(-23,-40),new Vector2(-14,-58));
                float ridge=settings.ridgeHeight*Mathf.Exp(-spine*spine/265f);
                float saddle=settings.saddleHeight*Mathf.Exp(-spur*spur/138f);
                float fractures=Mathf.PerlinNoise(31+x*.14f+2f*broad,7+z*.105f+noise);
                float bedding=.56f*noise+.3f*fractures+.14f*broad;
                float bench=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.53f,bedding));
                float ledge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.56f,.66f,bedding));
                float crag=west*Mathf.SmoothStep(0,1,lane/4)*settings.ledgeHeight*(.72f*bench+.88f*ledge);
                rise=(rise+west*(ridge+saddle)+crag)*inlandMask*setback;
                if(poolOffset!=0 && z>4 && x<20){
                    // Rise on either side of the garden bend. Leave a lower
                    // saddle at the plaza and keep the coastal rock lip intact.
                    float back=Segment(p,new(-48,25),new(-43,43));
                    float east=Segment(p,new(-29,65),new(-10,73));
                    float inner=Segment(p,new(-26,36),new(-17,43));
                    float hills=.75f*Mathf.Exp(-back*back/145)+Mathf.Exp(-east*east/185)
                        +.25f*Mathf.Exp(-inner*inner/125);
                    float border=Mathf.SmoothStep(0,1,(z-4)/15)*Mathf.SmoothStep(0,1,(20-x)/16)
                        *Mathf.SmoothStep(0,1,(-coast-8)/16);
                    float plantingMargin=Mathf.SmoothStep(0,1,(obstacleDistance[i,j]-.6f)/11);
                    float grade=Mathf.SmoothStep(0,1,(court-1)/12)*plantingMargin;
                    rise+=settings.gardenCrest*hills*border*inlandMask*grade*(.32f+.68f*offPath);
                }
                float oldHeight=heights[i,j];
                if(poolOffset!=0 && x<0 && z<-20){
                    // Let the original inland grades dissolve into the headland.
                    float westFade=Mathf.SmoothStep(0,1,(-z-28)/16)*Mathf.SmoothStep(0,1,(-x-4)/13);
                    rise*=1-.72f*westFade;
                }
                if(poolOffset!=0){
                    // A continuous watershed behind the villa, tapering inland
                    // towards the south lawn. Keep the existing estate on its bench.
                    float divide=-41+7*Mathf.Sin((z-19)*.052f)+3*(broad-.5f);
                    float section=(x-divide)/23;
                    float inlandCrest=Mathf.Exp(-section*section)*(1.7f+.45f*broad);
                    float shoulderHeight=Mathf.SmoothStep(0,1,(-x+18)/63);
                    float plateau=Mathf.SmoothStep(0,1,(court-2)/16);
                    float coastalFade=Mathf.SmoothStep(0,1,(-coast-6)/15);
                    float buffer=Mathf.SmoothStep(0,1,(obstacleDistance[i,j]-.8f)/7);
                    float north=Mathf.SmoothStep(0,1,(z+67)/25)*Mathf.SmoothStep(0,1,(78-z)/22);
                    float gateSaddle=.25f+.75f*Mathf.SmoothStep(0,1,Mathf.Abs(z-14)/22);
                    rise+=north*(inlandCrest+.65f*shoulderHeight)*plateau*coastalFade*buffer*inlandMask*gateSaddle;
                }
                profile.Sample(x,z,out var extension,out var depth,out var strength);
                // Wet sand rises gently from the waterline. Its inland edge fades
                // below the original beach, hiding the join even on uneven ground.
                float beachMask=Mathf.Min(strength*25-.03f,Mathf.Min(depth+6,coast+15));
                // Sample the dry shoulder inland. Blending in the height directly
                // beneath each wet vertex would reproduce the old shoreline step.
                var inward=(new Vector2(0,12)-p).normalized;
                var shoulder=p+inward*(extension+12f-depth);
                float sx=Mathf.Clamp(shoulder.x-X0,0,Width-2);
                float sz=Mathf.Clamp(shoulder.y-Z0,0,Depth-2);
                int ix=(int)sx, iz=(int)sz;
                float crest=Mathf.Lerp(Mathf.Lerp(heights[ix,iz],heights[ix+1,iz],sx-ix),
                    Mathf.Lerp(heights[ix,iz+1],heights[ix+1,iz+1],sx-ix),sz-iz);
                // A shallow foreshore rolls into a level dry shoulder. Continue the
                // same tangent below sea level to avoid a ridge at the waterline.
                float width=Mathf.Max(10,extension+12f);
                float t=Mathf.Clamp01(depth/width);
                float height=Mathf.Clamp(crest,.65f,1.55f)+.71f;
                float slope=Mathf.Min(.115f,1.3f*height/width);
                float shaped=-.65f+height*t*t*(3-2*t)+slope*depth*(1-t)*(1-t);
                float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-15,-10,coast))*
                    Mathf.SmoothStep(0,1,Mathf.Clamp01(strength*5));
                float beachHeight=Mathf.Lerp(oldHeight-.09f,shaped,fade);
                // At the cliff ends the old ground can extend beyond the waterline.
                // Fade to the submerged profile before reaching the outer skirt.
                beachHeight=Mathf.Lerp(shaped,beachHeight,Mathf.SmoothStep(0,1,Mathf.Clamp01(depth/5f)));
                // Keep the lawn flat under existing furniture without cutting rectangular
                // holes through it. The court outlines alone expose the villa paving.
                float land=Mathf.Min(Mathf.Min(Mathf.Max(inland,-path),shore[i,j]-2),court);
                // Carry the curved sand surface across old tile corners at the plaza end.
                // Clip its inner edge to the same contour as the adjoining meadow.
                float plazaEnd=Mathf.Min(z-25f,54f-z);
                float sandCover=Mathf.Min(plazaEnd,Mathf.Min(-apron,shore[i,j]-.8f));
                land=Mathf.Max(land,Mathf.Min(sandCover,obstacleDistance[i,j]-.65f));
                float groundHeight=oldHeight;
                if(beachMask>0 && apron<2f)
                    groundHeight=Mathf.Lerp(oldHeight,Mathf.Max(oldHeight,beachHeight),Mathf.SmoothStep(0,1,(2f-apron)/2f));
                float rockField=west*(bedding+.32f)-settings.rockThreshold-.38f;
                if(poolOffset!=0 && z<-20 && x<0){
                    // Keep exposed stone on spines and open grass channels in the saddles.
                    float hollow=Segment(p,new(-35,-52),new(-19,-38));
                    float exposure=Mathf.Min(Segment(p,new(-44,-38),new(-34,-60)),
                        Segment(p,new(-24,-61),new(-13,-50)));
                    float turf=Mathf.SmoothStep(0,1,(exposure-3)/13);
                    rockField-=west*(.26f*turf+.24f*Mathf.Exp(-hollow*hollow/48));
                }
                // Round the exposed paving tip inside its original footprint.
                // One shared contour separates the sand, lawn and upper rock shelf.
                float corner=1f-new Vector2((x-56)/14f,(z-42)/15f).magnitude;
                if(corner>0){
                    float blendCorner=Mathf.SmoothStep(0,1,Mathf.Clamp01(corner*4));
                    float cover=Mathf.Min(shore[i,j]-.75f,obstacleDistance[i,j]-.65f);
                    land=Mathf.Lerp(land,cover,blendCorner);
                    float rockEdge=x-54.4f-.82f*Mathf.Cos((z-43f)*.31f);
                    rockField=Mathf.Lerp(rockField,rockEdge,blendCorner);
                    // Round the grass shoulder back to the walk and carry the
                    // same tangent through the rock shelf down to the water.
                    float sandEdge=PlazaSandEdge(x,z);
                    // End the sand before the access path bends inland. A cross-shore
                    // contour avoids a spike where the path no longer intersects this row.
                    float alongShelf=Mathf.SmoothStep(0,1,Mathf.InverseLerp(24,33,z));
                    float edgeDistance=PlazaSandEdge(Mathf.Max(x,51f),z);
                    float roundedEnd=RoundedUnion(-edgeDistance,x-47f,5f);
                    apron=Mathf.Lerp(apron,-roundedEnd,alongShelf);
                    float joinHeight=Mathf.Max(oldHeight,beachHeight)+.055f;
                    // Follow the authored cliff crest where it crosses the beach overlay.
                    if(rockEdge>-1f && shore[i,j]>0)
                        joinHeight=Mathf.Max(joinHeight,cliffHeights[i,j]+.08f);
                    groundHeight=Mathf.Lerp(groundHeight,joinHeight,blendCorner);
                    // Extend the shared material cut down the exposed end face.
                    if(x>56f && z>38f && z<50f){
                        float edgeWeight=Mathf.SmoothStep(0,1,(x-56f)/3f);
                        float toe=Mathf.Max(oldHeight,cliffHeights[i,j]);
                        float taper=Mathf.SmoothStep(0,1,Mathf.InverseLerp(49.8f,46f,z));
                        float lowerEdge=Mathf.Lerp(oldHeight+.55f,toe+1.1f,taper);
                        land=Mathf.Max(land,Mathf.Min(lowerEdge,Mathf.Min(z-38f,50f-z)));
                        if(toe<.35f && sandEdge>0)
                            groundHeight=Mathf.Lerp(groundHeight,Mathf.Max(groundHeight,toe+.12f),taper);
                        apron=Mathf.Lerp(apron,sandEdge,edgeWeight);
                        rockField=Mathf.Lerp(rockField,1f,edgeWeight);
                    }
                }
                if(trace>0){
                    // Run the lawn mesh a little past the material cut so an old tile
                    // or beach seam cannot interrupt the curve. Preserve the cliff face.
                    float blend=trace*Mathf.SmoothStep(0,1,(57-x)/3);
                    // The west cove has no apron. Blend from its actual lawn
                    // distance instead of the no-apron sentinel (100 metres).
                    float previous=z<-50?Mathf.Min(apron,inland):apron;
                    apron=Mathf.Lerp(previous,cut,blend);
                    float lip=Mathf.Min(shore[i,j]-.75f,cut+3);
                    land=Mathf.Max(land,Mathf.Lerp(land,lip,blend));
                    // A low backshore dune divides the sheltered west pocket
                    // from the main beach. Fade to grade at the timber access.
                    float d=(cut-1.6f-.9f*Mathf.Sin(z*.32f))/4.2f;
                    float lobe=Mathf.Exp(-Mathf.Pow((z+40)/8,2));
                    float toe=Mathf.Exp(-Mathf.Pow((z-27)/8,2));
                    float dune=(1.02f*lobe+.54f*toe+.22f)*Mathf.Exp(-d*d)
                        *blend*clear*Mathf.SmoothStep(0,1,(lane-.4f)/4)
                        *Mathf.SmoothStep(0,1,(Mathf.Abs(z-13)-3)/6)
                        *Mathf.SmoothStep(0,1,(38-z)/6)*Mathf.SmoothStep(0,1,(z+57)/8);
                    rise+=dune;
                    beachHeight+=dune;
                }
                // Near the cliff lip the original sand rises between metre samples.
                // Use the upper envelope of adjacent samples to span those ridges.
                if(corner>0 && rockField>0 && land>0 && shore[i,j]>0){
                    float rim=groundHeight;
                    for(int dx=-1;dx<=1;dx++)
                    for(int dz=-1;dz<=1;dz++)
                        rim=Mathf.Max(rim,heights[i+dx,j+dz]);
                    groundHeight=Mathf.Lerp(groundHeight,rim+.09f,Mathf.Clamp01(rockField)*Mathf.Clamp01(corner*4));
                }
                // Cover the tile skirt along the rocky coast outside the courts.
                float rockyCoast=(1-Mathf.SmoothStep(0,1,strength*4))*Mathf.SmoothStep(0,1,(z-30)/14+west);
                if(rockyCoast>0 && oldHeight>.1f){
                    float skirt=Mathf.Min(shore[i,j]-.6f,Mathf.Min(court,obstacleDistance[i,j]-.65f));
                    land=Mathf.Max(land,Mathf.Min(skirt,rockyCoast*12f-.2f));
                    float widthScale=.26f+1.75f*broad+.95f*bench;
                    float shelfWidth=settings.coastalRockWidth*widthScale;
                    if(poolOffset!=0){
                        float scallop=Mathf.PerlinNoise(18+x*.042f,25+z*.042f);
                        shelfWidth*=Mathf.Lerp(.38f,1.34f,Mathf.SmoothStep(0,1,(scallop-.26f)/.53f));
                    }
                    rockField=Mathf.Max(rockField,coast+shelfWidth-12*(1-rockyCoast));
                    float bluff=Mathf.SmoothStep(0,1,(-coast-1)/4)*Mathf.SmoothStep(0,1,(shelfWidth+8+coast)/9);
                    float shelf=settings.headlandHeight*(.22f+broad+.31f*bench)*bluff*rockyCoast;
                    rise+=shelf*setback*Mathf.SmoothStep(0,1,lane/5);
                }
                rise*=Mathf.SmoothStep(0,1,(shore[i,j]-.8f)/4);
                if(settings.resortFloors && x>=14 && x<=41 && z>=66 && z<=92){
                    // Bank the garden up to the deck on all sides, leaving the cliff untouched.
                    float ramp=Mathf.Clamp01((z-66)/12);
                    float run=Mathf.Max(0,Mathf.Max(22-x,x-34));
                    float side=run;
                    float end=Mathf.Max(0,Mathf.Max(78-z,z-86.55f));
                    float platform=Mathf.SmoothStep(0,1,1-Mathf.Sqrt(side*side+end*end)/5);
                    float approach=Mathf.SmoothStep(0,1,1-run/5)*Mathf.SmoothStep(0,1,(z-66)/3)
                        *Mathf.Clamp01((81-z)/3);
                    float level=Mathf.Lerp(1.49f,settings.overlookHeight,ramp)-.075f;
                    float bank=Mathf.Lerp(level,settings.overlookHeight-.075f,platform*Mathf.Clamp01(run/2));
                    float influence=Mathf.Max(platform,approach);
                    float grade=Mathf.Lerp(groundHeight+.028f+rise,bank,influence);
                    rise=Mathf.Max(0,grade-groundHeight-.028f);
                }
                land=Mathf.Min(land,court);
                surface[i,j]=new Sample{point=new Vector3(x,groundHeight+.028f+rise,z),field=new Vector4(land,lane,rockField,apron)};
                // Submerged terrain colliders extend beyond the rendered island.
                // Only trim against continuous dry ground, never the submerged skirt.
                float clearance=Mathf.Max(coast+5f,beachHeight-Mathf.Max(oldHeight,cliffHeights[i,j]));
                beach[i,j]=new Sample{point=new Vector3(x,beachHeight,z),
                    field=new Vector4(beachMask,land,surface[i,j].point.y,clearance)};
            }
            var headland=walks.FirstOrDefault(w=>w.name=="Villa to headland");
            bool gradeTrail=poolOffset!=0 && headland.curve!=null;
            if(gradeTrail){
                var spine=new List<Vector2>(headland.curve);
                var widths=new List<float>(headland.radius);
                foreach(string part in new[]{"Rear promenade","Garden return"}){
                    var next=walks.FirstOrDefault(w=>w.name==part);
                    if(next.curve==null)continue;
                    if(Vector2.Distance(spine.Last(),next.curve[0])>.1f){
                        GradeWalk(surface,heights,next.curve,next.radius);
                        continue;
                    }
                    spine.AddRange(next.curve.Skip(1));widths.AddRange(next.radius.Skip(1));
                }
                GradeWalk(surface,heights,spine,widths.ToArray());
                foreach(var walk in walks.Where(w=>w.name=="Beach walk" || w.name=="Pool gate" || w.name=="Plaza link" ||
                    w.name=="Rock lookout" || w.name=="Garden rise"))
                    GradeWalk(surface,heights,walk.curve,walk.radius,walk.name=="Rock lookout" || walk.name=="Garden rise");
                var lookout=walks.FirstOrDefault(w=>w.name=="Rock lookout");
                if(settings.resortFloors && lookout.curve!=null)
                    ShapeHeadland(surface,heights,shore,lookout.curve,settings.westSummitLift,coastTex,coastBox);
            }
            EaseBeach(surface,beach,profile,heights);
            if(poolOffset!=0)BlendWestBeach(surface,beach,heights,edgeX);
            var cache=new Dictionary<Vector3Int,int>();
            var shoulderColours=new Dictionary<Vector3Int,Color32>();
            void Emit(List<Sample> poly,int material){
                if(poly.Count<3)return;
                int Vertex(Vector3 v){
                    var key=Vector3Int.RoundToInt(v*10000);
                    if(cache.TryGetValue(key,out var id))return id;
                    id=verts.Count;cache.Add(key,id);verts.Add(v);uv.Add(new Vector2(v.x,v.z)*.34f);return id;
                }
                int first=Vertex(poly[0].point);
                for(int k=1;k+1<poly.Count;k++){
                    int a=Vertex(poly[k].point),b=Vertex(poly[k+1].point);
                    if(first==a||first==b||a==b)continue;
                    indices[material].Add(first);indices[material].Add(a);indices[material].Add(b);
                }
            }
            void Triangle(int x,int z,int u,int v,int m,int n){
                var patch=Clip(new List<Sample>{surface[x,z],surface[u,v],surface[m,n]},0,1);
                // Close the raised rim on its exact clipped edge. Separate normals
                // keep the vertical rock face from rounding the walking surface.
                for(int k=0;k<patch.Count;k++){
                    var a=patch[k];var b=patch[(k+1)%patch.Count];
                    if(a.bluff+b.bluff<=0 || Mathf.Abs(a.field.x)>.0001f || Mathf.Abs(b.field.x)>.0001f)continue;
                    var span=b.point-a.point;
                    if(span.x*span.x+span.z*span.z<1e-9f)continue;
                    int id=verts.Count;
                    foreach(var p in new[]{b.point,a.point}){
                        verts.Add(p);verts.Add(new Vector3(p.x,-.4f,p.z));
                        float uSide=(p.x-p.z)*.34f;
                        uv.Add(new Vector2(uSide,p.y*.34f));uv.Add(new Vector2(uSide,-.136f));
                    }
                    indices[1].AddRange(new[]{id,id+2,id+3,id,id+3,id+1});
                }
                Emit(Clip(patch,1,-1),2);
                var verge=Clip(patch,1,1);
                Emit(Clip(verge,3,-1),3);
                var meadow=Clip(verge,3,1);Emit(Clip(meadow,2,-1),0);
                var rock=Clip(meadow,2,1);
                if(gradeTrail && Z0+z<-18 && X0+x<-3 && rock.Any(v=>v.field.y<.5f)){
                    // Split out a shallow rock lip instead of fading across a full grid cell.
                    for(int index=0;index<rock.Count;index++){
                        var vtx=rock[index];
                        vtx.field.y-=.36f+.13f*Mathf.PerlinNoise(vtx.point.x*.45f,vtx.point.z*.45f);
                        rock[index]=vtx;
                    }
                    var bank=Clip(rock,1,1);
                    var strip=Clip(rock,1,-1);
                    void Lift(List<Sample> part){
                        for(int n=0;n<part.Count;n++){
                            var s=part[n];
                            if(Mathf.Abs(s.field.y)>.0001f)continue;
                            s.point.y+=.085f*Mathf.SmoothStep(0,1,s.field.z/.4f);
                            part[n]=s;
                        }
                    }
                    Lift(strip);Lift(bank);
                    foreach(var sample in strip){
                        float width=.36f+.13f*Mathf.PerlinNoise(sample.point.x*.45f,sample.point.z*.45f);
                        float t=Mathf.Clamp01(1+sample.field.y/width);
                        shoulderColours[Vector3Int.RoundToInt(sample.point*10000)]=new Color(t,0,1-t,1);
                    }
                    Emit(strip,0);Emit(bank,1);
                }else Emit(rock,1);
                // Use the complementary half of the same triangle for the beach.
                // Interpolate the land height at each cut so both sides share vertices.
                var sand=Clip(new List<Sample>{beach[x,z],beach[u,v],beach[m,n]},1,-1,true);
                sand=Clip(Clip(sand,0,1),3,1);
                if(X0+x>=56 && Z0+z>=38 && Z0+z<50){
                    for(int i=0;i<sand.Count;i++){
                        var vertex=sand[i];
                        vertex.field.w=PlazaSandEdge(vertex.point.x,vertex.point.z);
                        sand[i]=vertex;
                    }
                    Emit(Clip(sand,3,1),1);
                    sand=Clip(sand,3,-1);
                }
                Emit(sand,3);
            }
            for(int i=0;i<Width-1;i++)for(int j=0;j<Depth-1;j++){
                Triangle(i,j,i,j+1,i+1,j);Triangle(i+1,j,i,j+1,i+1,j+1);
            }
            // The old rectangular floor cut leaves a dry recess outside the L-shaped basin.
            // Bridge it at the adjacent deck height, stopping at the two coping edges.
            float deckHeight=heights[Mathf.RoundToInt(poolOffset)-15-X0,2-Z0];
            Sample Deck(float x,float z)=>new Sample{point=new Vector3(x+poolOffset,deckHeight,z)};
            Emit(new List<Sample>{Deck(-14.02f,0),Deck(-14.02f,5),Deck(-11.02f,5),Deck(-11.02f,0)},2);
            var mesh=new Mesh{name="Finduck sculpted island surface",indexFormat=IndexFormat.UInt32};mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.subMeshCount=4;
            for(int k=0;k<4;k++){if(indices[k].Count==0)throw new InvalidOperationException("Empty terrain region "+k);mesh.SetTriangles(indices[k],k);}
            // Shared boundary vertices carry the neighbouring surface into the grass.
            var weights=new Color32[verts.Count];
            foreach(int id in indices[1])weights[id]=new Color32(255,0,0,255);
            foreach(int id in indices[3])weights[id]=new Color32(0,255,0,255);
            foreach(int id in indices[2])weights[id]=new Color32(0,0,255,255);
            foreach(var pair in shoulderColours)
                if(cache.TryGetValue(pair.Key,out int vertex) && weights[vertex].b==0)weights[vertex]=pair.Value;
            // Shared edge colours alone fade over one triangle, whose width
            // varies at every cut. Fade across a fixed distance on the lawn.
            if(poolOffset!=0){
                foreach(int id in indices[0]){
                    var p=verts[id];
                    if(p.z<-58 || p.z>4 || weights[id].a!=0)continue;
                    int j=Mathf.RoundToInt(p.z-Z0);
                    int i=Mathf.RoundToInt(p.x-X0);
                    if(p.x<edgeX[j]-16 || p.x>edgeX[j]+1)continue;
                    var f=surface[i,j].field;
                    float slope=(edgeX[j+1]-edgeX[j-1])*.5f;
                    float sand=Mathf.Clamp01(1-f.w/(1.55f*Mathf.Sqrt(1+slope*slope)));
                    float walk=Mathf.Clamp01(1-f.y/1.25f);
                    float fade=Mathf.Clamp01(Mathf.Min(p.z+58,4-p.z)/5);
                    weights[id]=new Color(0,sand*(1-walk)*fade,walk*fade,1);
                }
            }
            mesh.colors32=weights;
            int cliffVertices=0;
            if(poolOffset!=0){
                SeatCoveEdge(scene,mesh);
                CompactSurface(mesh);
                if(settings.resortFloors){
                    SculptWestRock(mesh);
                    cliffVertices=CarveWestRim(mesh);
                }
            }
            mesh.RecalculateNormals();
            if(cliffVertices>0)BlendCliffNormals(mesh,cliffVertices);
            mesh.RecalculateBounds();return mesh;
        }

        // Shape only exposed rock. The cliff wall has split normals, so its
        // upper vertices must receive the same displacement as the cap.
        internal static void SculptWestRock(Mesh mesh){
            var points=mesh.vertices;
            var rock=new HashSet<int>(mesh.GetTriangles(1));
            var other=new HashSet<int>(mesh.GetTriangles(0));
            other.UnionWith(mesh.GetTriangles(2));
            other.UnionWith(mesh.GetTriangles(3));
            Vector2 Flat(int i)=>new Vector2(points[i].x,points[i].z);
            var tip=new Vector2(-42,-52);
            var edges=other.Where(i=>rock.Contains(i) && (Flat(i)-tip).sqrMagnitude<42*42).Select(Flat).ToArray();
            foreach(int i in rock){
                var p=Flat(i);
                float radius=(p-tip).magnitude;
                if(radius<=4 || radius>=36 || points[i].y<.5f)continue;
                float distance=16;
                foreach(var edge in edges)distance=Mathf.Min(distance,(p-edge).sqrMagnitude);
                float fade=Mathf.SmoothStep(0,1,Mathf.Sqrt(distance)/4)
                    *Mathf.SmoothStep(0,1,(radius-4)/5)*Mathf.SmoothStep(0,1,(36-radius)/10);
                // A common tilted bedding plane runs through the entire outcrop.
                // The harder ledges overlap and meet at shallow fracture lines.
                float u=.84f*p.x+.54f*p.y,v=.84f*p.y-.54f*p.x;
                float warp=Mathf.PerlinNoise(24+u*.13f,33+v*.16f)-.5f;
                float grain=Mathf.PerlinNoise(13+u*.32f,29+v*.41f)-.5f;
                float ridge=0;
                void Ledge(float x,float z,float length,float width,float h,float rake){
                    float along=(p.x-x)+rake*(p.y-z);
                    float across=(p.y-z)-rake*(p.x-x)+1.55f*warp+.36f*grain;
                    float a=Mathf.Abs(along+.25f*across)/length;
                    float b=Mathf.Abs(across)/width;
                    float d=Mathf.Max(Mathf.Max(a,b),.73f*a+.65f*b);
                    float cap=h-.042f*along+.06f*across;
                    float rockHeight=Mathf.Min(cap,h*(1.15f-d)*2.25f);
                    ridge=Mathf.Max(ridge,rockHeight);
                }
                Ledge(-51,-47,8,9,1.15f,-.38f);
                Ledge(-51,-58,9,6,1.62f,-.52f);
                Ledge(-46,-66,13,6.8f,1.38f,-.53f);
                Ledge(-44,-75,10,6.7f,1.02f,-.44f);
                Ledge(-35,-62,12,5.4f,1.08f,-.41f);
                Ledge(-31,-72,11,6.4f,.83f,-.56f);
                Ledge(-26,-60,8,4.6f,.62f,-.45f);
                float foundation=.48f*Mathf.SmoothStep(0,1,(32-radius)/13);
                points[i].y+=fade*Mathf.Max(0,foundation+ridge+.29f*warp+.18f*grain);
            }
            mesh.vertices=points;
        }
        // Each wall strip ends in three separate quads. Blend sideways only,
        // retaining the hard edges between strata and along the cap.
        internal static void BlendCliffNormals(Mesh mesh,int count){
            var vertices=mesh.vertices;
            var normals=mesh.normals;
            int first=vertices.Length-count;
            foreach(var seam in Enumerable.Range(first,count).GroupBy(i=>(vertices[i],(i-first)%12/4))){
                var sum=Vector3.zero;
                foreach(int i in seam)sum+=normals[i];
                if(sum.sqrMagnitude<.01f)continue;
                foreach(int i in seam)normals[i]=Vector3.Lerp(normals[i],sum.normalized,.81f).normalized;
            }
            mesh.normals=normals;
        }
        // Average the cap over a physical radius, independent of vertex density.
        // Hold the path, the monument footprint and shared grass vertices fixed.
        static void WeatherWestCap(Mesh mesh,Func<Vector2,float> coastDistance){
            var points=mesh.vertices;
            var rock=mesh.GetTriangles(1).Distinct().ToArray();
            var border=Enumerable.Range(0,mesh.subMeshCount).Where(s=>s!=1)
                .SelectMany(s=>mesh.GetTriangles(s)).ToHashSet();
            Vector2 Flat(int i)=>new Vector2(points[i].x,points[i].z);
            var tip=new Vector2(-42,-52);
            var edging=rock.Where(i=>border.Contains(i) && (Flat(i)-tip).sqrMagnitude<39*39).Select(Flat).ToArray();
            var samples=new List<(Vector2 center,float height,float area)>();
            var faces=mesh.GetTriangles(1);
            for(int k=0;k<faces.Length;k+=3){
                int a=faces[k],b=faces[k+1],c=faces[k+2];
                if(points[a].y<.5f || points[b].y<.5f || points[c].y<.5f)continue;
                var center=(Flat(a)+Flat(b)+Flat(c))/3;
                if((center-tip).sqrMagnitude>40*40)continue;
                float area=Mathf.Abs(Vector3.Cross(points[b]-points[a],points[c]-points[a]).y);
                samples.Add((center,(points[a].y+points[b].y+points[c].y)/3,area));
            }
            foreach(int i in rock){
                var p=Flat(i);
                float r=(p-tip).magnitude;
                if(points[i].y<.5f || r<=4 || r>=34 || border.Contains(i))continue;
                float d=12.25f;
                foreach(var e in edging)d=Mathf.Min(d,(p-e).sqrMagnitude);
                float fade=Mathf.SmoothStep(0,1,(r-4)/4)*Mathf.SmoothStep(0,1,(34-r)/9)
                    *Mathf.SmoothStep(0,1,Mathf.Sqrt(d)/3.5f);
                float total=0,sum=0;
                foreach(var s in samples){
                    float t=1-(s.center-p).sqrMagnitude/36;
                    if(t<=0)continue;
                    float w=t*t*s.area;
                    total+=w;
                    sum+=s.height*w;
                }
                if(total<=0)continue;
                // Two broad inclined planes meet at a shallow break in the rock.
                var local=p-new Vector2(-39,-64);
                float tilt=Mathf.Min(.048f*local.x-.021f*local.y,.18f-.031f*local.x+.035f*local.y);
                float relief=Mathf.Clamp(tilt,-.32f,.25f)*Mathf.SmoothStep(0,1,-coastDistance(p)/5);
                points[i].y=Mathf.Lerp(points[i].y,sum/total+relief,fade*.94f);
            }
            mesh.vertices=points;
        }
        internal static int CarveWestRim(Mesh mesh){
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"Ocean.mat");
            var coast=(Texture2D)mat.GetTexture("_CoastMap");
            var box=mat.GetVector("_CoastBounds");
            float Distance(Vector2 p)=>coast.GetPixelBilinear((p.x-box.x)/box.z,(p.y-box.y)/box.w).r;
            WeatherWestCap(mesh,Distance);
            var original=mesh.vertices;
            var points=original.ToList();
            var uv=mesh.uv.ToList();
            var colors=mesh.colors32.ToList();
            var rock=mesh.GetTriangles(1);
            var indices=new List<int>();
            var center=new Vector2(0,12);
            // Project each radial strip onto the same shore sample so the
            // upper shelf and the split cliff faces share a continuous lip.
            Vector3[] Section(Vector3 p){
                var q=new Vector2(p.x,p.z);
                float weight=Mathf.SmoothStep(0,1,(-q.y-32)/10)*Mathf.SmoothStep(0,1,(-q.x-16)/12);
                if(weight<=0 || Distance(q)<-8)return null;
                var outwards=(q-center).normalized;
                float lo=-4,hi=14;
                for(int n=0;n<16;n++){
                    float t=(lo+hi)*.5f;
                    if(Distance(q+outwards*t)>0)hi=t;else lo=t;
                }
                var edge=q+outwards*hi;
                var cut=MapSurfaceCleanup.RockProfile(edge,edge-outwards*4);
                var top=p;
                float fade=weight*Mathf.SmoothStep(0,1,(8-hi)/8);
                top.x+=(cut[0].x-edge.x)*fade;
                top.z+=(cut[0].z-edge.y)*fade;
                // Carry the ridge out to the lip, leaving the lookout approach level.
                float bluff=weight*Mathf.SmoothStep(0,1,(Vector2.Distance(q,new Vector2(-42,-52))-4)/6);
                float bedding=Mathf.PerlinNoise(43+edge.x*.109f,27+edge.y*.109f)-.5f;
                var setback=outwards*((1.18f+.84f*bedding)*fade*bluff);
                top.x-=setback.x;
                top.z-=setback.y;
                top.y+=(1.12f+.85f*bedding)*bluff*Mathf.SmoothStep(0,1,(11-hi)/10);
                cut[0]=top;
                for(int n=1;n<4;n++){
                    var v=cut[n];
                    float h=Mathf.InverseLerp(-1.2f,1.46f,v.y);
                    var face=new Vector3(Mathf.Lerp(p.x,v.x,weight),Mathf.Lerp(-1.2f,top.y,h),Mathf.Lerp(p.z,v.z,weight));
                    // Let the cuts cross the lip fractures instead of extruding each notch.
                    float depth=n==1 ? 1.65f+2.7f*bedding : n==2 ? .49f-1.55f*bedding : .12f;
                    var ledge=edge-outwards*depth;
                    face.x=Mathf.Lerp(face.x,ledge.x,.56f*bluff);
                    face.z=Mathf.Lerp(face.z,ledge.y,.56f*bluff);
                    if(n<3){
                        float level=n==1 ? .76f+.38f*bedding : .49f+.42f*bedding;
                        face.y=Mathf.Lerp(face.y,Mathf.Lerp(-1.2f,top.y,level),.72f*bluff);
                    }
                    cut[n]=face;
                }
                return cut;
            }
            foreach(int i in rock.Distinct()){
                if(original[i].y<.1f)continue;
                var section=Section(original[i]);
                if(section!=null)points[i]=section[0];
            }
            for(int k=0;k<rock.Length;k+=3){
                int a=rock[k],b=rock[k+1],c=rock[k+2];
                if(k+5<rock.Length && rock[k+3]==a && rock[k+4]==c &&
                    original[c].y==-.4f && original[rock[k+5]].y==-.4f){
                    var left=Section(original[a]);var right=Section(original[b]);
                    if(left!=null && right!=null){
                        for(int n=0;n<3;n++){
                            int start=points.Count;
                            foreach(var v in new[]{left[n],right[n],right[n+1],left[n+1]}){
                                points.Add(v);uv.Add(new Vector2(v.x-v.z,v.y)*.34f);
                                colors.Add(new Color32(255,0,0,255));
                            }
                            indices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
                        }
                        k+=3;
                        continue;
                    }
                }
                indices.AddRange(new[]{a,b,c});
            }
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,1);
            CompactSurface(mesh);
            return points.Count-original.Length;
        }

        // Clipping and replacing the cove strip can leave unreferenced vertices.
        // Keep triangle order, material boundaries and all per-vertex data intact.
        internal static void CompactSurface(Mesh mesh){
            var faces=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mesh.GetTriangles(i)).ToArray();
            var used=new bool[mesh.vertexCount];
            foreach(var face in faces)foreach(int index in face)used[index]=true;
            var keep=Enumerable.Range(0,used.Length).Where(i=>used[i]).ToArray();
            var format=keep.Length<65535?IndexFormat.UInt16:IndexFormat.UInt32;
            if(keep.Length==used.Length && mesh.indexFormat==format)return;
            var remap=new int[used.Length];
            for(int i=0;i<keep.Length;i++)remap[keep[i]]=i;
            T[] Pack<T>(T[] data)=>data.Length==0?data:keep.Select(i=>data[i]).ToArray();
            var points=Pack(mesh.vertices);
            var normals=Pack(mesh.normals);
            var uv=Pack(mesh.uv);
            var colors=Pack(mesh.colors32);
            if(mesh.vertexAttributeCount!=(normals.Length==0?3:4))
                throw new InvalidOperationException("Unexpected island mesh attributes");
            mesh.Clear();
            mesh.indexFormat=format;
            mesh.vertices=points;mesh.uv=uv;mesh.colors32=colors;
            if(normals.Length>0)mesh.normals=normals;
            mesh.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++)mesh.SetTriangles(faces[i].Select(v=>remap[v]).ToArray(),i,false);
            mesh.RecalculateBounds();
        }

        // Re-triangulate just the clipped strip between the two cove meshes.
        // Keep the existing one-metre grid at the perimeter and reuse its vertices.
        internal static int SeatCoveEdge(Scene scene,Mesh mesh){
            const int west=5,east=24,south=-68,north=-55;
            var points=mesh.vertices.ToList();
            var uv=mesh.uv.ToList();
            var colors=mesh.colors32.ToList();
            var faces=mesh.GetTriangles(3);
            var result=new List<int>(faces.Length);
            var grid=new Dictionary<Vector2Int,int>();
            foreach(int id in faces){
                var p=points[id];
                if(p.x<west||p.x>east||p.z<south||p.z>north)continue;
                if(p.x==(int)p.x && p.z==(int)p.z)grid[new Vector2Int((int)p.x,(int)p.z)]=id;
            }
            bool clipped=faces.Any(id=>{
                var p=points[id];
                return p.x>west && p.x<east && p.z>south && p.z<north
                    && (p.x!=(int)p.x || p.z!=(int)p.z);
            });
            if(!clipped && grid.Count==(east-west+1)*(north-south+1))return 0;
            for(int i=0;i<faces.Length;i+=3){
                var c=(points[faces[i]]+points[faces[i+1]]+points[faces[i+2]])/3;
                if(c.x>west && c.x<east && c.z>south && c.z<north)continue;
                result.Add(faces[i]);result.Add(faces[i+1]);result.Add(faces[i+2]);
            }
            var ground=new HashSet<string>{"Unified island ground","Sand filling removed tiles","Coast fill transitions","Terrain"};
            var heights=new float[east-west+1,north-south+1];
            int created=0;
            for(int x=west;x<=east;x++)for(int z=south;z<=north;z++){
                var key=new Vector2Int(x,z);
                float baseY=Physics.RaycastAll(new Vector3(x,5,z),Vector3.down,6,~0,QueryTriggerInteraction.Ignore)
                    .Where(h=>h.collider.gameObject.scene==scene && ground.Contains(h.collider.transform.root.name))
                    .Select(h=>h.point.y).DefaultIfEmpty(-5).Max();
                if(!grid.TryGetValue(key,out int id)){
                    if(baseY<.2f)throw new InvalidOperationException($"Missing cove support {key}");
                    grid[key]=id=points.Count;
                    points.Add(new Vector3(x,baseY-.04f,z));
                    uv.Add(new Vector2(x,z)*.34f);
                    colors.Add(new Color32(0,255,0,255));
                    created++;
                }
                heights[x-west,z-south]=Mathf.Max(points[id].y,baseY+.075f);
            }
            foreach(var pair in grid){
                int x=pair.Key.x,z=pair.Key.y;
                int i=x-west,j=z-south;
                float edge=Mathf.Min(Mathf.Min(i,east-x),Mathf.Min(j,north-z));
                if(edge>0 && (z< -58 || (x>=20 && x<=22 && z<=-56))){
                    float sum=0,weight=0;
                    for(int u=Mathf.Max(0,i-2);u<=Mathf.Min(east-west,i+2);u++)
                    for(int v=Mathf.Max(0,j-2);v<=Mathf.Min(north-south,j+2);v++){
                        float w=(3-Mathf.Abs(i-u))*(3-Mathf.Abs(j-v));
                        sum+=heights[u,v]*w;weight+=w;
                    }
                    float y=Mathf.Max(heights[i,j]-.025f,sum/weight);
                    var p=points[pair.Value];
                    // Preserve the original grades under the furniture.
                    p.y=z>=-58?Mathf.Max(p.y,heights[i,j]-.045f):Mathf.Lerp(p.y,y,Mathf.SmoothStep(0,1,edge/2));
                    points[pair.Value]=p;
                }
                if(x==east||z==north)continue;
                int a=pair.Value,b=grid[pair.Key+Vector2Int.up],c=grid[pair.Key+Vector2Int.right],d=grid[pair.Key+Vector2Int.one];
                result.AddRange(new[]{a,b,c,c,b,d});
            }
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.SetTriangles(result,3);
            return created+1;
        }
        // Build a continuous headland under the trail. The last few metres
        // form a grassy shelf that rolls over into exposed coastal rock.
        static void ShapeHeadland(Sample[,] surface,float[,] floor,float[,] shore,List<Vector2> line,float lift,Texture2D coastTex,Vector4 coastBox){
            float[] distance=new float[line.Count];
            for(int k=1;k<line.Count;k++)distance[k]=distance[k-1]+Vector2.Distance(line[k],line[k-1]);
            // Keep the original surface masks independent of the new elevation.
            var end=line.Last();
            var forward=(end-line[line.Count-4]).normalized;
            for(int x=-62;x<=-3;x++)for(int z=-80;z<=-20;z++){
                int i=x-X0,j=z-Z0;
                ref var s=ref surface[i,j];
                if(shore[i,j]<1 || s.field.w<=0)continue;
                var p=new Vector2(x,z);
                float best=float.MaxValue,station=0;
                for(int k=1;k<line.Count;k++){
                    var a=line[k-1];var d=line[k]-a;
                    float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude));
                    float sq=(p-a-d*t).sqrMagnitude;
                    if(sq>=best)continue;
                    best=sq;
                    station=Mathf.Lerp(distance[k-1],distance[k],t);
                }
                float across=Mathf.Sqrt(best);
                float shoreFade=Mathf.SmoothStep(0,1,(shore[i,j]-.7f)/5);
                float tip=Mathf.Max(0,Vector2.Dot(p-end,forward));
                float blend=Mathf.SmoothStep(0,1,(21-across)/10)*shoreFade
                    *Mathf.SmoothStep(0,1,station/5)*Mathf.SmoothStep(0,1,(s.field.y+5-across*.55f)/3);
                if(blend<=0)continue;
                float grain=Mathf.PerlinNoise(31+x*.13f,20+z*.1f)-.5f;
                float back=Segment(p,new(-48,-45),new(-39,-36));
                float shoulder=2.5f*Mathf.Exp(-back*back/44f);
                float front=Mathf.SmoothStep(0,1,(tip-3)/11);
                s.field.x=Mathf.Max(s.field.x,Mathf.Min(shore[i,j]-1,blend*12-.25f));
                float rock=Mathf.SmoothStep(0,1,(across-4.8f+2.5f*grain)/6);
                float exposure=rock*.58f+.7f*grain+.65f*front+.25f*shoulder;
                s.field.z=Mathf.Lerp(s.field.z,exposure-.52f,blend);
                float along=Vector2.Dot(p-end,forward);
                float lateral=Vector2.Dot(p-end,Vector2.Perpendicular(forward));
                if(along> -12 && across<13){
                    // Let the worn centre peter out before the rock lip.
                    float taper=Mathf.SmoothStep(0,1,(along+12)/12);
                    // Keep the last metre wide enough to cross adjacent grid cells.
                    // Terminate with one oblique edge instead of isolated dirt spots.
                    s.field.y=Mathf.Max(s.field.y+taper*.66f,
                        along+1.5f+.24f*lateral+.35f*grain);
                    float lip=1.7f+.65f*Mathf.Sin(lateral*.69f)+1.8f*grain-.045f*lateral*lateral;
                    s.field.z=Mathf.Max(s.field.z,Mathf.Min((along-lip)*.32f,(13-across)*.2f));
                }
            }
            // Ease the lawns into the unpaved coastal shelf without a level pad.
            // Neither the centreline nor the distance to the trail sets its height.
            var inland=(line[0]-end).normalized;
            var side=Vector2.Perpendicular(inland);
            float baseY=floor[Mathf.RoundToInt(line[0].x)-X0,Mathf.RoundToInt(line[0].y)-Z0]+.055f;
            float crest=baseY+.26f*lift+.15f;
            for(int i=1;i<Width-1;i++)for(int j=1;j<Depth-1;j++){
                ref var s=ref surface[i,j];
                var p=new Vector2(i+X0,j+Z0);
                if(p.x>=6 || p.y>=-8 || shore[i,j]<=1 || s.field.x<=0 || s.field.w<=0)continue;
                float along=Vector2.Dot(p-end,inland);
                float cross=Vector2.Dot(p-end,side);
                float radius=Mathf.Sqrt(along*along+1.24f*cross*cross);
                float weight=Mathf.SmoothStep(0,1,(56-radius)/18)
                    *Mathf.SmoothStep(0,1,(6-p.x)/17)*Mathf.SmoothStep(0,1,(-8-p.y)/14)
                    *Mathf.SmoothStep(0,1,s.field.w/10)*Mathf.SmoothStep(0,1,s.field.x/4);
                if(weight<=0)continue;
                // Retain the low shoulders either side of the promontory.
                float reach=Mathf.Sqrt((along-6)*(along-6)+.84f*cross*cross);
                float apron=Mathf.SmoothStep(0,1,(49-reach)/49);
                float coast=Mathf.SmoothStep(0,1,(shore[i,j]-1)/14);
                float low=floor[i,j]+.055f;
                float rolling=.09f*Mathf.Sin((p.x+14)*.105f)*Mathf.Cos((p.y+21)*.092f);
                float target=Mathf.Lerp(low,Mathf.Max(low,crest),apron*coast)
                    +rolling*4*apron*(1-apron)*coast;
                s.point.y=Mathf.Lerp(s.point.y,Mathf.Max(low,target),weight);
            }
            // Smooth metre-grid shoreline distances without moving the coast or
            // mixing underwater samples into the shelf. Read from a fixed snapshot.
            var original=(Sample[,])surface.Clone();
            for(int i=6;i<Width-6;i++)for(int j=6;j<Depth-6;j++){
                var v=original[i,j];
                var offset=new Vector2(i+X0,j+Z0)-end;
                float fade=Mathf.SmoothStep(0,1,(32-offset.magnitude)/14)
                    *Mathf.SmoothStep(0,1,(shore[i,j]-1)/4);
                if(fade<=0 || v.field.x<=0 || v.field.w<=0)continue;
                float sum=0,total=0;
                for(int a=-6;a<=6;a++)for(int b=-6;b<=6;b++){
                    var n=original[i+a,j+b];
                    if(n.field.x<=0 || n.field.w<=0 || shore[i+a,j+b]<1)continue;
                    float w=Mathf.Exp(-(a*a+b*b)/22f);
                    sum+=w*n.point.y;total+=w;
                }
                surface[i,j].point.y=Mathf.Lerp(v.point.y,Mathf.Max(floor[i,j]+.035f,sum/total),fade);
            }
            // Extend the crown in the direction of the approach, through the
            // offshore interpolation samples so the final triangle stays level.
            for(int i=0;i<Width;i++)for(int j=0;j<Depth;j++){
                var p=new Vector2(i+X0,j+Z0);
                float run=Vector2.Dot(p-end,forward);
                float across=Vector2.Dot(p-end,Vector2.Perpendicular(forward));
                float blend=Mathf.SmoothStep(0,1,(run+14)/15)
                    *Mathf.SmoothStep(0,1,(33-Mathf.Abs(across))/20);
                // The old outcrop cuts through the inland shoulder. Carry the
                // surface across that recess, ending only at the actual coast.
                float shoulder=Mathf.SmoothStep(0,1,(p.x+42)/12)*Mathf.SmoothStep(0,1,(-6-p.x)/7)
                    *Mathf.SmoothStep(0,1,(-55-p.y)/9);
                if(blend<=0 && shoulder<=0)continue;
                float depth=-coastTex.GetPixelBilinear((p.x-coastBox.x)/coastBox.z,(p.y-coastBox.y)/coastBox.w).r;
                if(depth< -3)continue;
                ref var s=ref surface[i,j];
                float crown=crest-.06f+.055f*Mathf.Sin(.22f*run+.09f*across)-.0011f*across*across;
                // Overlap the former inset rock boundary beyond its deepest
                // recess. Blend back inland only after both surfaces are solid.
                float rim=Mathf.SmoothStep(0,1,(13-depth)/6)*Mathf.SmoothStep(0,1,blend*5);
                rim=Mathf.Max(rim,shoulder);
                if(rim>0){
                    s.bluff=depth<2?rim:0;
                    s.field.x=Mathf.Lerp(s.field.x,depth,rim);
                    s.field.z=Mathf.Max(s.field.z,Mathf.Min(10-depth+7*shoulder,2*rim-.18f));
                    if(shore[i,j]==0)s.point.y=baseY;
                    s.point.y=Mathf.Lerp(s.point.y,Mathf.Max(baseY,s.point.y),shoulder);
                }
                s.point.y=Mathf.Lerp(s.point.y,crown,blend);
            }
            // Relax the transition on both sides of the old seam, without
            // moving the silhouette or averaging in submerged terrain.
            var shaped=(Sample[,])surface.Clone();
            for(int x=-44;x< -5;x++)for(int z=-82;z< -53;z++){
                int i=x-X0,j=z-Z0;
                float fade=Mathf.SmoothStep(0,1,Mathf.Min(x+44,-5-x)/9)
                    *Mathf.SmoothStep(0,1,Mathf.Min(z+82,-53-z)/9);
                if(fade<=0 || shaped[i,j].field.x<=0)continue;
                float sum=0,total=0;
                for(int a=-5;a<=5;a++)for(int b=-5;b<=5;b++){
                    var n=shaped[i+a,j+b];
                    if(n.field.x<=0 || n.point.y<.1f)continue;
                    float w=Mathf.Exp(-(a*a+b*b)/12f);
                    sum+=n.point.y*w;total+=w;
                }
                if(total>0)surface[i,j].point.y=Mathf.Lerp(shaped[i,j].point.y,
                    Mathf.Max(floor[i,j]+.035f,sum/total),fade);
            }
        }

        // Smooth along the trail in metres, then project the grade across its
        // width. Keep both approaches on their existing junction elevations.
        static void GradeWalk(Sample[,] ground,float[,] floor,List<Vector2> line,float[] radius,bool landing=false){
            int count=line.Count;
            var chain=new float[count];
            var raw=new float[count];
            var grade=new float[count];
            for(int k=0;k<count;k++){
                if(k>0)chain[k]=chain[k-1]+Vector2.Distance(line[k-1],line[k]);
                float x=Mathf.Clamp(line[k].x-X0,0,Width-2),z=Mathf.Clamp(line[k].y-Z0,0,Depth-2);
                int i=(int)x,j=(int)z;
                raw[k]=Mathf.Lerp(Mathf.Lerp(ground[i,j].point.y,ground[i+1,j].point.y,x-i),
                    Mathf.Lerp(ground[i,j+1].point.y,ground[i+1,j+1].point.y,x-i),z-j);
            }
            for(int k=0;k<count;k++){
                float total=0;
                for(int n=0;n<count;n++){
                    float d=chain[n]-chain[k];
                    float w=Mathf.Exp(-d*d/66f);
                    grade[k]+=w*raw[n];total+=w;
                }
                grade[k]/=total;
            }
            for(int i=0;i<Width;i++)for(int j=0;j<Depth;j++){
                var v=ground[i,j];
                var p=new Vector2(v.point.x,v.point.z);
                if(v.field.x<=0 || v.field.y>5 || v.field.w<0)continue;
                float best=64,y=0,half=0,station=0;
                for(int k=1;k<count;k++){
                    var a=line[k-1];var d=line[k]-a;
                    float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(d.sqrMagnitude,.00001f));
                    float dist=(p-a-t*d).sqrMagnitude;
                    if(dist>=best)continue;
                    best=dist;
                    half=Mathf.Lerp(radius[k-1],radius[k],t);
                    station=Mathf.Lerp(chain[k-1],chain[k],t);
                    y=Mathf.Lerp(grade[k-1],grade[k],t);
                }
                if(half==0)continue;
                float across=Mathf.Sqrt(best);
                float outer=Mathf.Max(0,across-half);
                float approach=landing?station/3:Mathf.Min(station,chain[count-1]-station)/7;
                float influence=Mathf.SmoothStep(0,1,approach)
                    *Mathf.SmoothStep(0,1,(5-outer)/4.5f)*Mathf.SmoothStep(0,1,v.field.x/3);
                if(landing){
                    // Reserve the last four metres for a level viewing bay.
                    float run=Mathf.Max(1,chain[count-1]-4);
                    float change=Mathf.Clamp(grade[count-1]-raw[0],-run*.16f,run*.16f);
                    float t=Mathf.Clamp01(station/run);
                    y=raw[0]+change*Mathf.Lerp(t,Mathf.SmoothStep(0,1,t),.45f);
                }
                // A shallow crown drains to the shoulder. Cut the banks back
                // beyond the walking surface, leaving the original ridge intact.
                if(chain[count-1]<25)
                    y=Mathf.Lerp(raw[0],raw[count-1],station/chain[count-1]);
                float target=y-.06f-.018f*Mathf.Min(across,half)+.16f*Mathf.SmoothStep(0,1,outer/2);
                ground[i,j].point.y=Mathf.Lerp(v.point.y,Mathf.Max(floor[i,j]+.035f,target),influence);
            }
        }

        // The west sand spans two meshes. Filter a common height profile so
        // cutting the triangles at their shared edge cannot create a step.
        static void BlendWestBeach(Sample[,] land,Sample[,] beach,float[,] heights,float[] edgeX){
            const int radius=6;
            var source=new float[Width,Depth];
            for(int j=-65-Z0;j<=12-Z0;j++)
            for(int i=0;i<Width;i++)
                source[i,j]=land[i,j].field.x>0?land[i,j].point.y:beach[i,j].point.y;
            for(int j=-57-Z0;j<=5-Z0;j++)
            for(int i=radius;i<Width-radius;i++){
                float offset=X0+i-edgeX[j];
                float weight=Mathf.SmoothStep(0,1,(j+Z0+57)/12)*Mathf.SmoothStep(0,1,(5-Z0-j)/12)
                    *Mathf.SmoothStep(0,1,(offset+3)/5)*Mathf.SmoothStep(0,1,(19-offset)/7)
                    *Mathf.SmoothStep(0,1,land[i,j].field.y/3);
                if(weight<=0)continue;
                float sum=0,total=0;
                for(int dx=-radius;dx<=radius;dx++)
                for(int dz=-radius;dz<=radius;dz++){
                    float w=(radius+1-Mathf.Abs(dx))*(radius+1-Mathf.Abs(dz));
                    sum+=w*source[i+dx,j+dz];
                    total+=w;
                }
                float y=Mathf.Lerp(source[i,j],Mathf.Max(heights[i,j]+.035f,sum/total),weight);
                land[i,j].point.y=y;
                beach[i,j].point.y=y;
                beach[i,j].field.z=y;
                beach[i,j].field.w=Mathf.Max(beach[i,j].field.w,y-heights[i,j]);
            }
        }

        // Spread high points of the old dry beach across the new sand. Keep the
        // waterline fixed and leave the rock face and the walk on their own grades.
        static void EaseBeach(Sample[,] surface,Sample[,] beach,BeachProfile profile,float[,] heights){
            const int reach=10;
            for(int i=reach;i<Width-reach;i++)
            for(int j=reach;j<Depth-reach;j++){
                var sample=beach[i,j];
                if(sample.field.x<=0 || sample.field.y>0)continue;
                profile.Sample(sample.point.x,sample.point.z,out _,out float depth,out float strength);
                if(depth<=0 || strength<=0)continue;
                float support=sample.point.y;
                for(int dx=-reach;dx<=reach;dx++)
                for(int dz=-reach;dz<=reach;dz++){
                    int u=i+dx,v=j+dz;
                    float distance=Mathf.Sqrt(dx*dx+dz*dz);
                    if(distance>reach)continue;
                    float top=heights[u,v];
                    if(surface[u,v].field.x>0)top=Mathf.Max(top,surface[u,v].point.y);
                    support=Mathf.Max(support,Mathf.Min(top,1.55f)+.085f-.125f*distance);
                }
                float weight=Mathf.SmoothStep(0,1,depth/6f)*Mathf.SmoothStep(0,1,strength/.25f);
                float lift=Mathf.Max(0,Mathf.Min(support,-.65f+.195f*depth)-sample.point.y)*weight;
                sample.point.y+=lift;
                sample.field.w=Mathf.Max(sample.field.w,sample.point.y-heights[i,j]);
                beach[i,j]=sample;
            }
        }
    }
}
