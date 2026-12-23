using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    internal static partial class FinduckVillaInterior
    {
        const string Club = "Island lounge - Building C";

        [InitializeOnLoadMethod]
        static void CheckLoungeUpdate()
        {
            const string request = "Library/ResizeLounge.request";
            if (!System.IO.File.Exists(request)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode ||
                    SceneManager.GetActiveScene().path != "Assets/_Project/Scenes/Main/GameplayScene.unity") return;
                System.IO.File.Delete(request);
                ResizeLounge();
                var scene = SceneManager.GetActiveScene();
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Lounge save failed");
                Debug.Log("Lounge verified and saved");
            };
        }

        [MenuItem("Tools/Finduck/Expand billiards and fill library")]
        static void ResizeLounge()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                (scene.path != ScenePath && scene.path != "Assets/_Project/Scenes/Main/GameplayScene.unity")) return;
            var club = Require(Root(scene,"Beach Villa - Expanded Grounds"),"Guest wing - vendor BuildingC/"+Club);
            var shelf = Require(club,"01 - Library lounge/Travel library");
            var pool = Require(club,"02 - Billiards and refreshments/Six pocket billiards");
            const string books = "Travel collection";
            void CheckTable()
            {
                Physics.SyncTransforms();
                var hull = pool.GetComponent<BoxCollider>().bounds;
                if (hull.size.x < 1.65f || hull.size.z < 2.99f)
                    throw new InvalidOperationException("Unexpected table dimensions: "+hull.size);
                Debug.Log("Updated billiards bounds: "+hull.size);
                hull.Expand(-.01f);
                var blocker = club.parent.GetComponentsInChildren<MeshRenderer>()
                    .FirstOrDefault(r => r.enabled && !r.transform.IsChildOf(pool) && hull.Intersects(r.bounds));
                if (blocker) throw new InvalidOperationException("Billiards intersects "+blocker.name);
            }
            var filled = shelf.Find(books);
            bool save = !scene.isDirty;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Expand billiards and fill library");
            try
            {
                if (!filled)
                {
                    Undo.RecordObject(pool,Club);
                    pool.localScale = new Vector3(1.22f,1,1.22f);
                    pool.position = new Vector3(29,pool.position.y,21.18f);
                    foreach (Transform ball in pool)
                    {
                        if (ball.name != "Ball") continue;
                        Undo.RecordObject(ball,Club);
                        ball.localScale = new Vector3(.058f/1.22f,.058f,.058f/1.22f);
                    }
                    CheckTable();

                    var bowl = Require(shelf,"DecorativeBowl");
                    Undo.RecordObject(bowl,Club);
                    var top = VisualBounds(bowl);
                    bowl.position += shelf.TransformPoint(.60f,1.924f,-.04f) -
                        new Vector3(top.center.x,top.min.y,top.center.z);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(bowl);
                }

                var collection = filled ? filled : Group(shelf,books);
                var previous = collection.Cast<Transform>().Concat(shelf.Cast<Transform>()
                    .Where(t => t.name.StartsWith("Book"))).ToArray();
                var titles = "ABCDEF".Select(c => AssetDatabase.LoadAssetAtPath<GameObject>(
                    Prefabs+"Props/Book"+c+".prefab")).ToArray();
                if (titles.Any(t => !t) || previous.Any(t =>
                    !titles.Contains(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject))))
                    throw new InvalidOperationException("Unexpected library contents");
                foreach (var book in previous) Undo.DestroyObjectImmediate(book.gameObject);

                var random = new System.Random(5247);
                int count = 0;
                GameObject last = null;
                for (int row=0; row<2; row++)
                {
                    float x = -1.018f;
                    int start = count;
                    while (x < 1.018f)
                    {
                        bool placed = false;
                        foreach (var title in titles.OrderBy(t => random.Next()).OrderBy(t => t == last))
                        {
                            var book = ((GameObject)PrefabUtility.InstantiatePrefab(title,collection)).transform;
                            Undo.RegisterCreatedObjectUndo(book.gameObject,Club);
                            Undo.RecordObject(book,Club);
                            var mesh = book.GetComponent<MeshFilter>().sharedMesh.bounds;
                            var axes = new[]{0,1,2}.OrderBy(axis => mesh.size[axis]).ToArray();
                            var up = Vector3.zero;
                            var depth = Vector3.zero;
                            up[axes[2]] = 1;
                            depth[axes[1]] = 1;
                            book.localRotation = Quaternion.Inverse(Quaternion.LookRotation(depth,up));
                            var b = VisualBounds(book);
                            // The narrowest axis must run along the shelf, regardless of the model's import orientation.
                            if (b.size.y > .47f || b.size.x > .34f || b.size.z < .01f || x+b.size.z > 1.018f)
                            {
                                Undo.DestroyObjectImmediate(book.gameObject);
                                continue;
                            }
                            if (b.size.z > b.size.x+.001f) throw new InvalidOperationException("Book orientation: "+b.size);
                            float front = .11f - .018f*(float)random.NextDouble();
                            book.position += shelf.TransformPoint(x+b.extents.z,.824f+row*.52f,front-b.extents.x) -
                                new Vector3(b.center.x,b.min.y,b.center.z);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(book);
                            if (book.localScale != title.transform.localScale)
                                throw new InvalidOperationException("Book scale mismatch");
                            x += b.size.z+.002f;
                            count++;
                            last = title;
                            placed = true;
                            break;
                        }
                        if (!placed) break;
                    }
                    if (x < .93f) throw new InvalidOperationException("Check shelf clearance");
                    Debug.Log($"Native books row {row+1}: {count-start}, spare width {1.018f-x:F3}");
                }
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene);
                if (save && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Lounge save failed");
                Debug.Log($"Lounge updated: {count} books, billiards {pool.GetComponent<BoxCollider>().bounds.size}, saved={!scene.isDirty}");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        [InitializeOnLoadMethod]
        static void CheckLounge()
        {
            const string request = "Library/IslandLounge.request";
            if (!System.IO.File.Exists(request)) return;
            EditorApplication.delayCall += () =>
            {
                if (!CanApply()) return;
                System.IO.File.Delete(request);
                FurnishLounge();
            };
        }

        [MenuItem("Tools/Finduck/Furnish island lounge")]
        static void FurnishLounge()
        {
            if (!CanApply()) return;
            var scene = SceneManager.GetActiveScene();
            var guest = Require(Root(scene, "Beach Villa - Expanded Grounds"), "Guest wing - vendor BuildingC");
            var upper = Require(guest, "Guest wing - second floor");
            if (!upper.Find("02 - Pergola reading and sun deck")) FurnishTerrace();
            if (guest.Find(Club)) return;
            bool save = !scene.isDirty;
            var existing = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<MeshRenderer>())
                .Where(r => r.enabled && r.bounds.size.x < 20 && r.bounds.size.z < 30 &&
                    r.bounds.Intersects(new Bounds(new Vector3(30, 3, 18), new Vector3(9, 6, 21)))).ToArray();
            var tiles = existing.Where(r => r.name.StartsWith("Floor2x2") || r.name.StartsWith("Roof2x2")).ToArray();
            float Floor(float x, float z, float expected)
            {
                var tile = tiles.FirstOrDefault(r => Mathf.Abs(r.bounds.max.y - expected) < .035f &&
                    Mathf.Abs(x-r.bounds.center.x) <= r.bounds.extents.x && Mathf.Abs(z-r.bounds.center.z) <= r.bounds.extents.z);
                if (!tile) throw new InvalidOperationException($"Missing lounge floor at {x}, {z}");
                return tile.bounds.max.y;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Club);
            try
            {
                var root = Group(guest, Club);
                var quiet = Group(root, "01 - Library lounge");
                var games = Group(root, "02 - Billiards and refreshments");
                var balcony = Group(root, "02 - East lookout");
                Transform Anchor(Transform parent, string label, float x, float z, float level, float yaw, float w, float d)
                {
                    var t = Group(parent, label);
                    t.SetPositionAndRotation(new Vector3(x, Floor(x,z,level)+.003f, z), Quaternion.Euler(0,yaw,0));
                    var scale = t.lossyScale;
                    t.localScale = new Vector3(1/scale.x,1/scale.y,1/scale.z);
                    var hull = new Bounds(t.position+Vector3.up*.43f,new Vector3(w,.85f,d));
                    var hit = existing.FirstOrDefault(r => hull.Intersects(r.bounds));
                    if (hit) throw new InvalidOperationException(label+" intersects "+hit.name);
                    return t;
                }
                Material Finish(string path)
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/"+path+".mat");
                    return m ? m : throw new InvalidOperationException(path);
                }
                var oak = Finish("_Project/Art/MapIsland/SunwashedTeak");
                var iron = Finish("Modern Villa/Materials/mv_dark_metal");
                var brass = Finish("_Project/Art/Materials/VillaEstate/Wayfinding brass");
                var cream = Finish("Modern Villa/Materials/mv_plain_white");
                var felt = Finish("_Project/Art/Materials/VillaEstate/Garden green");

                Transform Part(Transform p, string label, Material m, float x,float y,float z,
                    float w,float h,float d, PrimitiveType shape = PrimitiveType.Cube)
                {
                    var o = GameObject.CreatePrimitive(shape);
                    o.name = label;
                    UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
                    o.GetComponent<MeshRenderer>().sharedMaterial = m;
                    Undo.RegisterCreatedObjectUndo(o,Club);
                    Undo.SetTransformParent(o.transform,p,Club);
                    Undo.RecordObject(o.transform,Club);
                    o.transform.SetLocalPositionAndRotation(new Vector3(x,y,z),Quaternion.identity);
                    o.transform.localScale = new Vector3(w,shape == PrimitiveType.Cylinder ? h/2 : h,d);
                    return o.transform;
                }
                void Solid(Transform t,float w,float h,float d)
                {
                    var box = Undo.AddComponent<BoxCollider>(t.gameObject);
                    box.center = new Vector3(0,h/2,0);
                    box.size = new Vector3(w,h,d);
                }
                Bounds Prop(Transform p,string asset,float x,float y,float z,float yaw,float span)
                {
                    var pos = p.TransformPoint(x,y,z);
                    return Seat(Create(p,"Props/"+asset,yaw,span),pos.x,pos.z,pos.y,existing);
                }
                void Cabinet(Transform t,float width,float depth)
                {
                    Part(t,"Recessed base",iron,0,.06f,0,width-.14f,.12f,depth-.1f);
                    Part(t,"Cabinet",oak,0,.445f,0,width,.65f,depth);
                    Part(t,"Stone top",cream,0,.795f,0,width+.04f,.05f,depth+.04f);
                    Part(t,"Reveal",iron,0,.44f,depth/2,.012f,.63f,.01f);
                    foreach(int s in new[]{-1,1})
                        Part(t,"Pull",brass,s*.055f,.53f,depth/2+.018f,.018f,.18f,.035f);
                    Solid(t,width,.82f,depth);
                }

                // Preserve the existing tea grouping, rug and reading chairs.
                var shelf = Anchor(quiet,"Travel library",26.79f,22.64f,1.45f,90,.48f,2.24f);
                Cabinet(shelf,2.16f,.44f);
                foreach(int s in new[]{-1,1})
                    Part(shelf,"Upright",oak,s*1.055f,1.35f,-.045f,.05f,1.06f,.32f);
                foreach(float y in new[]{1.32f,1.90f})
                    Part(shelf,"Shelf",oak,0,y,-.045f,2.06f,.04f,.32f);
                Prop(shelf,"BookC",-.72f,.82f,0,85,.30f);
                Prop(shelf,"BookA",-.34f,.82f,0,98,.24f);
                Prop(shelf,"DecorativeBowl",.66f,.82f,0,0,.21f);
                Prop(shelf,"BookE",.28f,1.34f,-.04f,90,.24f);
                Prop(shelf,"BookF",.60f,1.34f,-.04f,86,.23f);
                var patch = Rect.MinMaxRect(26.6f,8.4f,31.35f,26.9f);
                bool Has(string key) => existing.Any(r => r.bounds.center.y < 2.6f &&
                    r.bounds.center.z < 15 && r.name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0);
                if (!Has("couch pool") && !Has("CouchD"))
                    OnFloor(quiet,"furniture/CouchD",29,9.22f,0,2.35f,1.45f,patch,tiles,existing);
                if (!Has("CouchTable"))
                    OnFloor(quiet,"furniture/CouchTableF",29,10.65f,0,1.05f,1.45f,patch,tiles,existing);
                OnFloor(quiet,"Plants/PottedPlantC",30.79f,8.99f,13,.69f,1.45f,patch,tiles,existing);

                // Keep the full cross-route from the gallery to the east balcony at z=19.
                var pool = Anchor(games,"Six pocket billiards",29,21.48f,4.25f,0,1.36f,2.46f);
                Solid(pool,1.36f,.83f,2.46f);
                Part(pool,"Apron",oak,0,.65f,0,1.31f,.20f,2.40f);
                Part(pool,"Fine inlay",brass,0,.59f,0,1.32f,.016f,2.41f);
                Part(pool,"Baize",felt,0,.755f,0,1.17f,.03f,2.27f);
                foreach(int s in new[]{-1,1})
                {
                    Part(pool,"Side cushion",oak,s*.63f,.79f,0,.10f,.08f,2.46f);
                    Part(pool,"End cushion",oak,0,.79f,s*1.18f,1.16f,.08f,.10f);
                    foreach(int end in new[]{-1,1})
                    {
                        Part(pool,"Leg",iron,s*.51f,.275f,end*1.02f,.13f,.55f,.13f);
                        Part(pool,"Foot",brass,s*.51f,.025f,end*1.02f,.14f,.05f,.14f);
                    }
                    foreach(float z in new[]{-1.14f,0,1.14f})
                        Part(pool,"Pocket",iron,s*.592f,.831f,z,.116f,.005f,.116f,PrimitiveType.Cylinder);
                }
                void Ball(float x,float z,Material m) =>
                    Part(pool,"Ball",m,x,.799f,z,.058f,.058f,.058f,PrimitiveType.Sphere);
                Ball(.09f,-.63f,cream);
                Ball(-.08f,.37f,brass);
                Ball(-.112f,.424f,iron);
                Ball(-.048f,.424f,cream);
                Ball(.29f,-.23f,brass);
                Ball(-.33f,.68f,cream);
                Part(pool,"Cue",oak,.44f,.781f,-.14f,.02f,1.37f,.02f,PrimitiveType.Cylinder).localRotation =
                    Quaternion.Euler(90,6,0);

                var bar = Anchor(games,"Cold drinks and games",28.84f,27.34f,4.25f,180,1.48f,.62f);
                Cabinet(bar,1.44f,.58f);
                Prop(bar,"JugB",-.53f,.82f,-.04f,35,.22f);
                Prop(bar,"Glas",-.33f,.82f,.08f,0,.085f);
                Prop(bar,"Glas",-.18f,.82f,.025f,0,.085f);
                Part(bar,"Three in a row",oak,.46f,.834f,0,.39f,.028f,.39f);
                foreach(float offset in new[]{-.06f,.06f})
                {
                    Part(bar,"Inlay",iron,.46f+offset,.849f,0,.004f,.002f,.36f);
                    Part(bar,"Inlay",iron,.46f,.849f,offset,.36f,.002f,.004f);
                }
                foreach(int cell in new[]{0,3,4,5,6})
                    Part(bar,"Counter",cell%2==0?cream:iron,.46f+(cell%3-1)*.12f,.858f,
                        (cell/3-1)*.12f,.072f,.02f,.072f,PrimitiveType.Cylinder);

                var strip = Rect.MinMaxRect(32.12f,21,33.82f,27.8f);
                OnFloor(balcony,"furniture/LoungeChair",32.65f,25.27f,68,.84f,4.25f,strip,tiles,existing);
                if (!existing.Any(r => r.bounds.center.x>32 && r.bounds.center.z>26 &&
                    r.bounds.center.y>4.3f && r.name.Contains("PottedPlant")))
                    OnFloor(balcony,"Plants/PottedPlantA",32.8f,26.94f,15,.65f,4.25f,strip,tiles,existing);

                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene);
                if (save && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Lounge save failed");
                Debug.Log($"Island lounge complete: {quiet.childCount} downstairs, {games.childCount} games, " +
                          $"{balcony.childCount} lookout, saved={!scene.isDirty}");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
