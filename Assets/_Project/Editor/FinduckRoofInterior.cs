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
        const string ScenePath = "Assets/_Project/Scenes/Test/Finduck Environment Review.unity";
        const string Prefabs = "Assets/Modern Villa/Prefabs/";
        const string Menu = "Tools/Finduck/Furnish villa interior";
        const string Label = "Finduck - Villa Interior";
        const float SeatingOffset = .004f;
        const float FloorTolerance = .035f;

        [MenuItem(Menu, true)]
        static bool CanApply() => !EditorApplication.isPlayingOrWillChangePlaymode &&
                                  SceneManager.GetActiveScene().path == ScenePath;

        [MenuItem(Menu)]
        internal static void Apply()
        {
            if (!CanApply())
                throw new InvalidOperationException("Open Finduck Environment Review in Edit Mode.");

            var scene = SceneManager.GetActiveScene();
            var building = Root(scene, "BuildingD");
            var grounds = Root(scene, "Beach Villa - Expanded Grounds");
            var guest = Require(grounds, "Guest wing - vendor BuildingC");

            // Each building owns its completed rooms. A rerun preserves edits to a completed layout.
            bool furnishMain = !building.Find(Label);
            bool furnishGuest = !guest.Find(Label);
            if (!furnishMain && !furnishGuest)
                return;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Label);
            try
            {
                if (furnishMain)
                    FurnishMain(building, BuildingRenderers(building));
                if (furnishGuest)
                    FurnishGuest(guest, BuildingRenderers(guest));

                Undo.CollapseUndoOperations(undoGroup);
                EditorSceneManager.MarkSceneDirty(scene);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undoGroup);
                throw;
            }
        }

        static MeshRenderer[] BuildingRenderers(Transform building) =>
            building.GetComponentsInChildren<MeshRenderer>()
                .Where(renderer => renderer.enabled && renderer.GetComponent<MeshFilter>()?.sharedMesh != null)
                .ToArray();

        static void FurnishMain(Transform building, MeshRenderer[] existing)
        {
            var interior = Group(building, Label);
            var ground = Require(building, "Level0 Objects");
            var floor = Require(building, "Level1 Floor");
            // Keep one surviving vendor dining set with its original chairs and tableware.
            // Prefer the middle position when the original copies are still in the scene.
            var diningSets = new[] { "DiningTableB Variant (2)", "DiningTableB Variant (1)", "DiningTableB Variant (3)" }
                .Select(name => ground.Find(name))
                .Where(table => table && table.gameObject.activeSelf &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(table.gameObject) ==
                    Prefabs + "furniture/DiningTableB Variant.prefab");
            foreach (var duplicate in diningSets.ToArray().Skip(1))
            {
                Undo.RecordObject(duplicate.gameObject, Label);
                duplicate.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(duplicate.gameObject);
            }

            // Window-side recess in the open upper salon. The central run, stairs at
            // x=-8 to -6 near z=16 and the doors in the south glazing stay outside this patch.
            var reading = Group(interior, "02 - West window reading corner");
            var readingPatch = Rect.MinMaxRect(-7.55f, 8.2f, -4.25f, 13.0f);
            var floorTiles = existing.Where(r => r.transform.IsChildOf(floor) &&
                                                  r.name.StartsWith("Roof", StringComparison.Ordinal)).ToArray();
            OnFloor(reading, "furniture/LoungeChair", -6.65f, 10.55f, 76f, 1.05f, 5.20f,
                readingPatch, floorTiles, existing);
            var table = OnFloor(reading, "furniture/CouchTableB", -6.72f, 11.7f, 8f, .58f, 5.20f,
                readingPatch, floorTiles, existing);
            OnFloor(reading, "Plants/PottedPlantA", -7.02f, 12.64f, 26f, .42f, 5.20f,
                readingPatch, floorTiles, existing);
            OnTable(reading, "Props/BookF", table, -.06f, .02f, -17f, .24f, existing);

            // The existing third-floor sea lounge, coffee setting and roof garden already
            // have their own furniture. The hall and stair approaches need no floor props.
        }

        [InitializeOnLoadMethod]
        static void CheckTerraceRequest()
        {
            const string request = "Library/GuestTerrace.request";
            if (!System.IO.File.Exists(request)) return;
            EditorApplication.delayCall += () =>
            {
                if (!CanApply()) return;
                System.IO.File.Delete(request);
                FurnishTerrace();
            };
        }

        [MenuItem("Tools/Finduck/Furnish guest sun terrace")]
        static void FurnishTerrace()
        {
            if (!CanApply()) return;
            var scene = SceneManager.GetActiveScene();
            var upper = Require(Root(scene, "Beach Villa - Expanded Grounds"),
                "Guest wing - vendor BuildingC/Guest wing - second floor");
            const string name = "02 - Pergola reading and sun deck";
            if (upper.Find(name)) return;
            bool save = !scene.isDirty;
            var existing = upper.parent.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.bounds.Intersects(new Bounds(new Vector3(29, 5, 12), new Vector3(7, 2, 9)))).ToArray();
            var tiles = existing.Where(r => r.name.StartsWith("Roof2x2")).ToArray();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(name);
            try
            {
                var room = Group(upper, name);
                Bounds Put(string asset, float x, float z, float yaw, float span) =>
                    OnFloor(room, asset, x, z, yaw, span, 4.25f,
                        Rect.MinMaxRect(26.32f, 8.32f, 31.68f, 15.6f), tiles, existing);

                Put("furniture/CouchD", 27.22f, 13.55f, 90, 2.2f);
                var table = Put("furniture/CouchTableB", 28.22f, 13.42f, 0, .73f);
                if (!existing.Any(r => r.name.StartsWith("Lounger", StringComparison.OrdinalIgnoreCase)))
                {
                    Put("furniture/Lounger", 28.7f, 10.12f, 4, 2.14f);
                    Put("furniture/Lounger", 30.63f, 10.34f, -7, 2.08f);
                }
                Put("Props/LanternB", 26.9f, 12.05f, 18, .33f);
                Put("Props/LanternC", 31.3f, 12.95f, -12, .24f);
                OnTable(room, "Props/BookF", table, -.11f, .04f, -13, .22f, existing);
                OnTable(room, "Props/Glas", table, .13f, -.06f, 0, .08f, existing);
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene);
                if (save && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Guest terrace save failed.");
                Debug.Log($"Guest terrace furnished: {room.childCount} prefabs, saved={!scene.isDirty}");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static void FurnishGuest(Transform guest, MeshRenderer[] existing)
        {
            var upper = Require(guest, "Guest wing - second floor/Reading room and sun terrace");
            var table = Require(upper, "CouchTableD");
            if (!table.gameObject.activeInHierarchy)
                throw new InvalidOperationException("The guest reading table is inactive.");

            // Reuse the table between the two existing chairs. The gallery stair,
            // sun-terrace opening and east balcony door remain untouched.
            var interior = Group(guest, Label);
            var gallery = Group(interior, "02 - Seaside gallery reading table");
            var top = VisualBounds(table);
            OnTable(gallery, "Props/BookE", top, -.13f, -.04f, 12f, .23f, existing);
            OnTable(gallery, "Props/SaucerB", top, .14f, .06f, 0f, .13f, existing);
        }

        static Bounds OnFloor(Transform room, string asset, float x, float z, float yaw, float span,
            float expectedFloor, Rect patch, MeshRenderer[] tiles, MeshRenderer[] existing)
        {
            var instance = Create(room, asset, yaw, span);
            var bounds = VisualBounds(instance);
            var footprint = Rect.MinMaxRect(x - bounds.extents.x, z - bounds.extents.z,
                x + bounds.extents.x, z + bounds.extents.z);
            if (!patch.Contains(footprint.min) || !patch.Contains(footprint.max))
                throw new InvalidOperationException(asset + " extends into the room's reserved circulation area.");

            float FloorAt(Vector2 point)
            {
                var tile = tiles.FirstOrDefault(r => r.gameObject.activeInHierarchy &&
                    Mathf.Abs(r.bounds.max.y - expectedFloor) <= FloorTolerance &&
                    point.x >= r.bounds.min.x && point.x <= r.bounds.max.x &&
                    point.y >= r.bounds.min.z && point.y <= r.bounds.max.z);
                if (!tile)
                    throw new InvalidOperationException($"No verified floor tile under {asset} at {point}.");
                return tile.bounds.max.y;
            }

            var center = new Vector2(x, z);
            float height = FloorAt(center);
            foreach (var point in new[] { footprint.min, footprint.max,
                         new Vector2(footprint.xMin, footprint.yMax), new Vector2(footprint.xMax, footprint.yMin) })
            {
                if (Mathf.Abs(FloorAt(point) - height) > FloorTolerance)
                    throw new InvalidOperationException("Uneven floor under " + asset);
            }

            return Seat(instance, x, z, height, existing);
        }

        static void OnTable(Transform room, string asset, Bounds table, float offsetX, float offsetZ,
            float yaw, float span, MeshRenderer[] existing)
        {
            var instance = Create(room, asset, yaw, span);
            var bounds = VisualBounds(instance);
            if (Mathf.Abs(offsetX) + bounds.extents.x > table.extents.x - .025f ||
                Mathf.Abs(offsetZ) + bounds.extents.z > table.extents.z - .025f)
                throw new InvalidOperationException(asset + " does not fit the tabletop.");

            Seat(instance, table.center.x + offsetX, table.center.z + offsetZ, table.max.y, existing);
        }

        static Transform Create(Transform room, string asset, float yaw, float span)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + asset + ".prefab");
            if (!prefab)
                throw new InvalidOperationException("Missing villa prefab: " + asset);

            var instance = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, room)).transform;
            Undo.RegisterCreatedObjectUndo(instance.gameObject, Label);
            Undo.RecordObject(instance, Label);
            instance.rotation = Quaternion.Euler(0f, yaw, 0f);
            var size = VisualBounds(instance).size;
            float width = Mathf.Max(size.x, size.z);
            if (width < .001f)
                throw new InvalidOperationException("Invalid renderer footprint: " + asset);
            instance.localScale *= span / width;
            return instance;
        }

        static Bounds Seat(Transform instance, float x, float z, float y, MeshRenderer[] existing)
        {
            var bounds = VisualBounds(instance);
            instance.position += new Vector3(x - bounds.center.x, y + SeatingOffset - bounds.min.y,
                z - bounds.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            bounds = VisualBounds(instance);
            var occupied = bounds;
            occupied.Expand(-.006f);

            var blocker = existing.Concat(instance.parent.GetComponentsInChildren<MeshRenderer>())
                .FirstOrDefault(r => r.enabled && r.gameObject.activeInHierarchy &&
                    !r.transform.IsChildOf(instance) && occupied.Intersects(r.bounds));
            if (blocker)
                throw new InvalidOperationException($"{instance.name} overlaps {blocker.name} at {bounds.center}.");
            return bounds;
        }

        static Bounds VisualBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            if (renderers.Length == 0)
                throw new InvalidOperationException("Missing renderers on " + root.name);

            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1))
                bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static Transform Root(Scene scene, string name) =>
            scene.GetRootGameObjects().Single(root => root.name == name).transform;

        static Transform Require(Transform root, string path)
        {
            var child = root.Find(path);
            return child ? child : throw new InvalidOperationException($"Missing {root.name}/{path}");
        }

        static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(group, Label);
            Undo.SetTransformParent(group.transform, parent, Label);
            Undo.RecordObject(group.transform, Label);
            group.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            group.transform.localScale = Vector3.one;
            return group.transform;
        }
        const string RoofMenu = "Tools/Finduck/Furnish roof garden";
        const string RoofLabel = "Finduck - Roof retreat";

        [InitializeOnLoadMethod]
        static void CheckRoofRequest()
        {
            const string request = "Library/FinduckRoof.request";
            if (!System.IO.File.Exists(request)) return;
            EditorApplication.delayCall += () =>
            {
                if (!CanApply()) return;
                System.IO.File.Delete(request);
                AddRoofAmenities();
            };
        }

        [MenuItem("Tools/Finduck/Add roof spa and barbecue", true)]
        static bool CanAddRoofAmenities() => CanApply();

        [MenuItem("Tools/Finduck/Add roof spa and barbecue")]
        static void AddRoofAmenities()
        {
            if (!CanApply()) throw new InvalidOperationException("Open Finduck Environment Review in Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            var hotel = Root(scene, "BuildingD");
            var garden = Require(hotel, "Hotel roof garden");
            const string title = "Finduck - Roof spa and barbecue";
            if (garden.Find(title)) return;
            var deckParts = Require(garden, "Parapet and timber deck").GetComponentsInChildren<MeshRenderer>();
            float deck = deckParts.Where(r => r.name == "Teak").Max(r => r.bounds.max.y);
            float stone = deckParts.Single(r => r.name == "Deck bed").bounds.min.y;
            if (Mathf.Abs(deck - 10.84f) > .04f || Mathf.Abs(stone - 10.78f) > .04f)
                throw new InvalidOperationException("Check roof and deck elevations.");

            var existing = BuildingRenderers(hotel);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(title);
            try
            {
                var root = Group(garden, title);
                Bounds Place(Transform zone, string asset, float x, float z, float yaw, float span, float floor)
                {
                    var item = Create(zone, asset, yaw, span);
                    return Seat(item, x, z, floor, existing);
                }

                // Leave a continuous aisle along both sides of the stair rails.
                var spa = Group(root, "East - open air spa");
                Place(spa, "Props/Jacuzzi", .99f, 17.92f, 180, 2.86f, stone);
                var shower = Create(spa, "Pool/PoolShower", -90, 1f);
                shower.localScale *= 2.22f / VisualBounds(shower).size.y;
                Seat(shower, 1.88f, 14.88f, stone, existing);
                Place(spa, "Props/LanternB", .36f, 14.52f, 17, .38f, stone);
                Place(spa, "Props/Lantern", .85f, 14.32f, -9, .24f, stone);

                var grill = Group(root, "West - barbecue and fire");
                Place(grill, "Props/Barbecue", -8.95f, 10.84f, 90, 1.86f, stone);
                Place(grill, "Props/Firebowl", -7.78f, 15.07f, 12, 1.33f, stone);
                Place(grill, "Props/LanternC", -9.35f, 8.93f, 28, .43f, stone);

                var reading = Group(root, "Teak deck - reading mat");
                var mat = Place(reading, "Props/CarpetB", -5.3f, 11.46f, 0, 2.75f, deck);
                var book = Create(reading, "Props/BookC", 0, .33f);
                book.rotation = Quaternion.Euler(0, -21, 90);
                var size = VisualBounds(book).size;
                book.localScale *= .34f / Mathf.Max(size.x, size.z);
                Seat(book, -5.05f, 11.28f, mat.max.y, existing);
                Place(reading, "Props/TowelA", -5.74f, 11.82f, 12, .56f, mat.max.y);
                Place(reading, "Props/LanternB", -6.69f, 13.14f, -14, .31f, deck);
                Physics.SyncTransforms();
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log($"Finduck rooftop amenities placed: {root.Cast<Transform>().Sum(t => t.childCount)} items.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        [MenuItem(RoofMenu, true)]
        static bool CanFurnishRoof() => CanApply();

        [MenuItem(RoofMenu)]
        internal static void FurnishRoof()
        {
            if (!CanApply()) throw new InvalidOperationException("Open Finduck Environment Review in Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            var hotel = Root(scene, "BuildingD");
            var garden = Require(hotel, "Hotel roof garden");
            if (garden.Find(RoofLabel)) return;
            var deckParts = Require(garden, "Parapet and timber deck").GetComponentsInChildren<MeshRenderer>();
            float deck = deckParts.Where(r => r.name == "Teak").Max(r => r.bounds.max.y);
            float stone = deckParts.Single(r => r.name == "Deck bed").bounds.min.y;
            if (Mathf.Abs(deck - 10.84f) > .04f || Mathf.Abs(stone - 10.78f) > .04f)
                throw new InvalidOperationException("Check roof and deck elevations.");

            var existing = BuildingRenderers(hotel);
            var salon = Require(garden, "Shaded salon");
            bool Occupied(float x, float z, float width, float depth)
            {
                var area = new Bounds(new Vector3(x, deck + .55f, z), new Vector3(width, 1f, depth));
                return salon.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled && area.Intersects(r.bounds));
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(RoofLabel);
            try
            {
                var root = Group(garden, RoofLabel);
                Bounds Put(Transform zone, string asset, float x, float z, float yaw, float span, float floor)
                {
                    var item = Create(zone, asset, yaw, span);
                    return Seat(item, x, z, floor, existing);
                }

                if (!Occupied(-4.5f, 6.45f, 3.6f, 3.45f))
                {
                    var shade = Group(root, "Pergola - afternoon coffee");
                    Put(shade, "furniture/CouchD", -4.55f, 8.17f, 180, 2.25f, deck);
                    Put(shade, "furniture/LoungeChair", -5.76f, 5.52f, 48, 1.08f, deck);
                    var table = Put(shade, "furniture/CouchTableB", -4.36f, 6.49f, 0, .95f, deck);
                    Put(shade, "Plants/PottedPlantB", -3.05f, 4.91f, 18, .85f, deck);
                    OnTable(shade, "Props/CoffeePot", table, -.12f, .04f, 32, .22f, existing);
                    OnTable(shade, "Props/CoffeeCupC", table, .14f, -.06f, -45, .12f, existing);
                }

                if (!Occupied(.15f, 7.75f, 2.45f, 6.4f))
                {
                    var sun = Group(root, "Sun deck - sea view");
                    Put(sun, "furniture/Lounger", .54f, 6.01f, 177, 2.12f, deck);
                    Put(sun, "furniture/Lounger", -.87f, 6.35f, 187, 2.02f, deck);
                    var side = Put(sun, "furniture/CouchTableD", -.1f, 8.02f, 0, .62f, deck);
                    Put(sun, "Plants/VasePalmSmall", 1.19f, 11.79f, 23, 1.08f, deck);
                    OnTable(sun, "Props/Glas", side, .02f, 0, 0, .085f, existing);
                }

                // Keep the full approach to the roof stair clear from z=13.5 to z=21.
                if (!Occupied(-7.72f, 18.9f, 2.65f, 4.2f))
                {
                    var dusk = Group(root, "West terrace - sunset");
                    Put(dusk, "furniture/GardenChair", -8.66f, 17.85f, 37, .89f, stone);
                    Put(dusk, "furniture/GardenChair", -7.26f, 19.85f, 213, .93f, stone);
                    var side = Put(dusk, "furniture/CouchTableC", -8.24f, 19.14f, 0, .72f, stone);
                    Put(dusk, "Props/LanternC", -8.99f, 20.62f, 19, .36f, stone);
                    OnTable(dusk, "Props/DecorativeBowl", side, 0, 0, 17, .26f, existing);
                }

                if (root.childCount == 0)
                {
                    Undo.RevertAllDownToGroup(group);
                    return;
                }
                Physics.SyncTransforms();
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log($"Finduck roof furnished: {root.childCount} areas, {root.Cast<Transform>().Sum(t => t.childCount)} items.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
