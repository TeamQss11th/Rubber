using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    internal static class FinduckHotel
    {
        [MenuItem("Tools/Finduck/Hotel roof and palm court")]
        internal static void RoofGarden(){
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.path!="Assets/_Project/Scenes/Test/Finduck Terrain Base.unity")
                throw new InvalidOperationException("Open Finduck Terrain Base in Edit Mode.");
            var roots=scene.GetRootGameObjects();
            var hotel=roots.Single(g=>g.name=="BuildingD").transform;
            const string label="Hotel roof garden";
            if(hotel.Find(label))return;
            var roof=hotel.Find("Level2 Floor");
            var upper=hotel.Find("Hotel third floor");
            Bounds Size(Transform t)=>t.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds)
                .Aggregate((a,b)=>{a.Encapsulate(b);return a;});
            var bounds=Size(roof);
            float y=bounds.max.y,lower=Size(upper.Find("Upper landing")).max.y;
            var hatch=roof.Cast<Transform>().Where(t=>t.name.StartsWith("Roof2x2") &&
                Mathf.Abs(Size(t).center.x+3)<.05f && Mathf.Abs(Size(t).center.z-18)<1.1f).ToArray();
            if(hatch.Length!=2 || Mathf.Abs(y-10.78f)>.05f || Mathf.Abs(y-lower-2.79f)>.05f)
                throw new InvalidOperationException($"Check hotel roof {bounds} {hatch.Length} {lower}");
            var teak=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/MapIsland/SunwashedTeak.mat");
            var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/VillaEstate/Warm limestone.mat");
            var dark=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/MapIsland/CoastalRock.mat");
            if(!teak || !stone || !dark)throw new InvalidOperationException("Missing finishes");
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            try{
                Transform Add(GameObject g,Transform parent){
                    Undo.RegisterCreatedObjectUndo(g,label);
                    Undo.SetTransformParent(g.transform,parent,label);
                    return g.transform;
                }
                var garden=Add(new GameObject(label),hotel);
                var zone=Add(new GameObject("Roof access"),garden);
                void Block(string name,Material mat,float x,float bottom,float z,float w,float h,float d,bool solid=true){
                    var t=Add(GameObject.CreatePrimitive(PrimitiveType.Cube),zone);
                    t.name=name;
                    t.position=new Vector3(x,bottom+h*.5f,z);
                    t.localScale=new Vector3(w,h,d);
                    t.GetComponent<MeshRenderer>().sharedMaterial=mat;
                    if(!solid)Undo.DestroyObjectImmediate(t.GetComponent<BoxCollider>());
                }
                void Put(string path,float x,float bottom,float z,float yaw=0,float scale=1){
                    var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/"+path+".prefab");
                    if(!asset)throw new InvalidOperationException(path);
                    var t=Add((GameObject)PrefabUtility.InstantiatePrefab(asset,scene),zone);
                    Undo.RecordObject(t,label);
                    t.rotation=Quaternion.Euler(0,yaw,0);
                    t.localScale*=scale;
                    var b=Size(t);
                    t.position+=new Vector3(x-b.center.x,bottom-b.min.y,z-b.center.z);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                foreach(var tile in hatch){
                    Undo.RecordObject(tile.gameObject,label);
                    tile.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(tile.gameObject);
                }
                for(int i=0;i<2;i++){
                    var t=Add(UnityEngine.Object.Instantiate(hotel.Find("Level0/Stairs").gameObject),zone);
                    var size=Size(t).size;
                    t.localScale=Vector3.Scale(t.localScale,new Vector3(.98f/size.x,(y-lower)/size.y,4/size.z));
                    var b=Size(t);
                    t.position+=new Vector3(-3.49f+i*.98f-b.center.x,lower-b.min.y,18-b.center.z);
                    t.GetComponent<MeshCollider>().enabled=false;
                }
                var slope=Add(new GameObject("Roof stair contact"),zone);
                slope.position=new Vector3(-3,(y+lower)/2,18);
                slope.rotation=Quaternion.Euler(Mathf.Atan2(y-lower,4)*Mathf.Rad2Deg,0,0);
                var box=Undo.AddComponent<BoxCollider>(slope.gameObject);
                box.size=new Vector3(1.98f,.1f,Vector2.Distance(new Vector2(4,y),new Vector2(0,lower)));
                box.center=Vector3.down*.05f;
                const string rail="railing/Railing2m";
                foreach(float x in new[]{-4.05f,-1.95f})
                    foreach(float z in new[]{17,19})Put(rail,x,y,z,90);
                Put(rail,-3,y,20.05f);
                zone=Add(new GameObject("Parapet and timber deck"),garden);
                float left=bounds.min.x+.12f,right=bounds.max.x-.12f;
                float front=bounds.min.z+.12f,back=bounds.max.z-.12f;
                foreach(float x in new[]{left,right})
                    Block("Parapet",stone,x,y,(front+back)/2,.2f,.92f,back-front+.2f);
                foreach(float z in new[]{front,back})
                    Block("Parapet",stone,(left+right)/2,y,z,right-left-.2f,.92f,.2f);
                // Keep a white perimeter walk and a clear landing at the stair.
                Block("Deck bed",dark,-2.5f,y,8.5f,9,.045f,10);
                for(int i=0;i<40;i++)
                    Block("Teak",teak,-2.5f,y+.045f,3.625f+i*.25f,9,.014f,.243f,false);
                float deck=y+.059f;
                zone=Add(new GameObject("Shaded salon"),garden);
                foreach(float x in new[]{-6.65f,-2.35f}){
                    foreach(float z in new[]{4f,9.15f})Block("Pier",stone,x,deck,z,.21f,2.55f,.21f);
                    Block("Beam",teak,x,deck+2.55f,6.575f,.19f,.19f,5.7f,false);
                }
                for(int i=0;i<15;i++)Block("Sun screen",teak,-4.5f,deck+2.74f,3.8f+i*.39f,5,.14f,.17f,false);
                Put("furniture/LoungeChair",-5.7f,deck,5.8f,63);
                Put("furniture/LoungeChair",-3.3f,deck,6.9f,244);
                Put("furniture/CouchTableB",-4.5f,deck,6.35f);
                Put("Plants/PottedPlantB",-5.95f,deck,8.4f);
                Put("furniture/Lounger",.18f,deck,6.15f,177);
                Put("furniture/Lounger",.42f,deck,9.5f,171);
                Put("Plants/VasePalmSmall",1.15f,deck,12.45f);
                void Bed(float x,float bottom,float z,float w,float d){
                    Block("Limestone planter",stone,x,bottom,z,w,.44f,d);
                    Block("Planting bed",dark,x,bottom+.44f,z,w-.24f,.025f,d-.24f,false);
                    foreach(float dx in new[]{-.32f,0,.32f})
                        Put("Plants/Shrub",x+w*dx,bottom+.39f,z,dx*140,1.3f);
                }
                Bed(-5.3f,y,22.65f,4.3f,1.45f);
                Bed(.55f,y,22.65f,3.5f,1.45f);
                Put("Plants/PalmC",.75f,y+.34f,22.55f,37,.65f);
                Put("furniture/GardenChair",.2f,y,18,22);
                Put("furniture/GardenChair",1.55f,y,19.8f,-118);
                Put("furniture/CouchTableC",.38f,y,19.45f);
                zone=Add(new GameObject("Palm court"),hotel.parent);
                Bed(15,1.45f,14,4,2);
                Put("Plants/PalmB",14.65f,1.78f,14,42,.93f);
                Put("Plants/PlantC",16.28f,1.85f,14.47f,52);
                Put("Plants/PlantB",13.6f,1.85f,13.58f,120);
                foreach(float z in new[]{9.65f,18.35f}){
                    Bed(15,1.42f,z,4.6f,1.25f);
                    Put("Plants/PlantC",14,1.8f,z,37);
                    Put("Plants/PlantB",16,1.8f,z,142);
                }
                FinduckResortFloors.Update(scene,FinduckTerrainSettings.Load(),
                    roots.Single(o=>o.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshCollider>());
                Physics.SyncTransforms();
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
            }catch{Undo.RevertAllDownToGroup(group);throw;}
        }
        [MenuItem("Tools/Finduck/Build guest wing second floor")]
        internal static void GuestFloor(){
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.path!="Assets/_Project/Scenes/Test/Finduck Terrain Base.unity")
                throw new InvalidOperationException("Open Finduck Terrain Base in Edit Mode.");
            var roots=scene.GetRootGameObjects();
            var wing=roots.Single(g=>g.name=="Beach Villa - Expanded Grounds").transform.Find("Guest wing - vendor BuildingC");
            const string label="Guest wing - second floor";
            var existing=wing.Find(label);
            if(existing && existing.Find("Gallery stairs/Walking slope"))return;
            var tiles=wing.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Roof2x2")
                && (!existing || !r.transform.IsChildOf(existing))).ToArray();
            var slab=tiles.Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
            if(tiles.Length!=36 || Vector3.Distance(slab.min,new Vector3(25.89f,3.95f,7.9f))>.05f)
                throw new InvalidOperationException($"Unexpected guest roof {tiles.Length} {slab}");
            float y=slab.max.y;
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            try{
                Transform Group(string name,Transform parent){
                    var go=new GameObject(name);
                    Undo.RegisterCreatedObjectUndo(go,label);
                    Undo.SetTransformParent(go.transform,parent,label);
                    go.transform.localPosition=Vector3.zero;
                    return go.transform;
                }
                var root=existing?existing:Group(label,wing);
                var zone=existing?root.Find("Gallery stairs"):Group("Gallery stairs",root);
                Bounds Extent(Transform t)=>t.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds)
                    .Aggregate((a,b)=>{a.Encapsulate(b);return a;});
                void Seat(Transform t,float x,float bottom,float z){
                    var b=Extent(t);
                    t.position+=new Vector3(x-b.center.x,bottom-b.min.y,z-b.center.z);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                void Part(string path,float x,float z,float yaw=0,float height=0,float width=1,float pitch=0){
                    var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/"+path+".prefab");
                    if(!asset)throw new InvalidOperationException(path);
                    var obj=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);
                    Undo.RegisterCreatedObjectUndo(obj,label);
                    var t=obj.transform;
                    Undo.SetTransformParent(t,zone,label);
                    Undo.RecordObject(t,label);
                    t.rotation=Quaternion.Euler(pitch,0,0)*Quaternion.Euler(0,yaw,0);
                    t.localScale=Vector3.Scale(t.localScale,new Vector3(width,1,1));
                    Seat(t,x,y+height,z);
                }
                const string roof="roof/Roof2x2",rail="railing/Railing2m",glass="Windows/WindowStraight",wall="Walls/Wall2x2,5";
                float rise=y-1.45f;
                float angle=Mathf.Atan2(rise,4)*Mathf.Rad2Deg;
                void FinishFlight(){
                    // Continuous contact across the tread noses, with flush endpoints.
                    var slope=Group("Walking slope",zone);
                    slope.rotation=Quaternion.Euler(angle,0,0);
                    slope.position=new Vector3(24.89f,y-rise*.5f,18);
                    var box=Undo.AddComponent<BoxCollider>(slope.gameObject);
                    box.size=new Vector3(1.84f,.12f,Mathf.Sqrt(16+rise*rise));
                    box.center=Vector3.down*.06f;
                    for(int i=0;i<2;i++){
                        var c=zone.Find("Gallery flight "+i).GetComponent<MeshCollider>();
                        Undo.RecordObject(c,label);
                        c.enabled=false;
                    }
                    Part("railing/RailingPost",23.94f,20,90,-rise);
                    Part("railing/RailingPost",23.94f,18,90,-rise*.5f);
                    Physics.SyncTransforms();
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                    Undo.CollapseUndoOperations(group);
                }
                if(existing){FinishFlight();return;}
                // The gallery lands on the hotel side, clear of the lower rooms.
                Part(roof,24.89f,15,0,-.30f);
                Part(rail,24.89f,14);
                Part(rail,23.94f,15,90);
                var stairs=roots.Single(o=>o.name=="BuildingD").transform.Find("Level0/Stairs");
                for(int i=0;i<2;i++){
                    var step=UnityEngine.Object.Instantiate(stairs,zone,true);
                    Undo.RegisterCreatedObjectUndo(step.gameObject,label);
                    step.name="Gallery flight "+i;
                    var size=Extent(step).size;
                    step.localScale=Vector3.Scale(step.localScale,new Vector3(.92f/size.x,rise/size.y,4f/size.z));
                    Seat(step,24.43f+i*.92f,1.45f,18);
                }
                Part(rail,23.94f,18,90,-rise,Mathf.Sqrt(16+rise*rise)/2,angle);
                zone=Group("Seaside gallery",root);
                for(int i=0;i<6;i++){
                    float z=17+2*i;
                    Part(i==0 || i==4?wall:glass,26.11f,z,90);
                    if(i!=1)Part(i==0 || i==5?wall:glass,31.88f,z,-90);
                    Part(rail,33.95f,z,90);
                    for(int j=0;j<3;j++)Part(roof,27+2*j,z,0,2.5f);
                }
                for(int i=0;i<3;i++){
                    Part(i==1?wall:glass,27+2*i,27.87f);
                    if(i!=1)Part(glass,27+2*i,16.13f,180);
                    Part(rail,27+2*i,8.04f);
                    Part(rail,26,9+2*i,90);
                }
                for(int i=0;i<4;i++)Part(rail,31.96f,9+2*i,90);
                Part(rail,33,16.04f);
                Part(rail,33,27.96f);
                zone=Group("Reading room and sun terrace",root);
                Part("furniture/Lounger",30.8f,10.5f,184);
                Part("furniture/Lounger",28.7f,10.6f,175);
                Part("furniture/CouchTableB",29.75f,10.8f);
                Part("Plants/PottedPlantB",26.9f,9.1f);
                Part("Plants/VasePalmSmall",31.1f,14.8f);
                Part("Plants/PottedPlantA",33,26.9f);
                Part("furniture/LoungeChair",27.4f,24.6f,125);
                Part("furniture/LoungeChair",30.55f,24.4f,232);
                Part("furniture/CouchTableD",29,23.6f);
                Part("Plants/VasePalmSmall",30.8f,26.8f);
                Part("Plants/PottedPlantB",27,17.4f);
                zone=root.Find("Gallery stairs");
                FinishFlight();
            }catch{Undo.RevertAllDownToGroup(group);throw;}
        }
        [MenuItem("Tools/Finduck/Build hotel third floor")]
        internal static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.name!="Finduck Terrain Base" || !FinduckTerrainBase.Shifted(scene))
                throw new InvalidOperationException("Open the shifted Finduck Terrain Base in Edit Mode.");
            var roots=scene.GetRootGameObjects();
            var building=roots.Single(g=>g.name=="BuildingD").transform;
            var terrain=roots.Single(g=>g.name=="Island terrain - lawns, rock and promenade").GetComponent<MeshCollider>();
            const string label="Hotel third floor";
            Undo.IncrementCurrentGroup();
            int undoGroup=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(label);
            try {
                FinduckResortFloors.Update(scene,FinduckTerrainSettings.Load(),terrain);
                if(!building.Find(label)){
                    var floor=building.Find("Level1 Floor");
                    var roof=building.Find("Level2 Floor");
                    float Height(Transform t)=>t.GetComponentsInChildren<MeshRenderer>().Max(r=>r.bounds.max.y);
                    float pitch=Height(roof)-Height(floor);
                    if(Mathf.Abs(pitch-2.79f)>.05f)throw new InvalidOperationException($"Unexpected floor spacing {pitch}");
                    var root=new GameObject(label);
                    Undo.RegisterCreatedObjectUndo(root,label);
                    Undo.SetTransformParent(root.transform,building,label);
                    root.transform.localPosition=Vector3.zero;
                    Transform Copy(string path,float rise){
                        var source=building.Find(path);
                        var copy=UnityEngine.Object.Instantiate(source,root.transform,true);
                        copy.name=source.name;
                        copy.position=source.position+Vector3.up*rise;
                        Undo.RegisterCreatedObjectUndo(copy.gameObject,label);
                        return copy;
                    }
                    // Use the intermediate slab with its existing two-tile stairwell.
                    Copy("Level1 Floor",pitch).name="Upper landing";
                    var shell=Copy("Level1",pitch);
                    foreach(Transform t in shell)
                        if(t.name.StartsWith("PoolLight",StringComparison.Ordinal))t.gameObject.SetActive(false);
                    foreach(var light in shell.GetComponentsInChildren<Light>(true))light.enabled=false;
                    float step=Height(floor)-building.Find("Level0/Stairs").GetComponent<MeshRenderer>().bounds.min.y;
                    Copy("Level0/Stairs",step);
                    Copy("Level0/Stairs (1)",step);
                    Undo.RecordObject(roof,label);
                    roof.position+=Vector3.up*pitch;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(roof);
                }
                var upper=building.Find(label);
                if(!upper.Find("Stair threshold")){
                    var tile=building.Find("Level1 Floor/Roof2x2 (32)");
                    var stair=upper.Find("Stairs").GetComponent<MeshRenderer>().bounds;
                    var bounds=tile.GetComponent<MeshRenderer>().bounds;
                    float gap=bounds.min.z-stair.max.z;
                    if(gap<=0 || gap>1)throw new InvalidOperationException("Unexpected stair footprint");
                    var strip=UnityEngine.Object.Instantiate(tile,upper,true);
                    strip.name="Stair threshold";
                    Undo.RegisterCreatedObjectUndo(strip.gameObject,label);
                    var axis=strip.InverseTransformDirection(Vector3.forward);
                    var scale=strip.localScale;
                    scale[Mathf.Abs(axis.x)>.9f?0:Mathf.Abs(axis.y)>.9f?1:2]*=gap/bounds.size.z;
                    strip.localScale=scale;
                    strip.position+=bounds.center-Vector3.forward*(bounds.size.z+gap)*.5f
                        -strip.GetComponent<MeshRenderer>().bounds.center;
                }
                if(!upper.Find("Sea lounge")){
                    var shell=upper.Find("Level1");
                    var group=new GameObject("Sea lounge");
                    Undo.RegisterCreatedObjectUndo(group,label);
                    Undo.SetTransformParent(group.transform,upper,label);
                    group.transform.localPosition=Vector3.zero;
                    Transform Place(Transform src,Vector3 offset){
                        var t=UnityEngine.Object.Instantiate(src,group.transform,true);
                        t.name=src.name;
                        t.position=src.position+offset;
                        Undo.RegisterCreatedObjectUndo(t.gameObject,label);
                        return t;
                    }
                    var wall=shell.Find("Wall2x2,5");
                    var last=shell.Find("Railing2m (8)").GetComponent<Renderer>().bounds;
                    var size=wall.GetComponent<Renderer>().bounds;
                    Place(wall,Vector3.forward*(last.max.z-size.min.z)).name="East corner";
                    var rail=shell.Find("Railing1m");
                    var link=Place(rail,Vector3.zero);
                    link.Rotate(Vector3.up,90,Space.World);
                    var support=shell.Find("mv_WallSupportElement").GetComponent<Renderer>().bounds;
                    var span=size.min.x-support.max.x;
                    var scale=link.localScale;
                    var axis=link.InverseTransformDirection(Vector3.right);
                    scale[Mathf.Abs(axis.x)>.9f?0:2]*=span/link.GetComponent<Renderer>().bounds.size.x;
                    link.localScale=scale;
                    link.position+=new Vector3(support.max.x+span*.5f,last.center.y,support.center.z)
                        -link.GetComponent<Renderer>().bounds.center;
                    foreach(var t in new[]{rail,shell.Find("RailingCorner1m")}){
                        Undo.RecordObject(t.gameObject,label);
                        t.gameObject.SetActive(false);
                    }
                    var up=Vector3.up*(size.center.y-building.Find("Level1/Wall2x2,5").GetComponent<Renderer>().bounds.center.y);
                    foreach(string item in new[]{"CurtainC","CurtainA (2)","LoungerC Variant","CouchTableB","BookC"})
                        Place(building.Find("Level1 Objects/"+item),up);
                    var sofa=building.Find("Level0 Objects/Couch Group");
                    var delta=new Vector3(0,size.min.y-sofa.GetComponentsInChildren<Renderer>().Min(r=>r.bounds.min.y),12);
                    Place(sofa,delta);
                }
                Furnish(upper);
                CoffeeCorner(upper);
                Physics.SyncTransforms();
                Undo.CollapseUndoOperations(undoGroup);
            } catch {
                Undo.RevertAllDownToGroup(undoGroup);
                throw;
            }
        }
        internal static void CoffeeCorner(Transform upper)
        {
            var lounge=upper.Find("Sea lounge");
            const string label="Coffee and terrace";
            var previous=lounge.Find(label);
            if(previous){
                var desk=previous.Find("DiningTable");
                if(!desk)return;
                var surface=desk.GetComponent<MeshRenderer>();
                var before=surface.bounds;
                if(Mathf.Abs(before.size.y-1.01f)>.01f)return;
                Undo.RecordObject(desk,label);
                var scale=desk.localScale;
                scale.y*=.75f/before.size.y;
                desk.localScale=scale;
                desk.position+=Vector3.up*(before.min.y-surface.bounds.min.y);
                PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
                foreach(Transform t in previous){
                    if(t.name!="CoffeePot" && t.name!="VaseB" && t.name!="SaucerB" && t.name!="CoffeeCupC")continue;
                    Undo.RecordObject(t,label);
                    t.position+=Vector3.up*(.75f-before.size.y);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                return;
            }
            float floor=upper.Find("Upper landing/Roof2x2 (32)").GetComponent<Renderer>().bounds.max.y;
            Undo.IncrementCurrentGroup();
            int batch=Undo.GetCurrentGroup();
            try {
                var group=new GameObject(label);
                Undo.RegisterCreatedObjectUndo(group,label);
                Undo.SetTransformParent(group.transform,lounge,label);
                group.transform.localPosition=Vector3.zero;
                Bounds Put(string asset,float x,float z,float y,float yaw,float span,Transform source=null){
                    var go=source?UnityEngine.Object.Instantiate(source.gameObject,group.transform,true):
                        (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                            "Assets/Modern Villa/Prefabs/"+asset+".prefab"),group.transform);
                    Undo.RegisterCreatedObjectUndo(go,label);
                    var t=go.transform;
                    Bounds Size()=>go.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds)
                        .Aggregate((a,b)=>{a.Encapsulate(b);return a;});
                    t.rotation=Quaternion.Euler(0,yaw,0)*(source?source.rotation:Quaternion.identity);
                    if(asset=="furniture/DiningTable" && Size().size.x>Size().size.z)t.Rotate(Vector3.up,90,Space.World);
                    var b=Size();
                    t.localScale*=span/Mathf.Max(b.size.x,b.size.z);
                    if(asset=="furniture/DiningTable"){
                        var scale=t.localScale;
                        scale.y*=.75f/Size().size.y;
                        t.localScale=scale;
                    }
                    b=Size();
                    t.position+=new Vector3(x-b.center.x,y-b.min.y,z-b.center.z);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    return Size();
                }
                var counter=Put("furniture/DiningTable",-6.7f,10.74f,floor,0,2.85f);
                float top=counter.max.y;
                var chair=upper.parent.Find("Level0 Objects/DiningTableB Variant (1)/DiningChairB Variant (3)");
                Put(null,counter.max.x+.42f,10.09f,floor,86,.68f,chair);
                Put(null,counter.max.x+.45f,11.29f,floor,101,.7f,chair);
                Put("Props/CoffeePot",-6.81f,10.66f,top,35,.32f);
                Put("Props/VaseB",-6.87f,11.76f,top,15,.25f);
                foreach(float z in new[]{10.09f,11.29f}){
                    var saucer=Put("Props/SaucerB",-6.5f,z,top,0,.19f);
                    Put("Props/CoffeeCupC",-6.5f,z,saucer.max.y,z<11?25:120,.13f);
                }
                Put(null,-.82f,4.48f,floor,0,1.9f,lounge.Find("Couch Group/CouchD"));
                var side=Put("furniture/CouchTableB",-2.35f,4.18f,floor,0,.56f);
                Put("Props/DecorativeBowl",-2.35f,4.18f,side.max.y,0,.29f);
                Put("Plants/PottedPlantC",.98f,3.86f,floor,25,1.04f);
                Undo.CollapseUndoOperations(batch);
            } catch {
                Undo.RevertAllDownToGroup(batch);
                throw;
            }
        }

        internal static void Furnish(Transform upper)
        {
            var lounge=upper.Find("Sea lounge");
            const string label="Window reading nook";
            var existing=lounge.Find(label);
            if(existing && existing.Find("BookC").GetComponent<Renderer>().bounds.size.y<.1f)return;
            float floor=upper.Find("Upper landing/Roof2x2 (32)").GetComponent<Renderer>().bounds.max.y;
            var group=existing?existing.gameObject:new GameObject(label);
            if(!existing){
                Undo.RegisterCreatedObjectUndo(group,label);
                Undo.SetTransformParent(group.transform,lounge,label);
                group.transform.localPosition=Vector3.zero;
            }
            Bounds Put(string asset,float x,float z,float yaw,float y,float span){
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/"+asset+".prefab");
                var go=existing?existing.Cast<Transform>().Where(c=>c.name==prefab.name)
                    .OrderBy(c=>Mathf.Abs(c.position.z-z)).First().gameObject:
                    (GameObject)PrefabUtility.InstantiatePrefab(prefab,group.transform);
                if(existing)Undo.RecordObject(go.transform,label);
                else Undo.RegisterCreatedObjectUndo(go,label);
                var t=go.transform;
                t.rotation=Quaternion.Euler(0,yaw,asset=="Props/BookC"?90:0);
                Bounds Size()=>go.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds)
                    .Aggregate((a,b)=>{a.Encapsulate(b);return a;});
                var b=Size();
                t.localScale*=span/Mathf.Max(b.size.x,b.size.z);
                b=Size();
                t.position+=new Vector3(x-b.center.x,y-b.min.y,z-b.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                return Size();
            }
            var rug=Put("Props/CarpetB",-.7f,12.6f,0,floor+.004f,4.3f);
            Put("furniture/LoungeChair",-.55f,11.26f,73,rug.max.y,1.19f);
            Put("furniture/LoungeChair",-.55f,13.94f,-72,rug.max.y,1.19f);
            var table=Put("furniture/CouchTable",-.88f,12.6f,0,rug.max.y,.81f);
            Put("Props/BookC",-.89f,12.6f,14,table.max.y,.36f);
            Put("Plants/PottedPlantB",1.23f,10.22f,33,floor,1.14f);
            Put("Plants/PottedPlantA",-6.35f,7.2f,-22,floor,1.38f);
            Put("Plants/PottedPlantC",-4.9f,21.85f,14,floor+.012f,1.08f);
        }
    }
}
