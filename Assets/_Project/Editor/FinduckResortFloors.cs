using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    // One baked finish mesh, with a continuous collision surface for the raised deck.
    internal sealed class FinduckResortFloors
    {
        const string Folder="Assets/_Project/Art/MapIsland/";
        const string Label="Villa terraces - limestone and timber";
        readonly List<Vector3> vertices=new();
        readonly List<Vector2> uv=new();
        readonly List<int>[] faces={new(),new(),new()};
        readonly List<Vector3> top=new();
        readonly List<int> collision=new();
        MeshCollider terrain;

        [MenuItem("Tools/Finduck/Level beach deck and add steps")]
        static void BuildBeachSteps()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/_Project/Scenes/Main/GameplayScene.unity" || Application.isPlaying) return;
            var terrace = scene.GetRootGameObjects().Single(g => g.name == Label);
            var floor = new FinduckResortFloors();
            const float start = 66f, tread = .4f, bottom = 1.49f, landing = 78f;
            const int steps = 8;
            var deck = terrace.GetComponent<MeshCollider>();
            if (!deck.Raycast(new Ray(new Vector3(28, 10, 82), Vector3.down), out var hit, 15))
                throw new InvalidOperationException("Missing beach bar deck");
            float height = hit.point.y + .012f;
            float rise = (height - bottom) / steps;
            float last = start + (steps - 1) * tread;
            for (int i = 0; i < steps; i++)
            {
                float z = start + i * tread;
                float y = bottom + rise * (i + 1);
                float depth = i == steps - 1 ? landing - last : tread;
                floor.Panel(22.55f, z, 10.9f, depth, y, y, 0, true);
                foreach (float x in new[] { 22f, 33.45f })
                    floor.Panel(x, z, .55f, depth, y, y, 1, true);
            }
            // Use a continuous walking surface so the camera glides over the stair noses.
            floor.top.Clear();
            floor.collision.Clear();
            foreach (var edge in new[] { (start, bottom), (start + tread * steps, height), (landing, height) })
            {
                floor.top.Add(new Vector3(22, edge.Item2 - .012f, edge.Item1));
                floor.top.Add(new Vector3(34, edge.Item2 - .012f, edge.Item1));
            }
            floor.collision.AddRange(new[] { 0,2,3, 0,3,1, 2,4,5, 2,5,3 });
            const string name = "Beach bar - level deck and steps";
            var existing = terrace.transform.Find(name);
            var go = existing ? existing.gameObject : new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            if (!existing)
            {
                go.transform.SetParent(terrace.transform, false);
                Undo.RegisterCreatedObjectUndo(go, name);
            }
            go.GetComponent<MeshRenderer>().sharedMaterials = terrace.GetComponent<MeshRenderer>().sharedMaterials;
            go.GetComponent<MeshFilter>().sharedMesh = Bake("BeachBarSteps", floor.vertices, floor.faces, floor.uv);
            var walk = go.GetComponent<MeshCollider>();
            walk.sharedMesh = Bake("BeachBarStepsWalk", floor.top, new[] { floor.collision }, null);
            Physics.SyncTransforms();
            foreach (float x in new[] { 22.3f, 28f, 33.7f })
            for (int i = 0; i <= 120; i++)
            {
                float z = start + .001f + i * .0999f;
                float expected = Mathf.Lerp(bottom, height, (z - start) / (steps * tread)) - .012f;
                if (!walk.Raycast(new Ray(new Vector3(x, 10, z), Vector3.down), out var point, 15)
                    || Mathf.Abs(point.point.y - expected) > .002f)
                    throw new InvalidOperationException($"Beach deck gap at {x}, {z}");
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            SceneView.lastActiveSceneView?.LookAt(new Vector3(28, 2, 72), Quaternion.Euler(18, -20, 0), 11);
            Debug.Log($"Beach deck verified: {steps} steps, rise {rise}, level from {last} to {landing}");
        }

        [MenuItem("Tools/Finduck/Apply resort terraces")]
        internal static void Apply(){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/Finduck Terrain Base.unity" ||
                Application.isPlaying || !FinduckTerrainBase.Shifted(scene))throw new System.InvalidOperationException("Expected shifted Terrain Base");
            var settings=FinduckTerrainSettings.Load();
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Undo.RecordObject(settings,"Resort layout");
            settings.resortFloors=true;
            var gate=settings.routes.Single(r=>r.name=="Pool gate");
            if(gate.points.Last()==new Vector2(-27,13) || gate.points.Last()==new Vector2(-28,10.5f)){
                gate.points[1]=new Vector2(-37,15);
                gate.points[2]=new Vector2(-33,17.5f);
                gate.points[3]=new Vector2(-28.7f,18);
            }
            var outline=settings.terrace.ToList();
            int start=outline.IndexOf(new Vector2(33,42));
            int end=outline.IndexOf(new Vector2(25,44));
            if(start>=0 && end==start+12){
                outline.RemoveRange(start,end-start);
                outline.InsertRange(start,new Vector2[]{new(33,45),new(37,45),new(37,60),
                    new(34,60),new(34,67),new(24,67),new(24,61),new(19,61),
                    new(19,57),new(14,57),new(14,50),new(25,50)});
                settings.terrace=outline.ToArray();
            }
            var tiles=scene.GetRootGameObjects().Single(g=>g.name=="Individual floor tiles").transform;
            var tile=tiles.Find("Floor2x2 (8, 28)");
            var neighbour=tiles.Find("Floor2x2 (9, 28)");
            if(tile && neighbour && Vector3.Distance(tile.position,new Vector3(17,3.2f,56.3f))<.15f){
                Undo.RecordObject(tile,"Seat displaced plaza tile");
                tile.position=neighbour.position-Vector3.right*2;
                PrefabUtility.RecordPrefabInstancePropertyModifications(tile);
            }
            FinduckTerrainBase.ApplySettings(settings);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            AssetDatabase.SaveAssetIfDirty(scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshFilter>().sharedMesh);
            Undo.CollapseUndoOperations(group);
        }

        public static void Update(Scene scene,FinduckTerrainSettings layout,MeshCollider terrain)
        {
            var roots=scene.GetRootGameObjects();
            var go=roots.SingleOrDefault(g=>g.name==Label);
            if(go && (!go.TryGetComponent<MeshFilter>(out var filter) ||
                AssetDatabase.GetAssetPath(filter.sharedMesh)!=Folder+"ResortFloors.asset"))
                throw new InvalidOperationException("Unexpected terrace object.");
            if(!layout.resortFloors){
                if(go && go.activeSelf){Undo.RecordObject(go,Label);go.SetActive(false);}
                return;
            }
            var wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/Modern Villa/Materials/mv_WoodA.mat");
            var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/VillaEstate/Warm limestone.mat");
            var joint=AssetDatabase.LoadAssetAtPath<Material>(Folder+"CoastalRock.mat");
            if(!wood || !stone || !joint)throw new InvalidOperationException("Missing terrace finishes.");
            const string teakPath=Folder+"SunwashedTeak.mat";
            var teak=AssetDatabase.LoadAssetAtPath<Material>(teakPath);
            if(!teak){
                teak=new Material(wood);
                teak.SetColor("_BaseColor",new Color(2.05f,2.55f,3.05f));
                teak.SetFloat("_Smoothness",.23f);
                AssetDatabase.CreateAsset(teak,teakPath);
            }
            Physics.SyncTransforms();
            var floor=new FinduckResortFloors{terrain=terrain};
            floor.Build(layout);
            if(!go){
                go=new GameObject(Label,typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
                Undo.RegisterCreatedObjectUndo(go,Label);
            }
            Undo.RecordObject(go,Label);
            go.SetActive(true);
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials=new[]{teak,stone,joint};
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            go.GetComponent<MeshFilter>().sharedMesh=Bake("ResortFloors",floor.vertices,floor.faces,floor.uv);
            var collider=go.GetComponent<MeshCollider>();
            collider.sharedMesh=null;
            collider.sharedMesh=Bake("ResortDeckCollision",floor.top,new[]{floor.collision},null);
            Physics.SyncTransforms();
        }

        internal static Mesh ReviewPaving(FinduckTerrainSettings layout,MeshCollider ground){
            var floor=new FinduckResortFloors{terrain=ground};
            floor.Build(layout);
            return Bake("ReviewWalkFloors",floor.vertices,floor.faces,floor.uv);
        }

        static Mesh Bake(string name,List<Vector3> points,List<int>[] triangles,List<Vector2> tex)
        {
            var path=Folder+name+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=new Mesh{name=name};AssetDatabase.CreateAsset(mesh,path);}
            else Undo.RegisterCompleteObjectUndo(mesh,Label);
            mesh.Clear();
            mesh.SetVertices(points);
            if(tex!=null)mesh.SetUVs(0,tex);
            mesh.subMeshCount=triangles.Length;
            for(int k=0;k<triangles.Length;k++)mesh.SetTriangles(triangles[k],k);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            if(tex!=null)mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            return mesh;
        }

        void Quad(int material,Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool solid=false){
            void Add(List<Vector3> points,List<int> indices){
                int i=points.Count;
                points.AddRange(new[]{a,b,c,d});
                indices.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
            Add(vertices,faces[material]);
            float u=Vector3.Distance(a,d)/9f,v=Vector3.Distance(a,b)/9f;
            var start=new Vector2(a.x*.07f,a.z*.11f);
            uv.AddRange(new[]{start,start+new Vector2(0,v),start+new Vector2(u,v),start+new Vector2(u,0)});
            if(solid)Add(top,collision);
        }

        // Local U runs along each plank. Express the slope once for the boards,
        // the continuous joint bed and its walkable top.
        void Panel(float x,float z,float width,float depth,float start,float end,int material,
            bool raised=false,bool across=false){
            int rows=Mathf.CeilToInt(depth/(material==0?.25f:1f));
            int cols=Mathf.CeilToInt(width/(material==0?4f:1.5f));
            Vector3 P(float u,float v,float dy=0)=>new Vector3(across?x+v:x+u,
                Mathf.Lerp(start,end,v/depth)+dy,across?z+width-u:z+v);
            Quad(2,P(0,0,-.012f),P(0,depth,-.012f),P(width,depth,-.012f),P(width,0,-.012f),raised);
            for(int row=0;row<rows;row++)for(int col=0;col<cols;col++){
                float gap=material==0?.006f:.012f;
                float u0=width*col/cols+gap,u1=width*(col+1)/cols-gap;
                float v0=depth*row/rows+gap,v1=depth*(row+1)/rows-gap;
                Quad(material,P(u0,v0),P(u0,v1),P(u1,v1),P(u1,v0));
            }
            var corners=new[]{P(0,0),P(0,depth),P(width,depth),P(width,0)};
            for(int k=0;k<4;k++){
                var a=corners[k];var b=corners[(k+1)%4];
                var drop=Vector3.down*(raised?1.6f:.12f);
                Quad(material,a,a+drop,b+drop,b);
            }
        }

        float Surface(float x,float z){
            if(terrain.Raycast(new Ray(new Vector3(x,12,z),Vector3.down),out var hit,18))return hit.point.y;
            return 1.45f;
        }

        // Lay broken courses across the curve, sharing the same skewed seams.
        static Vector2 Edge(List<Vector2> line,float width,int i,float sign){
            var dir=(line[Mathf.Min(i+1,line.Count-1)]-line[Mathf.Max(0,i-1)]).normalized;
            float phase=i*1.73f+sign*2;
            return line[i]+Vector2.Perpendicular(dir)*(width*sign*(.374f+.029f*Mathf.Sin(phase)))
                +dir*(.083f*Mathf.Cos(phase));
        }
        void Paving(List<Vector2> line,float width,bool plaza,List<Vector2> rear,float rearWidth){
            Vector3 Corner(Vector2 p)=>new(p.x,Surface(p.x,p.y)+.042f,p.y);
            Vector2 Side(int i,float sign){
                var p=Edge(line,width,i,sign);
                if(plaza)p.x=Mathf.Min(p.x,13.96f);
                return p;
            }
            int stop=line.Count-1;
            if(plaza)while(stop>0 && line[stop-1].x>=14)stop--;
            int row=0;
            int start=0;
            // Flare into the two actual slab edges at the T instead of overlaying the paths.
            int join=rear==null?-1:rear.IndexOf(line[0]);
            if(join>=2 && join%5==0 && join+2<rear.Count && stop>5){
                start=5;
                var center=Edge(rear,rearWidth,join,-1);
                var end=(Side(start,-1)+Side(start,1))*.5f;
                for(int sign=-1;sign<=1;sign+=2){
                    var a=Edge(rear,rearWidth,join+2*sign,-1);
                    var b=Side(start,sign);
                    // Match the tangent of each bordering walk at the cut stone lip.
                    var first=Vector2.Lerp(a,center,.35f);
                    var last=b-(line[start]-line[start-1]).normalized*Vector2.Distance(a,b)*.38f;
                    Vector2 Lip(float t){
                        float u=1-t;
                        return u*u*u*a+3*u*u*t*first+3*u*t*t*last+t*t*t*b;
                    }
                    Vector2 Inside(float t)=>Vector2.MoveTowards(Vector2.Lerp(center,end,t),Lip(t),.016f);
                    for(int j=0;j<12;j++){
                        float t=j/12f+(j==0?.016f:j==6?.009f:0);
                        float u=(j+1)/12f-(j==5 || j==11?.009f:0);
                        var p=Corner(Lip(t));var q=Corner(Inside(t));
                        var r=Corner(Inside(u));var s=Corner(Lip(u));
                        if(sign<0)Quad(1,p,q,r,s);
                        else Quad(1,q,p,s,r);
                    }
                }
            }
            for(int i=start;i<stop;row++){
                int next=Mathf.Min(stop,i+(row%3==1?1:2));
                if(next==stop-1 && plaza)next=stop;
                var l=Side(i,-1);var r=Side(i,1);
                var ll=Side(next,-1);var rr=Side(next,1);
                void Slab(float a,float b){
                    Vector2 P(float u,float v)=>Vector2.Lerp(Vector2.Lerp(l,r,u),Vector2.Lerp(ll,rr,u),v);
                    float gap=.016f/Mathf.Max(.25f,Vector2.Distance(line[i],line[next]));
                    Quad(1,Corner(P(a,gap)),Corner(P(b,gap)),Corner(P(b,1-gap)),Corner(P(a,1-gap)));
                }
                float joint=.5f+(row%2==0?.14f:-.14f)+.055f*Mathf.Cos(row*2.4f);
                if(row%5==3)Slab(0,1);
                else {Slab(0,joint-.007f);Slab(joint+.007f,1);}
                i=next;
            }
        }

        void Build(FinduckTerrainSettings layout){
            // L-shaped pool. Stop each dry strip outside the coping.
            Panel(-28.6f,-.4f,4,19,1.49f,1.49f,0);
            Panel(-24.6f,18.6f,12,6.6f,1.49f,1.49f,0);
            Panel(-28.6f,18.6f,4,6.6f,1.49f,1.49f,0);
            Panel(-24.6f,18,12,.6f,1.49f,1.49f,1);
            Panel(-24.6f,-.4f,.55f,18.4f,1.49f,1.49f,1);
            Panel(-24,0,2.96f,4.96f,1.5f,1.5f,0);
            // Entrance axis and two landings between the villa and the guest wing.
            // Two continuous walks flank the palm bed. Return to the original
            // plaza tiles at each end instead of crossing them with stone strips.
            Panel(9,11,12,2,1.495f,1.495f,1);
            Panel(9,15,12,2,1.495f,1.495f,1);
            Panel(9,13,4,2,1.495f,1.495f,1);
            Panel(17,13,4,2,1.495f,1.495f,1);
            // Clear corridor between the garden chair and the long planter.
            Panel(31.55f,29.5f,1.25f,9,1.485f,1.485f,1);
            // Leave the original plaza paving exposed up to the last full tile row.
            // Continue the ramp boards and narrow side courses across the landing.
            Panel(22.55f,61,10.9f,5,1.49f,1.49f,0);
            Panel(22,61,.55f,5,1.49f,1.49f,1);
            Panel(33.45f,61,.55f,5,1.49f,1.49f,1);
            float y=layout.overlookHeight;
            Panel(22.55f,66,10.9f,12,1.49f,y,0,true);
            Panel(22,66,.55f,12,1.49f,y,1,true);
            Panel(33.45f,66,.55f,12,1.49f,y,1,true);
            Panel(22.55f,78,10.9f,.55f,y,y,1,true);
            Panel(22.55f,78.55f,10.9f,7.45f,y,y,0,true);
            Panel(22,78,.55f,8,y,y,1,true);
            Panel(33.45f,78,.55f,8,y,y,1,true);
            Panel(22,86,12,.55f,y,y,1,true);
            // Short runs of cut stone and a timber beach crossing follow the
            // terrain height. The terrain collider remains continuous under the gaps.
            foreach(var route in layout.routes.Where(r=>r.enabled)){
                bool beach=route.name=="Sand access";
                if(!beach && route.name!="Pool gate" && route.name!="Plaza link" && route.name!="Rear promenade")continue;
                var line=FinduckTerrainBase.Curve(route.points);
                if(!beach){
                    var rear=route.name=="Pool gate"?layout.routes.FirstOrDefault(r=>r.enabled && r.name=="Rear promenade"):null;
                    Paving(line,route.width,route.name=="Plaza link",rear==null?null:FinduckTerrainBase.Curve(rear.points),rear?.width??0);
                    continue;
                }
                for(int i=0;i+1<line.Count;i+=2){
                    var a=line[i];var b=line[i+2];
                    float half=route.width*.39f;
                    float Landing(Vector2 p)=>Surface(p.x,p.y)+.055f-.14f*Mathf.SmoothStep(0,1,(p.x-45)/3);
                    if(a.x<48)Panel(a.x,a.y-half,2*half,b.x-a.x,Landing(a),Landing(b),0,false,true);
                }
            }
        }
    }
}
