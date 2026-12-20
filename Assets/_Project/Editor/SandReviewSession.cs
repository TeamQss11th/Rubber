using System.IO;
using UnityEditor;
using UnityEngine;
using Rubber.EditorTools;
using System.Linq;
[InitializeOnLoad] static class SandReviewSession{
 static SandReviewSession(){
    EditorApplication.update+=Run;
    EditorApplication.playModeStateChanged+=state=>{
        if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Finduck.GradeTest",false))return;
        SessionState.EraseBool("Finduck.GradeTest");
        try{WalkRoutes();}
        catch(System.Exception error){File.WriteAllText("Library/FinduckWalk.txt",error.ToString());}
        finally{EditorApplication.ExitPlaymode();}
    };
 }
 static void WalkRoutes(){
    var player=UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
        .Single(g=>g.name=="Beach Villa - Walkthrough");
    player.SetActive(true);
    var body=player.GetComponent<CharacterController>();
    var scene=player.gameObject.scene;
    var settings=FinduckTerrainSettings.Load();
    using var log=new StreamWriter("Library/FinduckWalk.txt");
    log.WriteLine($"play={Application.isPlaying} scene={scene.name} radius={body.radius} step={body.stepOffset}");
    var paths=settings.routes.Where(r=>r.enabled).ToDictionary(r=>r.name,r=>FinduckTerrainBase.Curve(r.points));
    var loop=paths["Villa to headland"].ToList();
    if(paths.TryGetValue("Rear promenade",out var rear))loop.AddRange(rear.Skip(1));
    loop.AddRange(paths["Garden return"].Skip(1));
    // Return via plaza, guest wing and the beach fork.
    int fork=loop.FindIndex(p=>Vector2.Distance(p,paths["Plaza link"][0])<.05f);
    if(fork>=0){
        loop.RemoveRange(fork+1,loop.Count-fork-1);
        loop.AddRange(paths["Plaza link"]);
        loop.AddRange(new Vector2[]{new(27,54),new(31,41),new(32,31),new(35.5f,30),new(35.5f,14)});
        loop.AddRange(paths["Beach walk"].AsEnumerable().Reverse());
        int start=loop.FindIndex(p=>p.y<-28);
        if(start>0)loop.RemoveRange(0,start);
        loop.Add(loop[0]);
        paths.Add("Loop",loop);
    }
    paths.Add("Overlook",new(){new(28,58),new(28,84)});
    if(scene.GetRootGameObjects().Any(o=>o.transform.Find("Hotel roof garden"))){
        paths.Add("Roof climb",new(){new(-3,21),new(-3,15),new(-4,12),new(-4,10)});
        paths.Add("Roof return",new(){new(-3,14),new(-3,21)});
        foreach(int z in new[]{12,16})paths.Add("Palm court "+z,new(){new(10,14),new(11,z),new(19,z),new(20,14)});
    }
    if(scene.GetRootGameObjects().Any(o=>o.transform.Find("Guest wing - vendor BuildingC/Guest wing - second floor"))){
        paths.Add("Guest ascent",new(){new(24.89f,21),new(24.89f,15),new(29,15),new(29,19),new(33,19),new(33,25)});
        paths.Add("Guest descent",new(){new(29,13),new(29,15),new(24.89f,15),new(24.89f,21)});
    }
    if(paths.TryGetValue("Rock lookout",out var spur)){
        var end=spur.Last();
        var forward=(end-spur[spur.Count-4]).normalized;
        var circuit=Enumerable.Range(0,33).Select(i=>{
            float t=i*Mathf.PI/16;
            return end+2.35f*(-forward*Mathf.Cos(t)+Vector2.Perpendicular(forward)*Mathf.Sin(t));
        });
        paths.Add("Coastal circuit",spur.Concat(circuit).ToList());
    }
    bool hotel=scene.GetRootGameObjects().Any(g=>g.name=="BuildingD" && g.transform.Find("Hotel third floor"));
    if(hotel)paths.Add("Hotel ascent",new(){new(-7,21),new(-7,15)});
    if(hotel)paths.Add("Lounge",new(){new(-7,15),new(-4,14),new(-4,9),new(-4,6)});
    foreach(var c in Physics.OverlapBox(new Vector3(29,2.4f,33),new Vector3(4,.7f,1.8f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
        log.WriteLine($"crossing {c.name} {c.bounds}");
    foreach(var path in paths){
        var start=path.Value[0];
        body.enabled=false;
        Physics.SyncTransforms();
        float y=Physics.RaycastAll(new Vector3(start.x,path.Key=="Hotel ascent"?6:path.Key=="Lounge" || path.Key=="Roof climb"?9:12,start.y),Vector3.down,18,~0,QueryTriggerInteraction.Ignore)
            .Where(h=>h.collider.gameObject.scene==scene && h.collider.transform.root!=player.transform.root)
            .Select(h=>h.point.y).DefaultIfEmpty(-5).Max();
        body.transform.position=new Vector3(start.x,y+body.height*.5f-body.center.y+.04f,start.y);
        body.enabled=true;
        body.Move(Vector3.down*.3f);
        int steps=0,air=0,longest=0,stuck=0;
        float length=0,vertical=-2;Vector3 airPoint=default;
        foreach(var goal in path.Value){
            for(int n=0;n<1400;n++){
                var pos=body.transform.position;
                var delta=new Vector3(goal.x-pos.x,0,goal.y-pos.z);
                if(delta.magnitude<.055f)break;
                if(body.isGrounded && vertical<0)vertical=-2;
                vertical=Mathf.Max(-30,vertical+Physics.gravity.y/50);
                body.Move(delta.normalized*(2.6f/50)+Vector3.up*(vertical/50));
                var moved=body.transform.position-pos;
                length+=moved.magnitude;
                steps++;
                air=body.isGrounded?0:air+1;
                if(air>longest){longest=air;airPoint=body.transform.position;}
                stuck=Vector3.Dot(moved,delta.normalized)<.005f?stuck+1:0;
                if(stuck>=10 || n==1399){stuck=10;break;}
            }
            if(stuck>=10)break;
        }
        log.WriteLine($"{path.Key} {(stuck>=10?"BLOCK":"finished")} {length:F1}m air={longest} at={airPoint} steps={steps} end={body.transform.position}");
        if(stuck>=10)foreach(var c in Physics.OverlapSphere(body.transform.position+Vector3.up*.85f,1.2f))
            log.WriteLine($"near {c.name} {c.bounds}");
    }
 }
 static void Run(){
    if(!File.Exists("Library/SandReview.request")||EditorApplication.isCompiling)return;
    string mode=File.ReadAllText("Library/SandReview.request").Trim();
    bool close=mode=="close";
    bool garden=mode=="garden";
    bool ridge=mode=="ridge";
    bool cliff=mode=="cliff";
    bool strand=mode=="strand";
    bool westBeach=mode=="west-beach";
    File.Delete("Library/SandReview.request");
    try{
        if(mode=="save-for-push"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/Finduck Terrain Base.unity" || Application.isPlaying)
                throw new System.InvalidOperationException("Expected terrain scene in edit mode");
            if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene))throw new System.InvalidOperationException("Scene save failed");
            File.WriteAllText("Library/SandReview.result","OK");
            return;
        }
        if(mode=="surface-audit"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.name!="Finduck Terrain Base" || Application.isPlaying)throw new System.InvalidOperationException();
            const string folder="Assets/_Project/Art/MapIsland/";
            var live=Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount)
                .SelectMany(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).GetRootGameObjects()).ToArray();
            var used=EditorUtility.CollectDependencies(live).Select(o=>AssetDatabase.GetAssetPath(o)).ToHashSet();
            var sources=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/") &&
                (p.EndsWith(".unity") || p.EndsWith(".prefab"))).ToArray();
            used.UnionWith(AssetDatabase.GetDependencies(sources,true));
            var candidates=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith(folder) &&
                System.Text.RegularExpressions.Regex.IsMatch(p.Substring(folder.Length),
                    @"^(NorthPavingRow\d{2}|TerrainBasePoolBed|FinduckTerrainSurface|IndividualTileEdges)\.asset$"));
            File.WriteAllLines("Library/FinduckUnused.txt",candidates.Where(p=>!used.Contains(p)));
            var ground=scene.GetRootGameObjects().Single(o=>o.name=="Island terrain - lawns, rock and promenade");
            var mesh=ground.GetComponent<MeshFilter>().sharedMesh;
            var collider=ground.GetComponent<MeshCollider>();
            if(collider.sharedMesh!=mesh || AssetDatabase.GetAssetPath(mesh)!=folder+"SetbackSurface.asset")
                throw new System.InvalidOperationException("Unexpected island");
            var test=Object.Instantiate(mesh);
            try{
                FinduckTerrainBase.CompactSurface(test);
                var p=mesh.vertices;var q=test.vertices;
                var u=mesh.uv;var v=test.uv;
                var a=mesh.normals;var b=test.normals;
                var c0=mesh.colors32;var c1=test.colors32;
                for(int sub=0;sub<mesh.subMeshCount;sub++){
                    var src=mesh.GetTriangles(sub);var dst=test.GetTriangles(sub);
                    if(src.Length!=dst.Length)throw new System.InvalidOperationException("Triangle count changed");
                    for(int k=0;k<src.Length;k++){
                        int i=src[k],j=dst[k];
                        if(!p[i].Equals(q[j])||!u[i].Equals(v[j])||!a[i].Equals(b[j])||!c0[i].Equals(c1[j]))
                            throw new System.InvalidOperationException("Surface changed");
                    }
                }
                string report=$"{mesh.vertexCount} {mesh.indexFormat} -> {test.vertexCount} {test.indexFormat}, {test.triangles.Length/3} triangles";
                Undo.RegisterCompleteObjectUndo(mesh,"Compact island surface");
                FinduckTerrainBase.CompactSurface(mesh);
                collider.sharedMesh=null;collider.sharedMesh=mesh;
                EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssetIfDirty(mesh);
                File.WriteAllText("Library/FinduckCompact.txt",report);
            }finally{Object.DestroyImmediate(test);}
            File.WriteAllText("Library/SandReview.result","OK");
            return;
        }
        if(mode=="cove-seam"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.name!="Finduck Terrain Base" || Application.isPlaying)throw new System.InvalidOperationException();
            var ground=scene.GetRootGameObjects().Single(o=>o.name=="Island terrain - lawns, rock and promenade");
            var mesh=ground.GetComponent<MeshFilter>().sharedMesh;
            var collider=ground.GetComponent<MeshCollider>();
            if(collider.sharedMesh!=mesh || !AssetDatabase.GetAssetPath(mesh).EndsWith("/SetbackSurface.asset"))
                throw new System.InvalidOperationException("Unexpected surface");
            Physics.SyncTransforms();
            Undo.RegisterCompleteObjectUndo(mesh,"Seat west cove sand");
            var old=mesh.vertices;
            int changed=FinduckTerrainBase.SeatCoveEdge(scene,mesh);
            var current=mesh.vertices;
            File.WriteAllLines("Library/CoveSeam.txt",new[]{"Filled "+changed}.Concat(
                Enumerable.Range(0,old.Length).Where(i=>old[i]!=current[i]).Select(i=>$"{old[i]:F3} => {current[i].y:F3}")));
            if(changed>0){
                mesh.RecalculateNormals();mesh.RecalculateBounds();
                collider.sharedMesh=null;collider.sharedMesh=mesh;
                EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssetIfDirty(mesh);
                SceneView.RepaintAll();
            }
        }
        if(mode=="roof-garden")FinduckHotel.RoofGarden();
        if(mode=="guest-floor")FinduckHotel.GuestFloor();
        if(mode=="dress-island"){
            FinduckIslandDesign.DressCoast();
            mode="sunset-entry";
        }
        if(mode=="coffee"){
            var s=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(s.name!="Finduck Terrain Base" || Application.isPlaying)throw new System.InvalidOperationException();
            FinduckHotel.CoffeeCorner(s.GetRootGameObjects().Single(g=>g.name=="BuildingD").transform.Find("Hotel third floor"));
            Physics.SyncTransforms();
        }
        if(mode=="nook"){
            var s=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(s.name!="Finduck Terrain Base" || Application.isPlaying)throw new System.InvalidOperationException();
            FinduckHotel.Furnish(s.GetRootGameObjects().Single(g=>g.name=="BuildingD").transform.Find("Hotel third floor"));
            Physics.SyncTransforms();
        }
        if(mode=="build-hotel"){
            FinduckHotel.Build();
            mode="hotel";
        }
        if(mode=="survey-hotel" || mode=="hotel"){
            var s=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(s.name!="Finduck Terrain Base" || Application.isPlaying)throw new System.InvalidOperationException();
            using var report=new StreamWriter("Library/Hotel.txt");
            Physics.SyncTransforms();
            for(float z=15;z<=21;z+=.25f)
                report.WriteLine($"stairs {z} "+string.Join(" ",Physics.RaycastAll(new Vector3(-7,12,z),Vector3.down,11)
                    .Select(h=>$"{h.collider.name}:{h.point.y:F2}")));
            foreach(var root in s.GetRootGameObjects())
            foreach(var t in root.GetComponentsInChildren<Transform>(true)){
                var r=t.GetComponent<MeshRenderer>();
                if(!r)continue;
                var b=r.bounds;
                if(b.max.x<-7 || b.min.x>5 || b.max.z<1 || b.min.z>25 || b.max.y<2)continue;
                string path=t.name;
                for(var parent=t.parent;parent;parent=parent.parent)path=parent.name+"/"+path;
                report.WriteLine($"{b.min.y:F2} {b.max.y:F2} {b.center} {b.size} {path}");
            }
        }
        if(mode=="walk-routes"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(Application.isPlaying || (scene.name!="Finduck Terrain Base" && scene.name!="Finduck Environment Review") || !FinduckTerrainBase.Shifted(scene))
                throw new System.InvalidOperationException("Expected shifted terrain.");
            SessionState.SetBool("Finduck.GradeTest",true);
            File.WriteAllText("Library/SandReview.result","OK");
            EditorApplication.EnterPlaymode();
            return;
        }
        if(mode=="branches"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.name!="Finduck Terrain Base" || !FinduckTerrainBase.Shifted(scene))
                throw new System.InvalidOperationException("Expected shifted terrain.");
            var layout=FinduckTerrainSettings.Load();
            Undo.RecordObject(layout,"Branch walks");
            layout.BranchWalks();
            layout.RefineGrounds();
            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssetIfDirty(layout);
            mode="plaza-link";
        }
        if(mode=="island-grades"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.name!="Finduck Terrain Base" || !FinduckTerrainBase.Shifted(scene))
                throw new System.InvalidOperationException("Expected shifted terrain.");
            var layout=FinduckTerrainSettings.Load();
            Undo.RecordObject(layout,"Contour paths");
            var outer=layout.routes.Single(r=>r.name=="Villa to headland").points;
            if(outer[0]==new Vector2(-2,-1) || outer[0]==new Vector2(1,-1))outer[0]=new Vector2(-2,-2.85f);
            var gardenRoute=layout.routes.Single(r=>r.name=="Garden return").points;
            if(outer[4]==new Vector2(-26,-47)){
                outer[3]=new(-15,-42);outer[4]=new(-25,-45);outer[5]=new(-34,-40);
                outer[6]=new(-37,-30);outer[7]=new(-42,-13);
            }
            if(gardenRoute[4]==new Vector2(-22,58)){
                gardenRoute[2]=new(-40,43);gardenRoute[3]=new(-31,50);
                gardenRoute[4]=new(-21,55);gardenRoute[5]=new(-12,60);
            }
            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssetIfDirty(layout);
            mode="plaza-link";
        }
        if(mode=="estate"){
            FinduckResortFloors.Apply();
            mode="plan";
        }
        if(mode=="sunset" || mode=="poolside"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var deck=scene.GetRootGameObjects().Single(g=>g.name=="Villa terraces - limestone and timber");
            using var report=new StreamWriter("Library/ResortCheck.txt");
            report.WriteLine("Deck count "+scene.GetRootGameObjects().Count(g=>g.name==deck.name));
            Physics.SyncTransforms();
            for(int x=27;x<=30;x++){
                float last=0,max=0;int missing=0;
                for(int j=0;j<=88;j++){
                    var hits=Physics.RaycastAll(new Vector3(x,10,65+j*.25f),Vector3.down,15);
                    float y=hits.Select(h=>h.point.y).DefaultIfEmpty(-10).Max();
                    if(j>0)max=Mathf.Max(max,Mathf.Abs(y-last));
                    if(y<0)missing++;
                    last=y;
                }
                report.WriteLine($"{x} step={max} missing={missing}");
            }
            report.WriteLine("tile "+scene.GetRootGameObjects().Single(g=>g.name=="Individual floor tiles").transform.Find("Floor2x2 (8, 28)").position);
        }
        if(mode=="estate-survey"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            using var report=new StreamWriter("Library/Estate.txt");
            var roots=scene.GetRootGameObjects();
            report.WriteLine(scene.path+" "+FinduckTerrainBase.Shifted(scene));
            foreach(var r in roots.SelectMany(g=>g.GetComponentsInChildren<Renderer>())){
                var p=r.bounds.center;
                if(p.x>10 && p.x<43 && p.z>45 && p.z<85 && r.bounds.max.y>1.7f && r.bounds.size.x<40)
                    report.WriteLine($"{r.transform.root.name}/{r.name} {p} {r.bounds.size}");
            }
            for(int x=14;x<=40;x+=2){
                var row=x+" ";
                for(int z=58;z<=88;z+=2){
                    var y=Physics.RaycastAll(new Vector3(x,10,z),Vector3.down,16).Where(h=>h.collider.gameObject.scene==scene).Select(h=>h.point.y).DefaultIfEmpty(-9).Max();
                    row+=$"{y:F1} ";
                }
                report.WriteLine(row);
            }
            File.WriteAllText("Library/SandReview.result","OK");
            return;
        }
        if(mode=="trail-before" || mode=="trail-after"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var mesh=scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshCollider>();
            var line=FinduckTerrainBase.Curve(FinduckTerrainSettings.Load().routes.Single(r=>r.name=="Villa to headland").points);
            Physics.SyncTransforms();
            int misses=0,count=0;
            float peak=0,sum=0;
            for(int k=1;k<line.Count-1;k++){
                var a=line[k];
                if(a.x>-14 || a.y>-28)continue;
                var side=Vector2.Perpendicular(line[k+1]-line[k-1]).normalized;
                bool Sample(Vector2 p,out RaycastHit hit)=>mesh.Raycast(new Ray(new Vector3(p.x,15,p.y),Vector3.down),out hit,25);
                if(!Sample(a+side,out var left)||!Sample(a-side,out var right)){misses++;continue;}
                float slope=Mathf.Atan(Mathf.Abs(left.point.y-right.point.y)/2)*Mathf.Rad2Deg;
                sum+=slope;peak=Mathf.Max(slope,peak);count++;
            }
            File.WriteAllText("Library/"+mode+".txt",$"samples={count} missing={misses} average={sum/Mathf.Max(1,count):F2} peak={peak:F2}");
        }
        if(mode=="setback"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.name!="Finduck Terrain Base" || Application.isPlaying)throw new System.InvalidOperationException();
            string copy="Library/BeforeSetback-"+System.DateTime.Now.ToString("yyyyMMddHHmmss")+".unity";
            if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene,copy,true))throw new IOException(copy);
            FinduckTerrainBase.SetBack();
        }
        if(mode=="west-grade"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var ground=scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade");
            var collider=ground.GetComponent<MeshCollider>();
            Physics.SyncTransforms();
            float max=0,bend=0;
            int misses=0;
            Vector3 worst=default;
            for(int z=-42;z<=-15;z++){
                float last=0,delta=0;
                for(int i=0;i<=72;i++){
                    float x=28+.76f*(z+28)+i*.25f-2;
                    if(!collider.Raycast(new Ray(new Vector3(x,12,z),Vector3.down),out var hit,20)){misses++;continue;}
                    float d=hit.point.y-last;
                    if(i>0 && Mathf.Abs(d)>max){max=Mathf.Abs(d);worst=hit.point;}
                    if(i>1)bend=Mathf.Max(bend,Mathf.Abs(d-delta));
                    last=hit.point.y;delta=d;
                }
            }
            File.AppendAllText("Library/WestGrade.txt",$"max={max:F4} bend={bend:F4} worst={worst} misses={misses}\n");
        }
        if(mode=="courtyard" || mode=="garden-grade"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/Finduck Terrain Base.unity" ||
               Application.isPlaying || !FinduckTerrainBase.Shifted(scene))throw new System.InvalidOperationException("Expected shifted Terrain Base");
            var layout=FinduckTerrainSettings.Load();
            if(mode=="courtyard"){
                Undo.RecordObject(layout,"Shape courtyard and walks");
                layout.ShapeCourtyard();
                FinduckTerrainBase.ApplySettings(layout);
                EditorUtility.SetDirty(layout);
                AssetDatabase.SaveAssetIfDirty(layout);
                AssetDatabase.SaveAssetIfDirty(scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshFilter>().sharedMesh);
            }
            Physics.SyncTransforms();
            float Ground(Vector2 p)=>Physics.RaycastAll(new Vector3(p.x,12,p.y),Vector3.down,18,~0,QueryTriggerInteraction.Ignore)
                .Where(h=>h.collider.gameObject.scene==scene && (h.collider.transform.root.name=="Island terrain - lawns, rock and promenade" ||
                    h.collider.transform.root.name=="Individual floor tiles")).Select(h=>h.point.y).DefaultIfEmpty(-10).Max();
            using var report=new StreamWriter("Library/CourtGrade.txt");
            foreach(var r in layout.routes.Where(r=>r.enabled)){
                var points=FinduckTerrainBase.Curve(r.points);
                float grade=0;int missed=0;Vector2 worst=default;
                for(int k=1;k<points.Count;k++){
                    float a=Ground(points[k-1]),b=Ground(points[k]);
                    if(a<0 || b<0){missed++;continue;}
                    float slope=Mathf.Abs(a-b)/Vector2.Distance(points[k-1],points[k]);
                    if(slope>grade){grade=slope;worst=points[k];}
                }
                report.WriteLine($"{r.name} missing={missed} peak={Mathf.Atan(grade)*Mathf.Rad2Deg:F1} at {worst}");
            }
            foreach(var p in new Vector2[]{new(15,7),new(15,14),new(15,23),new(-19,43),new(-17,72)})
                report.WriteLine($"{p} y={Ground(p):F2}");
        }
        if(mode=="headland"){
            var s=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(s.name!="Finduck Terrain Base" || Application.isPlaying || !FinduckTerrainBase.Shifted(s))throw new System.InvalidOperationException();
            var config=FinduckTerrainSettings.Load();
            var path=config.routes.Single(r=>r.name=="Rock lookout");
            if(path.points.Last()==new Vector2(-33,-56) || path.points.Last()==new Vector2(-45,-55)){
                Undo.RecordObject(config,"Move lookout onto ridge");
                var updated=FinduckTerrainSettings.HeadlandWalk();
                path.points=updated.points;
                path.widthScale=updated.widthScale;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssetIfDirty(config);
            }
            mode="plaza-link";
        }
        if(mode=="west-peaks"){
            var s=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(s.name!="Finduck Terrain Base" || Application.isPlaying || !FinduckTerrainBase.Shifted(s))throw new System.InvalidOperationException();
            var config=FinduckTerrainSettings.Load();
            Undo.RecordObject(config,"Raise west peaks");
            config.westSummitLift=6.8f;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            mode="plaza-link";
        }
        if(mode=="grade-profile" || mode=="grade-final"){
            var s=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(s.name!="Finduck Terrain Base" || Application.isPlaying)throw new System.InvalidOperationException();
            Physics.SyncTransforms();
            var ground=s.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshCollider>();
            var trail=FinduckTerrainBase.Curve(FinduckTerrainSettings.Load().routes.Single(r=>r.name=="Rock lookout").points);
            var end=trail.Last();
            var f=(end-trail[trail.Count-4]).normalized;
            float Y(Vector2 p)=>ground.Raycast(new Ray(new Vector3(p.x,25,p.y),Vector3.down),out var hit,32)?hit.point.y:-1;
            using var report=new StreamWriter("Library/"+mode+".txt");
            report.WriteLine("Peak "+ground.sharedMesh.vertices.Where(v=>v.x<0 && v.z< -20).OrderByDescending(v=>v.y).First());
            report.WriteLine("Approach "+string.Join(" ",trail.Where((p,i)=>i%5==0).Select(p=>Y(p).ToString("F2"))));
            report.WriteLine("Front "+string.Join(" ",Enumerable.Range(0,32).Select(i=>Y(end+i*f).ToString("F2"))));
            report.WriteLine("Inland "+string.Join(" ",Enumerable.Range(0,14).Select(i=>Y(end+i*4*(trail[0]-end).normalized).ToString("F2"))));
            mode="mountain";
        }
        if(mode=="plaza-link"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/_Project/Scenes/Test/Finduck Terrain Base.unity" ||
               Application.isPlaying || !FinduckTerrainBase.Shifted(scene))throw new System.InvalidOperationException("Expected shifted Terrain Base");
            var settings=FinduckTerrainSettings.Load();
            if(!settings.routes.Any(r=>r.name=="Plaza link")){
                Undo.RecordObject(settings,"Connect plaza");
                settings.routes=settings.routes.Append(FinduckTerrainSettings.PlazaLink()).ToArray();
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }
            FinduckTerrainBase.ApplySettings(settings);
            AssetDatabase.SaveAssetIfDirty(scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshFilter>().sharedMesh);
            mode="plan";
        }
        else if(mode=="plan" || mode=="align-gate"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            FinduckTerrainBase.ClearSetbackBasin(scene);
            AssetDatabase.ImportAsset(FinduckTerrainSettings.SetbackPath,ImportAssetOptions.ForceUpdate);
            var layout=FinduckTerrainSettings.Load();
            if(mode=="align-gate"){
                var defaults=ScriptableObject.CreateInstance<FinduckTerrainSettings>();
                defaults.TraceWalks();
                Undo.RecordObject(layout,"Realign pool approach");
                for(int i=0;i<3;i++)layout.routes[i]=defaults.routes[i];
                Object.DestroyImmediate(defaults);
                EditorUtility.SetDirty(layout);
                AssetDatabase.SaveAssetIfDirty(layout);
                mode="plan";
            }
            FinduckTerrainBase.ApplySettings(layout);
            File.WriteAllText("Library/PoolGate.txt",layout.routes[2].points[0].ToString());
            AssetDatabase.SaveAssetIfDirty(scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshFilter>().sharedMesh);
        }
        if(mode=="layout-survey"){
            using var wing=new StreamWriter("Library/Wing.txt");
            foreach(var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>())){
                var b=r.bounds;
                if(b.center.x>=22 && b.center.x<=35 && b.center.z>=6 && b.center.z<=30 && b.max.y>1.51f)
                    wing.WriteLine($"{r.transform.parent?.name}/{r.name} {b.min:F2} {b.max:F2}");
            }
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            using var log=new StreamWriter("Library/LayoutSurvey.txt");
            log.WriteLine(scene.path+" dirty="+scene.isDirty);
            foreach(var root in scene.GetRootGameObjects()){
                void Report(Transform t,string indent){
                    var rs=t.GetComponentsInChildren<Renderer>(true);
                    var b=rs.Length>0?rs[0].bounds:new Bounds(t.position,Vector3.zero);
                    foreach(var r in rs)b.Encapsulate(r.bounds);
                    log.WriteLine($"{indent}{t.name} {t.position:F1} {t.childCount} {b.min:F1} {b.max:F1}");
                }
                Report(root.transform,"");
                foreach(Transform t in root.transform)Report(t,"  ");
            }
            File.WriteAllText("Library/SandReview.result","OK");
            return;
        }
        if(mode=="check-builder"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var original=scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshFilter>().sharedMesh;
            var settings=Object.Instantiate(FinduckTerrainSettings.Load());
            Mesh baseline=null,changed=null;
            try{
                Physics.SyncTransforms();
                baseline=FinduckTerrainBase.Surface(scene,settings);
                bool same=baseline.vertices.SequenceEqual(original.vertices) && baseline.triangles.SequenceEqual(original.triangles)
                    && baseline.colors32.SequenceEqual(original.colors32);
                settings.ridgeHeight+=1;
                changed=FinduckTerrainBase.Surface(scene,settings);
                var before=baseline.vertices;
                // A shared seam vertex can split when the elevation changes.
                // Compare the upper surface by position rather than vertex order.
                Vector2Int Key(Vector3 p)=>Vector2Int.RoundToInt(new Vector2(p.x,p.z)*1000f);
                var after=changed.vertices.GroupBy(Key).ToDictionary(g=>g.Key,g=>g.Max(v=>v.y));
                int moved=0,central=0;
                float maximum=0;
                foreach(var group in before.GroupBy(Key)){
                    var p=group.First();
                    float delta=Mathf.Abs(group.Max(v=>v.y)-after[group.Key]);
                    if(delta<.0001f)continue;
                    moved++;
                    maximum=Mathf.Max(maximum,delta);
                    if(p.x>=-19 && p.x<=16 && p.z>=-3 && p.z<=23)central++;
                }
                var crest=before.Where(v=>v.x<-15 && v.z<-20).Max(v=>v.y);
                File.WriteAllText("Library/TerrainCheck.txt",$"same={same} original={original.vertexCount} baseline={before.Length} changed={changed.vertexCount} moved={moved} central={central} max={maximum} crest={crest}");
            }finally{
                Object.DestroyImmediate(settings);
                if(baseline)Object.DestroyImmediate(baseline);
                if(changed)Object.DestroyImmediate(changed);
            }
            File.WriteAllText("Library/SandReview.result","OK");
            return;
        }
        bool pool=mode=="pool";
        if(pool){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var hits=Physics.RaycastAll(new Vector3(FinduckTerrainBase.Shifted(scene)?-17:-7,20,9),Vector3.down,30);
            var details=hits.Select(h=>$"{h.collider.transform.root.name}/{h.collider.name} {h.point.y:F3}");
            var surfaces=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Rubber.World.VillaPoolWater>(true))
                .Select(w=>$"{w.name} surface={w.surface} active={w.isActiveAndEnabled} y={w.Height}");
            File.WriteAllLines("Library/PoolReview.txt",details.Concat(surfaces));
        }
        if(mode=="run")FinduckTerrainBase.Refine();
        var go=new GameObject("Sand review camera"){hideFlags=HideFlags.HideAndDontSave};var c=go.AddComponent<Camera>();var rt=RenderTexture.GetTemporary(1260,900,24);var prev=RenderTexture.active;
        try{var focus=strand?new Vector3(66,0,6):westBeach?new Vector3(19,0,-68):cliff?new Vector3(-24,1,78):pool?new Vector3(FinduckTerrainBase.Shifted(UnityEngine.SceneManagement.SceneManager.GetActiveScene())?-17:-7,1,9):garden?new Vector3(-23,1,46):ridge?new Vector3(-20,1,-32):close?new Vector3(55,1,40):new Vector3(4,0,4);go.transform.position=focus+(strand?new Vector3(58,17,-32):westBeach?new Vector3(32,22,-60):cliff?new Vector3(-38,24,62):pool?new Vector3(2,80,0):(garden||ridge)?new Vector3(64,34,-17):new Vector3(135,192,-68));go.transform.LookAt(focus);c.orthographic=true;c.orthographicSize=(strand||westBeach)?23:cliff?21:pool?13:(garden||ridge)?19:close?12:97;c.farClipPlane=900;c.targetTexture=rt;if(mode=="setback"||mode=="plan"){
            go.transform.position=new Vector3(6,180,9);
            go.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.left);
            c.orthographicSize=72;
        }
        if(mode=="sunset" || mode=="poolside"){
            var aim=mode=="sunset"?new Vector3(27,2,68):new Vector3(-19,1,11);
            go.transform.position=aim+(mode=="sunset"?new Vector3(42,36,-18):new Vector3(-40,40,16));
            go.transform.LookAt(aim);
            c.orthographicSize=mode=="sunset"?21:16;
            westBeach=true;
        }
        if(mode=="trail-before" || mode=="trail-after"){
            var aim=new Vector3(-26,4,-47);
            go.transform.position=aim+new Vector3(32,15,19);
            go.transform.LookAt(aim);
            c.orthographicSize=10;
            westBeach=true;
        }
        if(mode=="courtyard" || mode=="garden-grade"){
            bool yard=mode=="courtyard";
            var aim=yard?new Vector3(15,1,14):new Vector3(-21,2,52);
            go.transform.position=aim+(yard?new Vector3(26,60,-10):new Vector3(53,20,-22));
            go.transform.LookAt(aim);
            c.orthographicSize=yard?19:24;
            westBeach=true;
        }
        if(mode=="mountain" || mode=="summit"){
            var mesh=GameObject.Find("Island terrain - lawns, rock and promenade").GetComponent<MeshFilter>().sharedMesh;
            File.WriteAllText("Library/WestPeaks.txt",mesh.vertices.Where(v=>v.x<0 && v.z< -20).OrderByDescending(v=>v.y).First().ToString());
            var aim=new Vector3(-31,6,-48);
            go.transform.position=aim+(mode=="mountain"?new Vector3(47,19,44):new Vector3(-13,27,-56));
            go.transform.LookAt(aim);
            c.orthographicSize=23;
            westBeach=true;
        }
        if(mode=="west-shelf" || mode=="west-view" || mode=="west-entry"){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var line=FinduckTerrainBase.Curve(FinduckTerrainSettings.Load().routes.Single(r=>r.name=="Rock lookout").points);
            var end=line.Last();
            var f=(end-line[line.Count-4]).normalized;
            var forward=new Vector3(f.x,0,f.y);
            var deck=scene.GetRootGameObjects().Single(g=>g.name=="Villa terraces - limestone and timber").GetComponent<MeshCollider>();
            var ground=scene.GetRootGameObjects().Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshCollider>();
            var ray=new Ray(new Vector3(end.x,20,end.y),Vector3.down);
            if(deck.Raycast(ray,out _,24) || !ground.Raycast(ray,out var hit,24))
                throw new System.Exception("Unexpected coastal surface");
            File.WriteAllText("Library/CoastalGround.txt",$"Ground {hit.point:F3} Slope {Vector3.Angle(hit.normal,Vector3.up):F2}");
            var aim=hit.point;
            if(mode=="west-shelf"){
                go.transform.position=aim+forward*19+Vector3.Cross(Vector3.up,forward)*17+Vector3.up*13;
                go.transform.LookAt(aim);
                c.orthographicSize=9;
            }else{
                go.transform.position=aim+forward*(mode=="west-view"?3:-10)+Vector3.up*1.6f;
                go.transform.rotation=Quaternion.LookRotation(forward-Vector3.up*.16f);
                c.orthographic=false;c.fieldOfView=65;
            }
            westBeach=true;
        }
        if(mode=="coffee" || mode=="terrace-seat"){
            bool inside=mode=="coffee";
            go.transform.position=inside?new Vector3(-3.15f,9.62f,12.25f):new Vector3(-5,9.49f,2.55f);
            go.transform.LookAt(inside?new Vector3(-6.65f,8.81f,10.55f):new Vector3(-.95f,8.64f,4.22f));
            c.orthographic=false;
            c.fieldOfView=52;
            westBeach=true;
        }
        if(mode=="reading"){
            go.transform.position=new Vector3(-5.8f,9.54f,12.8f);
            go.transform.LookAt(new Vector3(-.7f,8.77f,12.6f));
            c.orthographic=false;
            c.fieldOfView=43;
            westBeach=true;
        }
        if(mode=="nook"){
            go.transform.position=new Vector3(-3,10.45f,13);
            go.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.left);
            c.nearClipPlane=.02f;
            c.orthographicSize=8.5f;
            westBeach=true;
        }
        if(mode=="junction" || mode=="east-hotel"){
            bool gate=mode=="junction";
            var aim=gate?new Vector3(-43,2,14):new Vector3(-2,6,15);
            go.transform.position=aim+(gate?new Vector3(2,40,-1):new Vector3(35,8,27));
            go.transform.LookAt(aim);
            c.orthographicSize=gate?6:14;
            westBeach=true;
        }
        if(mode=="deck-rest" || mode=="beach-rest" || mode=="cove-rest"){
            bool deck=mode=="deck-rest";
            var aim=deck?new Vector3(28,2.7f,82):mode=="beach-rest"?new Vector3(50,1,4):new Vector3(24,1,-56);
            c.useOcclusionCulling=false;
            go.transform.position=aim+(deck?new Vector3(18,25,-15):new Vector3(26,16,11));
            go.transform.LookAt(aim);
            c.orthographicSize=deck?6:13;
            westBeach=true;
        }
        if(mode=="guest-floor" || mode=="guest-stair"){
            var aim=new Vector3(29,4,18);
            go.transform.position=aim+(mode=="guest-floor"?new Vector3(31,12,-19):new Vector3(-29,14,-14));
            go.transform.LookAt(aim);
            c.orthographicSize=10;
            c.useOcclusionCulling=false;
            westBeach=true;
        }
        if(mode=="roof-garden" || mode=="hotel-plan"){
            var aim=mode=="hotel-plan"?new Vector3(11,4,14):new Vector3(-2,10,13);
            go.transform.position=aim+(mode=="hotel-plan"?new Vector3(7,85,-4):new Vector3(32,26,-18));
            go.transform.LookAt(aim);
            c.orthographicSize=mode=="hotel-plan"?23:13;
            c.useOcclusionCulling=false;
            westBeach=true;
        }
        if(mode=="cove-seam" || mode=="cove-before"){
            var aim=new Vector3(16,1.2f,-62);
            go.transform.position=aim+new Vector3(12,5,12);
            go.transform.LookAt(aim);
            c.orthographicSize=6;
            westBeach=true;
        }
        if(mode=="sunset-entry"){
            var aim=new Vector3(28,1.49f,58);
            go.transform.position=aim+new Vector3(27,24,-16);
            go.transform.LookAt(aim);
            c.orthographicSize=13;
            westBeach=true;
        }
        if(mode=="hotel" || mode=="survey-hotel" || mode=="marble"){
            bool stone=mode=="marble";
            var aim=stone?new Vector3(8,1,53):new Vector3(-3,6,13);
            go.transform.position=aim+(stone?new Vector3(10,55,-7):new Vector3(39,12,-22));
            go.transform.LookAt(aim);
            c.orthographicSize=stone?12:14;
            westBeach=true;
        }
        if(mode=="west-grade"){
            var center=new Vector3(32,1,-28);
            go.transform.position=center+new Vector3(34,24,-27);
            go.transform.LookAt(center);
            c.orthographicSize=14;
            westBeach=true;
            mode="west-grade";
        }
        c.Render();RenderTexture.active=rt;var tex=new Texture2D(1260,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1260,900),0,0);tex.Apply();File.WriteAllBytes((mode=="setback"||mode=="plan"||strand||westBeach||pool||garden||ridge||cliff)?"Docs/FinduckTerrain/"+mode+".jpg":close?"Docs/FinduckTerrain/plaza-beach.jpg":"Docs/FinduckTerrain/overview.jpg",tex.EncodeToJPG(92));Object.DestroyImmediate(tex);}
        finally{c.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(go);}
        File.WriteAllText("Library/SandReview.result","OK");
    }catch(System.Exception e){File.WriteAllText("Library/SandReview.result",e.ToString());}
 }
}

