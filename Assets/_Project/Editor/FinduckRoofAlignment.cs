using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    internal static class FinduckRoofAlignment
    {
        const string Label = "Align roof to return stairs";

        [MenuItem("Tools/Finduck/Align roof to return stairs")]
        internal static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.name != "Finduck Environment Review")
                throw new InvalidOperationException("Open Finduck Environment Review in edit mode.");

            var hotel = scene.GetRootGameObjects().Single(g => g.name == "BuildingD").transform;
            var garden = hotel.Find("Hotel roof garden");
            var access = garden.Find("Roof access");
            var flight = hotel.Find("Hotel third floor/Hotel return stairs (1)");
            var slope = flight.Find("Walkable slope");
            var tiles = hotel.Find("Level2 Floor").GetComponentsInChildren<MeshRenderer>(true);
            var opening = tiles.Where(r => r.name == "Roof2x2 (24)" || r.name == "Roof2x2 (25)").ToArray();
            var former = tiles.Where(r => r.name == "Roof2x2 (26)" || r.name == "Roof2x2 (27)").ToArray();
            if (opening.Length != 2 || former.Length != 2 || !slope)
                throw new InvalidOperationException("Check the roof tiles and return stair.");
            float roof = tiles.Single(r => r.name == "Roof2x2 (32)").bounds.max.y;
            float floor = hotel.Find("Hotel third floor/Upper landing/Roof2x2 (32)").GetComponent<Renderer>().bounds.max.y;
            var anchor = new Vector3(-7f, roof, 18f);
            if (Mathf.Abs(roof - floor - 2.79f) > .01f || Mathf.Abs(slope.position.x + 7f) > .5f)
                throw new InvalidOperationException("Unexpected roof stair position.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Label);
            try
            {
                foreach (var tile in former) Enable(tile.gameObject, true);
                foreach (var tile in opening) Enable(tile.gameObject, false);
                Enable(access.Find("Roof stair contact").gameObject, false);
                foreach (Transform part in access)
                    if (part.name == "Stairs(Clone)") Enable(part.gameObject, false);

                // Rotate the whole copied flight about its walk surface, not the offset group pivot.
                Undo.RecordObject(flight, Label);
                flight.rotation = Quaternion.Euler(0, 180, 0);
                flight.position += new Vector3(anchor.x, (floor + roof) / 2, anchor.z) - slope.position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(flight);

                var rails = access.Cast<Transform>().Where(t => t.name.StartsWith("Railing2m")).ToArray();
                if (rails.Length != 5) throw new InvalidOperationException("Expected five roof guard rails.");
                var ordered = rails.OrderBy(t => BoundsOf(t).center.z).ToArray();
                for (int row = 0; row < 2; row++)
                {
                    var pair = ordered.Skip(row * 2).Take(2).OrderBy(t => BoundsOf(t).center.x).ToArray();
                    Seat(pair[0], anchor.x - 1.05f, roof, anchor.z - 1 + row * 2);
                    Seat(pair[1], anchor.x + 1.05f, roof, anchor.z - 1 + row * 2);
                }
                Seat(ordered[4], anchor.x, roof, anchor.z + 2.05f);

                float deck = garden.Find("Parapet and timber deck").GetComponentsInChildren<MeshRenderer>()
                    .Where(r => r.name == "Teak").Select(r => r.bounds.max.y).DefaultIfEmpty(roof).Max();
                var retreat = garden.Find("Finduck - Roof retreat");
                var coffee = retreat.Find("Pergola - afternoon coffee");
                var sun = retreat.Find("Sun deck - sea view");
                void Snap(Transform zone, string name, float x, float y, float z)
                {
                    var item = zone.Find(name);
                    if (item && item.gameObject.activeInHierarchy)
                        Seat(item, x + zone.position.x, y, z + zone.position.z);
                }
                Snap(coffee, "CouchD", -4.55f, deck, 8.17f);
                Snap(coffee, "LoungeChair", -5.76f, deck, 5.52f);
                Snap(coffee, "CouchTableB", -4.36f, deck, 6.49f);
                var table = coffee.Find("CouchTableB");
                if (table)
                {
                    float surface = BoundsOf(table).max.y;
                    Snap(coffee, "CoffeePot", -4.48f, surface, 6.53f);
                    Snap(coffee, "CoffeeCupC", -4.22f, surface, 6.43f);
                }
                Snap(sun, "CouchTableD", -.1f, deck, 8.02f);
                var side = sun.Find("CouchTableD");
                if (side) Snap(sun, "Glas", -.08f, BoundsOf(side).max.y, 8.02f);
                foreach (Transform item in sun)
                    if (item.name == "Lounger")
                    {
                        bool east = BoundsOf(item).center.x > sun.position.x;
                        Seat(item, sun.position.x + (east ? .54f : -.87f), deck,
                            sun.position.z + (east ? 6.01f : 6.35f));
                    }

                // Keep existing loose props together when clearing the landing.
                var amenities = garden.Find("Finduck - Roof spa and barbecue");
                if (amenities)
                    Snap(amenities.Find("West - barbecue and fire"), "Firebowl", -3.1f, roof, 18.2f);
                var west = retreat.Find("West terrace - sunset");
                if (west && west.childCount > 0 && west.position.x < 1f)
                {
                    Undo.RecordObject(west, Label);
                    west.position += Vector3.right * 4.2f;
                }
                Physics.SyncTransforms();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log($"Roof aligned: slope {slope.position:F3}, roof {roof:F3}, deck {deck:F3}");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static Bounds BoundsOf(Transform t) => t.GetComponentsInChildren<MeshRenderer>()
            .Select(r => r.bounds).Aggregate((a,b) => { a.Encapsulate(b); return a; });

        static void Seat(Transform t, float x, float bottom, float z)
        {
            var b = BoundsOf(t);
            Undo.RecordObject(t, Label);
            t.position += new Vector3(x - b.center.x, bottom - b.min.y, z - b.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }

        static void Enable(GameObject item, bool active)
        {
            if (item.activeSelf == active) return;
            Undo.RecordObject(item, Label);
            item.SetActive(active);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        }
    }
}
