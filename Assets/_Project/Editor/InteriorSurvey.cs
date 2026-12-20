using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    internal static class InteriorSurvey
    {
        const string Label = "Hotel return stairs";
        const string Review = "Assets/_Project/Scenes/Test/Finduck Environment Review.unity";

        [MenuItem("Tools/Finduck/Repair hotel stairs")]
        internal static void Repair()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Review || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open Finduck Environment Review in Edit Mode.");

            var hotel = scene.GetRootGameObjects().Single(o => o.name == "BuildingD").transform;
            var upper = hotel.Find("Hotel third floor");
            var old = upper.Find(Label);
            if (old && old.Find("Walkable slope")) return;

            var lower = hotel.Find("Level0/Stairs");
            var flight = upper.Find("Stairs");
            var threshold = upper.Find("Stair threshold");
            var tiles = upper.Find("Upper landing").GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.name.StartsWith("Roof2x2", StringComparison.Ordinal) &&
                            Mathf.Abs(r.bounds.center.x + 5f) < .08f &&
                            Mathf.Abs(r.bounds.center.z - 18f) < 1.1f).ToArray();
            if (tiles.Length != 2) throw new InvalidOperationException("Check the upper landing.");
            var extension = hotel.Find("Level0/Stairs (1)");
            var original = lower.GetComponent<MeshRenderer>().bounds;
            var side = extension.GetComponent<MeshRenderer>();
            var sideBounds = side.localBounds;
            var sideCenter = extension.TransformPoint(sideBounds.center);
            float sideWidth = Mathf.Abs(extension.TransformVector(Vector3.forward * sideBounds.size.z).x);
            original.Encapsulate(sideCenter + Vector3.right * (sideWidth / 2));
            float width = original.size.x;
            if (width < 1.6f || width > 1.9f)
                throw new InvalidOperationException($"Unexpected original stair width {width}.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Label);
            try
            {
                if (old) Undo.DestroyObjectImmediate(old.gameObject);
                var root = new GameObject(Label).transform;
                Undo.RegisterCreatedObjectUndo(root.gameObject, Label);
                Undo.SetTransformParent(root, upper, Label);
                var middle = threshold.GetComponent<MeshRenderer>().bounds.max.y;
                float top = tiles[0].bounds.max.y;

                // Move the opening one bay east. Both flights now have a full-width landing.
                foreach (var tile in tiles)
                {
                    Undo.RecordObject(tile.transform, Label);
                    tile.transform.position += Vector3.left * 2;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(tile.transform);
                }
                SetActive(upper.Find("Upper stair threshold"), false);
                SetActive(extension, true);
                SetActive(flight, false);
                SetActive(upper.Find("Stairs (1)"), false);
                var lounge = upper.Find("Sea lounge/Couch Group");
                foreach (Transform rug in lounge)
                {
                    if (!rug.name.StartsWith("CarpetA", StringComparison.Ordinal)) continue;
                    SetActive(rug, true);
                    var renderer = rug.GetComponentInChildren<MeshRenderer>();
                    var bounds = renderer.bounds;
                    if (bounds.min.x >= -4f || bounds.max.z <= 16f || bounds.min.z >= 20f) continue;
                    // Keep the sofa-side edge fixed and trim only the overhang.
                    Undo.RecordObject(rug, Label);
                    float ratio = (bounds.max.x + 3.98f) / bounds.size.x;
                    if (ratio <= 0) throw new InvalidOperationException("Check lounge carpet position.");
                    var scale = rug.localScale;
                    int axis = Mathf.Abs(rug.right.x) > .9f ? 0 : 2;
                    scale[axis] *= ratio;
                    rug.localScale = scale;
                    rug.position += Vector3.right * (bounds.max.x - renderer.bounds.max.x);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(rug);
                }

                const int count = 16;
                const float run = 4f / count;
                for (int i = 0; i < count; i++)
                {
                    float y = Mathf.Lerp(middle, top, (i + 1f) / count);
                    Slab(threshold, root, "Tread " + (i + 1), -5f, y,
                        16f + (i + .5f) * run, width, run, .085f);
                }
                // One continuous contact surface avoids catching the capsule on the open risers.
                var slope = new GameObject("Walkable slope").transform;
                Undo.RegisterCreatedObjectUndo(slope.gameObject, Label);
                Undo.SetTransformParent(slope, root, Label);
                Undo.RecordObject(slope, Label);
                float rise = top - middle;
                slope.SetPositionAndRotation(new Vector3(-5f, middle + rise / 2, 18f),
                    Quaternion.Euler(-Mathf.Atan2(rise, 4f) * Mathf.Rad2Deg, 0, 0));
                var contact = Undo.AddComponent<BoxCollider>(slope.gameObject);
                contact.size = new Vector3(width, .08f, Mathf.Sqrt(16f + rise * rise));
                contact.center = Vector3.down * .04f;
                Physics.SyncTransforms();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static void Slab(Transform source, Transform root, string name, float x, float y, float z,
            float width, float depth, float thickness)
        {
            var part = UnityEngine.Object.Instantiate(source.gameObject, root);
            part.name = name;
            part.GetComponent<BoxCollider>().enabled = false;
            Undo.RegisterCreatedObjectUndo(part, Label);
            var renderer = part.GetComponent<MeshRenderer>();
            var size = renderer.bounds.size;
            var t = part.transform;
            Undo.RecordObject(t, Label);
            t.localScale = Vector3.Scale(t.localScale, new Vector3(width / size.x, thickness / size.y, depth / size.z));
            var b = renderer.bounds;
            t.position += new Vector3(x - b.center.x, y - b.max.y, z - b.center.z);
        }

        static void SetActive(Transform part, bool active)
        {
            if (!part || part.gameObject.activeSelf == active) return;
            Undo.RecordObject(part.gameObject, Label);
            part.gameObject.SetActive(active);
            PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
        }
    }
}
