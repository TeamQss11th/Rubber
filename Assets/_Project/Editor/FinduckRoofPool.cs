using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    internal static class FinduckRoofPool
    {
        const string Label = "Rooftop plunge pool";
        const string Review = "Assets/_Project/Scenes/Test/Finduck Environment Review.unity";

        [InitializeOnLoadMethod]
        static void CheckRequest()
        {
            const string request = "Library/FinduckRoofPool.request";
            if (!System.IO.File.Exists(request)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != Review) return;
                System.IO.File.Delete(request);
                Install();
            };
        }

        [MenuItem("Tools/Finduck/Install rooftop plunge pool")]
        internal static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Review || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open Finduck Environment Review in Edit Mode.");
            var hotel = scene.GetRootGameObjects().Single(g => g.name == "BuildingD").transform;
            var roof = hotel.Find("Hotel roof garden");
            var previous = roof.Find(Label);
            var deck = roof.Find("Parapet and timber deck");
            var basePanel = deck.Find("Deck bed");
            var boards = deck.Cast<Transform>().Where(t => t.name == "Teak").ToArray();
            var floor = hotel.Find("Level2 Floor");
            var tiles = floor.GetComponentsInChildren<MeshRenderer>();
            float height = tiles.Single(r => r.name == "Roof2x2 (32)").bounds.max.y;
            const float width = 8.88f, depth = 7.5f;
            const float xEdge = width / 2, zEdge = depth / 2;
            var center = new Vector3(-3.5f, height, 7.9f);
            var rotation = Quaternion.Euler(0, 180, 0);
            var liner = previous ? previous.Find("Blue liner") : null;
            bool reuse = liner && previous.Find("Tubular frame") &&
                         liner.localScale == new Vector3(width, .06f, depth);
            if (reuse && !basePanel.gameObject.activeSelf && previous.position == center &&
                Quaternion.Angle(previous.rotation, rotation) < .01f) return;
            var footprint = new Bounds(center + Vector3.up * .46f, new Vector3(width + .86f, .9f, depth + .86f));
            var entrance = new Bounds(center + new Vector3(0, .64f, zEdge + .52f), new Vector3(1.4f, 1.26f, 1.1f));
            // Preserve the seating layout while moving it to the open bay beside the stairs.
            var retreat = roof.Find("Finduck - Roof retreat");
            var salon = roof.Find("Shaded salon");
            var seating = salon.Cast<Transform>()
                .Where(t => t.name == "Pier" || t.name == "Beam" || t.name == "Sun screen")
                .Concat(retreat.Cast<Transform>().Where(t => t.name == "Pergola - afternoon coffee" ||
                    t.name == "Sun deck - sea view")).ToArray();
            var piers = seating.Where(t => t.name == "Pier").ToArray();
            var shift = piers.Length == 0 ? Vector3.zero :
                new Vector3(-5.16f - piers.Min(t => t.position.x), 0, 15.72f - piers.Min(t => t.position.z));
            foreach (var r in roof.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || (previous && r.transform.IsChildOf(previous))) continue;
                if (r.transform.parent == deck && (r.name == "Teak" || r.name == "Deck bed")) continue;
                var bounds = r.bounds;
                if (seating.Any(t => r.transform.IsChildOf(t))) bounds.center += shift;
                if (footprint.Intersects(bounds) || entrance.Intersects(bounds))
                    throw new InvalidOperationException("Pool area occupied by " + r.name);
            }
            foreach (var area in new[] { footprint, entrance })
            {
                for (int i = 0; i <= 12; i++)
                for (int j = 0; j <= 8; j++)
                {
                    var point = new Vector3(Mathf.Lerp(area.min.x, area.max.x, i / 12f), height - .05f,
                        Mathf.Lerp(area.min.z, area.max.z, j / 8f));
                    if (!tiles.Any(r => r.bounds.Contains(point) && Mathf.Abs(r.bounds.max.y - height) < .02f))
                        throw new InvalidOperationException("Missing roof support at " + point);
                }
            }

            var white = AssetDatabase.LoadAssetAtPath<Material>("Assets/Modern Villa/Materials/mv_plain_white.mat");
            var water = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/PoolPrototype/PoolWater.mat");
            if (!white || !water) throw new InvalidOperationException("Missing pool materials.");
            Material Vinyl(string name, Color tint)
            {
                string path = "Assets/_Project/Art/PoolPrototype/" + name + ".mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing) return existing;
                var material = new Material(white) { name = name };
                material.SetColor("_BaseColor", tint);
                material.SetFloat("_Smoothness", .38f);
                AssetDatabase.CreateAsset(material, path);
                return material;
            }
            var navy = Vinyl("RoofPoolNavy", new Color(.009f, .036f, .105f));
            var aqua = Vinyl("RoofPoolLiner", new Color(.035f, .54f, .82f));
            var block = basePanel.GetComponent<MeshFilter>().sharedMesh;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Label);
            try
            {
                if (basePanel.gameObject.activeSelf)
                {
                    float drop = boards.Max(t => t.GetComponent<Renderer>().bounds.max.y) - height;
                    if (drop < 0 || drop > .1f) throw new InvalidOperationException("Unexpected deck height.");
                    shift.y = -drop;
                    foreach (var part in boards.Append(basePanel))
                    {
                        Undo.RecordObject(part.gameObject, Label);
                        part.gameObject.SetActive(false);
                    }
                }
                foreach (var part in seating)
                {
                    Undo.RecordObject(part, Label);
                    part.position += shift;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                }
                if (reuse)
                {
                    Undo.RecordObject(previous, Label);
                    previous.SetPositionAndRotation(center, rotation);
                    Physics.SyncTransforms();
                    EditorSceneManager.MarkSceneDirty(scene);
                    Undo.CollapseUndoOperations(group);
                    Debug.Log($"Roof pool relocated to {previous.position:F3}; deck removed, entry facing +Z.");
                    return;
                }
                if (previous) Undo.DestroyObjectImmediate(previous.gameObject);
                var root = new GameObject(Label).transform;
                root.SetPositionAndRotation(center, rotation);
                Undo.RegisterCreatedObjectUndo(root.gameObject, Label);
                Undo.SetTransformParent(root, roof, Label);
                var frame = new GameObject("Tubular frame").transform;
                frame.SetParent(root, false);
                Undo.RegisterCreatedObjectUndo(frame.gameObject, Label);

                void Panel(string name, Material finish, Vector3 position, Vector3 size, bool solid = false)
                {
                    var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                    part.transform.SetParent(root, false);
                    part.transform.localPosition = position;
                    part.transform.localScale = size;
                    part.GetComponent<MeshFilter>().sharedMesh = block;
                    part.GetComponent<MeshRenderer>().sharedMaterial = finish;
                    if (solid) part.AddComponent<BoxCollider>().size = Vector3.one;
                    Undo.RegisterCreatedObjectUndo(part, Label);
                }

                void Pipe(Vector3 a, Vector3 b, float diameter)
                {
                    var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    UnityEngine.Object.DestroyImmediate(pipe.GetComponent<Collider>());
                    pipe.name = "Frame tube";
                    pipe.transform.SetParent(frame, false);
                    pipe.transform.localPosition = (a + b) / 2;
                    pipe.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                    pipe.transform.localScale = new Vector3(diameter, Vector3.Distance(a, b) / 2, diameter);
                    pipe.GetComponent<MeshRenderer>().sharedMaterial = white;
                    Undo.RegisterCreatedObjectUndo(pipe, Label);
                }

                Panel("Blue liner", aqua, new Vector3(0,.03f,0), new Vector3(width,.06f,depth), true);
                foreach (var normal in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    bool broad = normal.z != 0;
                    float length = broad ? width : depth - .1f;
                    var edge = normal * ((broad ? zEdge : xEdge) - .025f);
                    var along = broad ? Vector3.right : Vector3.forward;
                    Vector3 Size(float h, float thickness) => broad
                        ? new Vector3(length,h,thickness) : new Vector3(thickness,h,length);
                    Panel("Navy liner wall", navy, edge + Vector3.up * .4f, Size(.8f,.05f), true);
                    Panel("Inner lining", aqua, edge - normal * .026f + Vector3.up * .42f, Size(.76f,.004f));
                    Panel("White sleeve", white, edge + normal * .026f + Vector3.up * .71f, Size(.18f,.006f));
                    var rail = edge + Vector3.up * .8f;
                    var half = along * ((broad ? width : depth) / 2);
                    Pipe(rail - half, rail + half, .076f);
                    const int braces = 10;
                    for (int i = 0; i < braces; i++)
                    {
                        float offset = length * ((i + .5f) / braces - .5f);
                        if (normal == Vector3.back && Mathf.Abs(offset) < .7f) continue;
                        var joint = edge + along * offset;
                        var foot = joint + normal * .39f + Vector3.up * .035f;
                        Pipe(joint + normal * .05f + Vector3.up * .78f, foot, .048f);
                        Pipe(foot, joint + Vector3.up * .035f, .045f);
                        Pipe(foot - along * .105f, foot + along * .105f, .062f);
                    }
                }

                // Leave the south bay open for a matching set of inside and outside steps.
                for (int i = 0; i < 3; i++)
                {
                    float h = .2f * (i + 1);
                    Panel("Entry step", white, new Vector3(0,h/2,-zEdge-.85f+i*.34f),
                        new Vector3(1.18f,h,.34f), true);
                    Panel("Submerged step", aqua, new Vector3(0,.06f+h/2,-zEdge+.9f-i*.34f),
                        new Vector3(1.18f,h,.34f), true);
                }
                foreach (int sign in new[] { -1, 1 })
                {
                    var grip = new Vector3(sign * .57f, 1.22f, -zEdge);
                    Pipe(grip + Vector3.back * .42f, grip + Vector3.forward * .42f, .044f);
                    foreach (int direction in new[] { -1, 1 })
                    {
                        var end = grip + Vector3.forward * (.42f * direction);
                        Pipe(end, new Vector3(end.x,.4f,end.z), .044f);
                    }
                }

                var surface = GameObject.CreatePrimitive(PrimitiveType.Plane);
                surface.name = "Water";
                UnityEngine.Object.DestroyImmediate(surface.GetComponent<MeshCollider>());
                surface.transform.SetParent(root, false);
                surface.transform.localPosition = Vector3.up * .71f;
                surface.transform.localScale = new Vector3((width - .1f) / 10, 1, (depth - .1f) / 10);
                var renderer = surface.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = water;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Undo.RegisterCreatedObjectUndo(surface, Label);
                Physics.SyncTransforms();
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log($"Roof pool installed {width} x {depth} at {center:F3}, water {renderer.bounds.center.y:F3}");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
