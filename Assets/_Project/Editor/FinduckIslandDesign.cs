using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Rubber.World;
using Rubber.Gameplay.Ducks;
using Rubber.Gameplay.Ducks.Traits;
using Rubber.Gameplay.Interaction;
using Rubber.Gameplay.Player;
using UnityEngine.InputSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    public static class FinduckIslandDesign
    {
        const string Source = "Assets/_Project/Scenes/Test/map.unity";
        const string Destination = "Assets/_Project/Scenes/Test/Finduck Island.unity";
        const string Art = "Assets/_Project/Art/MapIsland/";
        const string Villa = "Assets/Modern Villa/Prefabs/";

        [MenuItem("Tools/Finduck/Dress island coast")]
        public static void DressCoast()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.path!="Assets/_Project/Scenes/Test/Finduck Terrain Base.unity")
                throw new InvalidOperationException("Open Finduck Terrain Base in Edit Mode.");
            const string label="Finduck - Coastal retreats";
            var existing=scene.GetRootGameObjects().SingleOrDefault(o=>o.name==label);
            if(existing && !existing.transform.Find("Sunset deck/BenchStraight"))return;
            Physics.SyncTransforms();
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Transform Group(string name,Transform parent=null){
                if(existing)return parent?parent.Find(name):existing.transform;
                var obj=new GameObject(name);
                Undo.RegisterCreatedObjectUndo(obj,label);
                if(parent)Undo.SetTransformParent(obj.transform,parent,label);
                return obj.transform;
            }
            var root=Group(label);
            var zone=Group("Plaza - palm cafe",root);
            bool updatingSeats=false;
            void Place(string path,float x,float z,float yaw,float scale=1){
                if(existing && !updatingSeats)return;
                var hit=Physics.RaycastAll(new Vector3(x,10,z),Vector3.down,10,~0,QueryTriggerInteraction.Ignore)
                    .Where(h=>h.collider.gameObject.scene==scene && h.collider.transform.root!=root && h.normal.y>.85f)
                    .OrderBy(h=>h.distance).FirstOrDefault();
                if(!hit.collider || hit.point.y<.15f || hit.point.y>3.2f)
                    throw new InvalidOperationException($"Check ground for {path} at {x},{z}");
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Villa+path+".prefab");
                if(!prefab)throw new InvalidOperationException(path);
                var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                Undo.RegisterCreatedObjectUndo(obj,label);
                var t=obj.transform;
                Undo.SetTransformParent(t,zone,label);
                Undo.RecordObject(t,label);
                t.rotation=Quaternion.Euler(0,yaw,0);
                t.localScale*=scale;
                var b=obj.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds)
                    .Aggregate((a,next)=>{a.Encapsulate(next);return a;});
                t.position+=hit.point-new Vector3(b.center.x,b.min.y,b.center.z);
                if(path.StartsWith("Plants/Palm") || path=="Plants/Shrub")t.position-=Vector3.up*.12f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
            void Seats(bool deck){
                if(existing){
                    var old=zone.Find("BenchStraight");
                    if(!old || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old.gameObject)!=Villa+"furniture/BenchStraight.prefab")return;
                    Undo.DestroyObjectImmediate(old.gameObject);
                }
                updatingSeats=true;
                if(deck){
                    Place("furniture/GardenChair",30.15f,80.5f,27);
                    Place("furniture/GardenChair",32,80.3f,-24);
                    Place("furniture/CouchTableC",31.1f,81.45f,0,.78f);
                }else{
                    Place("furniture/GardenChair",35.2f,52.6f,-60);
                    Place("furniture/GardenChair",35.1f,55.1f,-121);
                    Place("furniture/CouchTableB",34.7f,53.85f,0,.85f);
                    Place("Props/Sunshade",35.95f,54,31,.9f);
                }
                updatingSeats=false;
            }
            try{
                Place("Props/Sunshade",21,59.45f,13);
                Place("furniture/CouchTableD",21,57.95f,8,.82f);
                Place("furniture/GardenChair",19.62f,57.85f,77);
                Place("furniture/GardenChair",22.35f,57.6f,286);
                Place("Plants/VasePalmSmall",19.7f,60,31);
                Seats(false);
                Place("Plants/PottedPlantB",35.45f,56.6f,44);
                Place("Plants/VasePalmLarge",34.6f,59,132);
                zone=Group("Promenade - garden edge",root);
                Place("Plants/PalmB",18,64,22,.87f);
                Place("Plants/PalmC",15,66.8f,141,.68f);
                Place("Plants/Shrub",19.5f,63,32,.83f);
                Place("Plants/PlantC",17.6f,62.25f,188);
                Place("Plants/Shrub",16.3f,65.4f,74,.67f);
                Place("Plants/PalmA",38,62,113,.85f);
                Place("Plants/PlantB",36.6f,62.7f,37);
                Place("Plants/Shrub",38.7f,60.6f,128,.77f);
                zone=Group("Sunset deck",root);
                Place("furniture/Lounger",23.95f,82.9f,7);
                Place("furniture/Lounger",26.05f,82.7f,-6);
                Place("furniture/CouchTableB",25,82.65f,0,.62f);
                Place("Plants/VasePalmSmall",23.5f,79.6f,61);
                Seats(true);
                Place("Plants/PottedPlantB",32.7f,81.4f,122);
                zone=Group("Beach - boardwalk",root);
                Place("Props/Sunshade",49.5f,3,26);
                Place("furniture/Lounger",51.6f,1.5f,101);
                Place("furniture/Lounger",51.95f,4.45f,83);
                Place("furniture/CouchTableC",51.6f,3,9,.72f);
                Place("Plants/PalmC",45,-2,37,.82f);
                Place("Plants/Shrub",44,-3.6f,96,.69f);
                zone=Group("Beach - west cove",root);
                Place("Props/Sunshade",22,-55,77,.95f);
                Place("furniture/Lounger",23,-57.5f,157);
                Place("furniture/Lounger",25.3f,-55.8f,136);
                Place("furniture/CouchTableB",24,-56.4f,38,.7f);
                Place("Plants/PalmB",20,-52,112,.76f);
                Physics.SyncTransforms();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene);
            }catch{
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        [MenuItem("Tools/Finduck/Create exploration island")]
        public static void Build()
        {
            if (File.Exists(Destination)) { Debug.Log("Finduck Island already exists. Keeping the saved layout."); return; }
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != Source || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved map scene alone in Edit Mode.");
            var scratch = AssetDatabase.GenerateUniqueAssetPath("Assets/_Project/Scenes/Test/Finduck working copy.unity");
            if (!AssetDatabase.CopyAsset(Source, scratch)) throw new IOException(scratch);
            try
            {
                StripRetiredPreviewScripts(scratch);
                var copy = EditorSceneManager.OpenScene(scratch);
                new Layout(copy).Place();
                if (!EditorSceneManager.SaveScene(copy, Destination, true)) throw new IOException(Destination);
            }
            finally
            {
                EditorSceneManager.OpenScene(Source);
                AssetDatabase.DeleteAsset(scratch);
            }
        }

        // The source still points at two scripts moved into an Editor assembly. Unity exposes
        // both components as null, even though its missing-script count for the rig is zero.
        internal static void StripRetiredPreviewScripts(string copyPath)
        {
            if (copyPath == Source) throw new InvalidOperationException("Expected a scene copy.");
            var yaml = File.ReadAllText(copyPath);
            var ids = new List<string>();
            const string retired = @"m_Script: \{fileID: 11500000, guid: (?:e3eda0d54154ab246ab2416430ce5f80|9014bcbac17666b4b9b91a7149a4710a),";
            yaml = Regex.Replace(yaml, @"(?ms)^--- !u!114 &(?<id>\d+)\r?\n.*?(?=^--- !u!|\z)", block =>
            {
                if (!Regex.IsMatch(block.Value, retired)) return block.Value;
                ids.Add(block.Groups["id"].Value);
                return "";
            });
            if (ids.Count == 0) return;
            foreach (var id in ids)
                yaml = Regex.Replace(yaml, @"(?m)^  - component: \{fileID: " + id + @"\}\r?\n", "");
            File.WriteAllText(copyPath, yaml);
            AssetDatabase.ImportAsset(copyPath, ImportAssetOptions.ForceSynchronousImport);
        }

        sealed class Layout
        {
            readonly Scene scene;
            readonly PhysicsScene physics;
            readonly Transform island;
            readonly List<BeachVillaHideLocations.Spot> spots = new List<BeachVillaHideLocations.Spot>();
            Transform zone;
            public Layout(Scene target)
            {
                scene = target;
                physics = target.GetPhysicsScene();
                var root = new GameObject("Island - Exploration");
                SceneManager.MoveGameObjectToScene(root, target);
                island = root.transform;
                Physics.SyncTransforms();
            }
            Transform Group(string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(island, false);
                return t;
            }
            static T Asset<T>(string path) where T : UnityEngine.Object =>
                AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException(path);

            Vector3 Floor(float x, float z)
            {
                if (!physics.Raycast(new Vector3(x, 12, z), Vector3.down, out var hit, 18, ~0, QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException($"Missing ground at {x}, {z}");
                return hit.point;
            }
            static Bounds BoundsOf(GameObject go)
            {
                var rs = go.GetComponentsInChildren<MeshRenderer>();
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
            GameObject Prop(string path, float x, float z, float yaw, float scale = 1)
            {
                var p = Floor(x,z);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(Villa + path + ".prefab"), scene);
                go.transform.SetParent(zone, false);
                go.transform.rotation = Quaternion.Euler(0,yaw,0);
                go.transform.localScale *= scale;
                Ground(go,p);
                return go;
            }
            static void Ground(GameObject go, Vector3 point)
            {
                var b = BoundsOf(go);
                go.transform.position += point - new Vector3(b.center.x,b.min.y,b.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            }
            void Model(string name, string material, Vector3 size, float x,float z,float yaw,bool solid)
            {
                var p = Floor(x,z);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(Art+name+".obj"), scene);
                go.transform.SetParent(zone,false);
                var b = BoundsOf(go).size;
                go.transform.localScale = Vector3.Scale(go.transform.localScale,new Vector3(size.x/b.x,size.y/b.y,size.z/b.z));
                go.transform.rotation = Quaternion.Euler(0,yaw,0);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterial = Asset<Material>(material);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    if (solid) r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                }
                Ground(go,p);
            }
            void Rock(float x,float z,float width,float height,float depth,float yaw) =>
                Model("WeatheredGranite",Art+"CoastalRock.mat",new Vector3(width,height,depth),x,z,yaw,true);

            void Lawn(float x,float z,float rx,float rz)
            {
                var turf = Asset<Material>(Art+"GardenTurf.mat");
                var tiles = scene.GetRootGameObjects().Single(g=>g.name=="Individual floor tiles");
                foreach (Transform tile in tiles.transform)
                {
                    var d = tile.position-new Vector3(x,0,z);
                    if (d.x*d.x/(rx*rx)+d.z*d.z/(rz*rz)>1 || !tile.name.StartsWith("Floor2x2")) continue;
                    var r = tile.GetComponent<MeshRenderer>();
                    if (!r) continue;
                    r.sharedMaterial=turf;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }
            void Spot(string label,float x,float z,float approachX,float approachZ)
            {
                var point=Floor(x,z)+Vector3.up*.06f;
                var approach=Floor(approachX,approachZ);
                var eye=approach+Vector3.up*1.6f;
                var sight=point+Vector3.up*.12f-eye;
                if (sight.magnitude>4.5f || physics.OverlapCapsule(approach+Vector3.up*.34f,approach+Vector3.up*1.54f,.28f,new Collider[1],~0,QueryTriggerInteraction.Ignore)>0
                    || physics.Raycast(eye,sight.normalized,out _,sight.magnitude-.05f,~0,QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException("Obstructed approach: "+label);
                spots.Add(new BeachVillaHideLocations.Spot{label=label,position=point,approach=approach});
            }
            // Trace dry land from offshore so interior pool openings cannot truncate the coast.
            void ShoreBoundary()
            {
                var parent=Group("Boundaries - shoreline");
                const int count=64;
                var edge=new Vector3[count];
                for(int i=0;i<count;i++)
                {
                    var angle=2*Mathf.PI*i/count;
                    var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    for(float distance=152;distance>=4;distance-=.5f)
                    {
                        var origin=new Vector3(0,10,9)+direction*distance;
                        if (!physics.Raycast(origin,Vector3.down,out var hit,12,~0,QueryTriggerInteraction.Ignore) || hit.point.y<-.58f) continue;
                        edge[i]=new Vector3(origin.x,1,origin.z)+direction*1.25f;
                        break;
                    }
                    if(edge[i]==Vector3.zero) throw new InvalidOperationException("Coast survey missed land.");
                }
                for(int i=0;i<count;i++)
                {
                    var a=edge[i];var b=edge[(i+1)%count];
                    var wall=new GameObject($"Shore {i+1:00}").transform;
                    wall.SetParent(parent,false);
                    wall.SetPositionAndRotation((a+b)*.5f,Quaternion.LookRotation(b-a));
                    wall.gameObject.AddComponent<BoxCollider>().size=new Vector3(.45f,12,Vector3.Distance(a,b)+.6f);
                }
            }

            void Underplant(float x,float z,float yaw)
            {
                Prop("Plants/Shrub",x,z,yaw,1.65f);
                Prop("Plants/PlantC",x+1.45f,z+.65f,yaw+53,1.3f);
                Prop("Plants/PlantD",x-.55f,z+1.1f,yaw-34,1.12f);
            }

            void InstallHunt(Transform markers)
            {
                var hunt=Group("Duck collection");
                var registry=hunt.gameObject.AddComponent<RubberDuckReturnRegistry>();
                var data=new List<RubberDuckData>();
                string[] models={"RubberDuck","RubberDuck_Balloon","RubberDuck_BigHead","RubberDuck_Glass","RubberDuck_ToyKnife","RubberDuck","RubberDuck_Balloon"};
                for(int i=0;i<spots.Count;i++)
                {
                    var marker=markers.GetChild(i);
                    var duck=new GameObject(models[i]+" - "+marker.name);
                    duck.transform.SetParent(hunt,false);
                    duck.transform.SetPositionAndRotation(marker.position,marker.rotation);
                    var visual=(GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>("Assets/_Project/Prefabs/Ducks/"+models[i]+".fbx"),duck.transform);
                    var b=BoundsOf(visual);
                    visual.transform.localScale*=.32f/Mathf.Max(b.size.x,b.size.z);
                    Ground(visual,duck.transform.position);
                    var collider=duck.AddComponent<BoxCollider>();
                    collider.center=Vector3.up*.07f;
                    collider.size=new Vector3(.24f,.14f,.25f);
                    var body=duck.AddComponent<Rigidbody>();
                    body.mass=.12f;
                    body.interpolation=RigidbodyInterpolation.Interpolate;
                    body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                    string id=i<5?models[i]:$"VillaDuck{i+1:00}";
                    var definition=Asset<RubberDuckData>("Assets/_Project/ScriptableObjects/Ducks/Villa/"+id+".asset");
                    data.Add(definition);
                    duck.AddComponent<RubberDuckInteractable>().Configure(definition);
                    duck.AddComponent<RubberDuckTraitController>();
                }
                registry.Configure(data);
                hunt.gameObject.AddComponent<RubberDuckReturnDebugHud>().Configure(registry);
                // Two rectangles match the L-shaped basin, including its shorter southern end.
                void ReturnArea(string name,float x,float z,float width,float depth)
                {
                    var area=new GameObject(name);
                    area.transform.SetParent(hunt,false);
                    area.transform.position=new Vector3(x,1.4f,z);
                    var trigger=area.AddComponent<BoxCollider>();
                    trigger.size=new Vector3(width,1.2f,depth);
                    trigger.isTrigger=true;
                    area.AddComponent<RubberDuckReturnZone>().Configure(registry);
                }
                ReturnArea("Pool return - north",-7.52f,11.5f,12,12);
                ReturnArea("Pool return - south",-6.02f,3,9,5);

                var walkthrough=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<CharacterController>()).Single();
                var camera=walkthrough.GetComponentInChildren<Camera>();
                var player=Group("Player").gameObject;
                player.layer=2;
                player.transform.SetPositionAndRotation(new Vector3(-7,Floor(-7,-9).y+.07f,-9),Quaternion.identity);
                camera.transform.SetParent(player.transform,false);
                camera.transform.localPosition=Vector3.up*1.6f;
                camera.transform.localRotation=Quaternion.identity;
                walkthrough.gameObject.SetActive(false);
                var capsule=player.AddComponent<CapsuleCollider>();
                capsule.height=1.8f;
                capsule.center=Vector3.up*.9f;
                capsule.radius=.3f;
                capsule.sharedMaterial=Asset<PhysicsMaterial>("Assets/_Project/Art/Materials/PlayerFrictionless.physicMaterial");
                var rigidbody=player.AddComponent<Rigidbody>();
                rigidbody.mass=70;
                rigidbody.constraints=RigidbodyConstraints.FreezeRotation;
                var stats=Asset<PlayerStats>("Assets/_Project/ScriptableObjects/Player/PlayerStats.asset");
                var motor=player.AddComponent<PlayerMovement>();
                motor.Configure(camera.transform,stats);
                var look=player.AddComponent<PlayerCamera>();
                look.Configure(camera.transform);
                player.AddComponent<PlayerDuckCarrier>().Configure(camera.transform);
                player.AddComponent<PlayerInteractionDetector>().Configure(camera,stats);
                player.AddComponent<PlayerInputReader>().Configure(Asset<InputActionAsset>("Assets/_Project/Scripts/Gameplay/Player/PlayerControls.inputactions"),motor,look);
                var reticle=new GameObject("Interaction reticle",typeof(RectTransform),typeof(Canvas),typeof(InteractionReticle));
                reticle.transform.SetParent(hunt,false);
            }

            public void Place()
            {
                zone=Group("Villa - rear reading terrace");
                Prop("furniture/BenchStraight",6,33,173);
                Prop("Plants/VasePalmSmall",8.4f,33.5f,28,.9f);
                Prop("furniture/CouchTableB",4.1f,32.4f,12,.85f);
                Prop("Plants/PottedPlantC",17.5f,17,78);
                Prop("furniture/GardenChair",18,20,228);

                zone=Group("Pool - west sun deck");
                var water = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(Art+"VillaBasinSurface.obj"),scene);
                water.transform.SetParent(zone,false);
                var waterBounds=BoundsOf(water);
                water.transform.localScale *= 12f/waterBounds.size.x;
                Ground(water,new Vector3(-7.52f,1.48f,9));
                var waterRenderer=water.GetComponentInChildren<MeshRenderer>();
                waterRenderer.sharedMaterial=Asset<Material>("Assets/_Project/Art/Materials/VillaEstate/Pool water prototype.mat");
                waterRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(waterRenderer);
                Prop("furniture/Lounger",-18,12,83);
                Prop("furniture/Lounger",-18.5f,15.4f,73);
                Prop("Props/Sunshade",-20.6f,14.4f,21);
                Prop("furniture/CouchTableB",-18.2f,13.7f,10,.72f);
                Model("PoolFloat","Assets/Modern Villa/Materials/mv_PlasticB.mat",new Vector3(.98f,.24f,.98f),-16.8f,16.8f,10,false);

                zone=Group("RockArea - granite passage");
                Lawn(-37,61,12,7);
                Rock(-42,62,6.8f,1.7f,4.1f,22);
                Rock(-45.6f,58.7f,3.7f,.79f,2.5f,64);
                Rock(-35,65.5f,4.8f,1.25f,3.4f,-27);
                Rock(-31,64,2.5f,.55f,1.8f,48);
                Rock(-38,56,3.9f,.89f,2.2f,104);
                Prop("Plants/Shrub",-42,65.2f,19,.82f);
                Prop("Plants/PlantD",-39,58.5f,62,.75f);
                Prop("Plants/PlantB",-34.6f,68,110,.74f);

                zone=Group("Garden - palm walk");
                Lawn(-16,72,11,6); Lawn(6,81,12,7); Lawn(14,61,8,5); Lawn(-5,53,6,3.6f);
                Prop("Plants/PalmB",-19,73,32);
                Prop("Plants/PalmC",-14,75,116,.8f);
                Prop("Plants/Shrub",-18,70,4);
                Prop("Plants/PlantC",-15.8f,70.5f,61,.85f);
                Prop("Plants/FlowerD",-14.5f,70,45);
                Prop("Plants/FlowerA",-13.7f,70.6f,98,.8f);
                Prop("furniture/BenchStraight",-10,69,164);
                Prop("Plants/PalmA",5,83,104);
                Prop("Plants/PlantB",7.6f,81,40);
                Prop("Plants/Shrub",3,80,51,.86f);
                Prop("Plants/FlowerC",8.9f,80.3f,95,.86f);
                Prop("furniture/BenchStraight",10,77,204);
                Prop("Plants/PalmC",15,62,214,.84f);
                Prop("Plants/PlantD",13,60,11);
                Prop("Plants/Shrub",-6,53,19,.92f);
                Prop("Plants/FlowerD",-3.6f,53,120,.82f);

                zone=Group("Plaza - shaded courts");
                Lawn(37,52,6,3.8f);
                Prop("Plants/PalmB",37,53,90,.87f);
                Prop("Plants/Shrub",34.4f,51.7f,66,.82f);
                Prop("Plants/PlantC",39,52,86);
                Prop("furniture/BenchStraight",33,48,210);
                Prop("Props/GrandSunshade",45,42,11,.85f);
                Prop("furniture/CouchTableD",42.4f,42,17,.85f);
                Prop("furniture/GardenChair",41,41,48);
                Prop("furniture/GardenChair",43,43.6f,205);
                Prop("Plants/VasePalmSmall",45.5f,45.6f,68);
                Prop("furniture/BenchStraight",43,29,104);
                Prop("Plants/PottedPlantB",43.6f,31,132);

                zone=Group("Beach - cove and board landing");
                Rock(-36,-44,5.3f,1.25f,3.4f,29);
                Rock(-39.2f,-46.1f,3.2f,.72f,1.9f,-17);
                Rock(-33,-49,2.9f,.64f,1.8f,110);
                Prop("furniture/BenchStraight",-32,-42,209);
                Prop("Props/Sunshade",6,-47,41,.94f);
                Prop("furniture/Lounger",9,-47,151);
                Prop("furniture/Lounger",9.8f,-50,136);
                Prop("furniture/CouchTableC",8.3f,-48.6f,10,.72f);
                Model("BeachLongboard","Assets/Modern Villa/Materials/mv_WoodA.mat",new Vector3(.6f,.13f,2.16f),5,-50.5f,-23,false);
                Prop("Plants/PalmC",15,-30,121,.89f);
                Rock(13,-31.5f,1.9f,.42f,1.25f,36);

                zone=island.Find("Garden - palm walk");
                Lawn(-26,79,9,5); Lawn(-1,86,9,5); Lawn(18,66,7,5);
                Underplant(-22,75,26); Underplant(-13,74,158); Underplant(1,84,84);
                Underplant(11,61,12); Underplant(-5,54,123);
                Prop("Plants/PalmA",-27,78,21,.94f);
                Prop("Plants/PlantB",-25,80,86,1.65f);
                zone=island.Find("Beach - cove and board landing");
                Prop("Plants/PalmB",-23,-33,190,.85f);
                Rock(-25,-34,2.8f,.7f,1.85f,41);
                Rock(-28,-63,4.2f,.88f,2.6f,15);
                Rock(-30.8f,-61.8f,2.2f,.48f,1.4f,76);
                Prop("Plants/PlantD",-26.5f,-34.3f,65,1.4f);
                Prop("Plants/PalmA",23,-23,19,.89f);
                Underplant(21,-22.5f,46);
                zone=island.Find("Plaza - shaded courts");
                Lawn(47,34,3.8f,6);
                Underplant(47,34,74);
                zone=island.Find("RockArea - granite passage");
                Prop("Plants/PalmC",-47,63.5f,112,.75f);
                Underplant(-43,66,34);
                ShoreBoundary();
                Physics.SyncTransforms();
                Spot("Reading terrace end",8.7f,32,9.6f,30.6f);
                Spot("West sun deck",-19.7f,11.5f,-21,10.2f);
                Spot("Granite passage",-40,64.5f,-38.3f,64);
                Spot("Garden bench end",-8.5f,69,-7.5f,67.4f);
                Spot("Palm court",39,50.3f,40.5f,49.1f);
                Spot("Rock cove",-35,-46.2f,-33.5f,-46.8f);
                Spot("Board landing",4,-50,2.6f,-49.6f);
                var markers=Group("DuckSpawnPoints");
                var locations=markers.gameObject.AddComponent<BeachVillaHideLocations>();
                locations.spots=spots.ToArray();
                locations.poolReturnPoint=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BeachVillaHideLocations>(true))
                    .First(l=>l!=locations).poolReturnPoint;
                foreach(var spot in spots)
                {
                    var marker=new GameObject(spot.label).transform;
                    marker.SetParent(markers,false);
                    marker.position=spot.position;
                    marker.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(spot.approach-spot.position,Vector3.up));
                }
                InstallHunt(markers);
            }
        }
    }
}
