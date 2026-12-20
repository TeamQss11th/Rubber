using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    internal static class FinduckRestoreRoof
    {
        const string Review = "Assets/_Project/Scenes/Test/Finduck Environment Review.unity";
        const string Request = "Library/RestoreRoof.request";
        const string Label = "Restore rooftop furniture and planters";
        const string Snapshot = "Library/FinduckBeforeRoofClear.unity";

        [InitializeOnLoadMethod]
        static void Init()
        {
            if (!System.IO.File.Exists(Request)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != Review) return;
                System.IO.File.Delete(Request);
                Restore();
            };
        }

        static Transform Roof(Scene scene) => scene.GetRootGameObjects().Single(g => g.name == "BuildingD")
            .transform.Find("Hotel roof garden");

        [MenuItem("Tools/Finduck/Restore rooftop furniture and planters")]
        static void Restore()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Review || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open Finduck Environment Review in Edit Mode.");
            var target = Roof(scene);
            var temp = AssetDatabase.GenerateUniqueAssetPath("Assets/FinduckRoofRestoreSource.unity");
            System.IO.File.Copy(Snapshot, temp);
            Scene source = default;
            try
            {
                AssetDatabase.ImportAsset(temp, ImportAssetOptions.ForceSynchronousImport);
                source = EditorSceneManager.OpenScene(temp, OpenSceneMode.Additive);
                var original = Roof(source);
                var bed = target.Find("Parapet and timber deck/Deck bed");
                float drop = bed && bed.gameObject.activeInHierarchy ? 0f : .059f;
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(Label);
                int restored = 0;
                try
                {
                    void Merge(Transform src, Transform parent, float correction)
                    {
                        var match = parent.Find(src.name);
                        if (!match)
                        {
                            Transfer(src, parent, correction);
                            return;
                        }
                        Show(match);
                        foreach (var set in src.Cast<Transform>().ToArray().GroupBy(t => t.name))
                        {
                            var live = match.Cast<Transform>().Where(t => t.name == set.Key).ToList();
                            foreach (var item in set)
                            {
                                float dy = item.name == "Pier" || item.name == "Beam" || item.name == "Sun screen"
                                    ? drop : correction;
                                if (live.Count == 0)
                                {
                                    Transfer(item, match, dy);
                                    continue;
                                }
                                var nearest = live.OrderBy(t => (t.position - item.position).sqrMagnitude).First();
                                live.Remove(nearest);
                                if (item.gameObject.activeSelf) Show(nearest);
                            }
                        }
                    }

                    void Show(Transform t)
                    {
                        if (t.gameObject.activeSelf) return;
                        Undo.RecordObject(t.gameObject, Label);
                        t.gameObject.SetActive(true);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                        restored++;
                    }

                    void Transfer(Transform item, Transform parent, float dy)
                    {
                        item.SetParent(null, true);
                        SceneManager.MoveGameObjectToScene(item.gameObject, scene);
                        item.SetParent(parent, true);
                        item.position -= Vector3.up * dy;
                        if (item.name == "Shaded salon")
                        {
                            foreach (Transform child in item)
                                if (child.name == "Pier" || child.name == "Beam" || child.name == "Sun screen")
                                    child.position -= Vector3.up * drop;
                        }
                        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
                        Undo.RegisterCreatedObjectUndo(item.gameObject, Label);
                        restored++;
                    }

                    Merge(original.Find("Shaded salon"), target, 0);
                    Merge(original.Find("Rooftop flower beds"), target, 0);
                    const string name = "Finduck - Roof retreat";
                    var retreat = target.Find(name);
                    if (!retreat)
                    {
                        retreat = new GameObject(name).transform;
                        retreat.SetParent(target, false);
                        Undo.RegisterCreatedObjectUndo(retreat.gameObject, Label);
                    }
                    Show(retreat);
                    foreach (var zone in original.Find(name).Cast<Transform>().ToArray())
                        if (zone.childCount > 0) Merge(zone, retreat, drop);

                    var parts = target.GetComponentsInChildren<MeshRenderer>();
                    if (parts.Count(r => r.name == "Limestone planter") != 2 ||
                        parts.Count(r => r.name == "Planting bed") != 2 ||
                        parts.Count(r => r.name == "Limestone coping") != 8)
                        throw new InvalidOperationException("Unexpected planter count.");
                    Physics.SyncTransforms();
                    EditorSceneManager.MarkSceneDirty(scene);
                    Undo.CollapseUndoOperations(group);
                    Debug.Log($"Roof restoration complete: {restored} restored, two planters, eight rims, furniture={retreat.Cast<Transform>().Sum(t => t.childCount)}.");
                }
                catch
                {
                    Undo.RevertAllDownToGroup(group);
                    throw;
                }
            }
            finally
            {
                if (source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true);
                AssetDatabase.DeleteAsset(temp);
            }
        }
    }
}
