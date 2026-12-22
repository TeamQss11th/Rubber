using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    internal static class FinduckGroundSurfaces
    {
        const string ScenePath = "Assets/_Project/Scenes/Test/Finduck Environment Review.unity";
        const string Label = "Apply Apricot ground floor surfaces";
        const string Request = "Library/FinduckGroundSurfaces.request";

        [InitializeOnLoadMethod]
        static void CheckRequest()
        {
            if (!System.IO.File.Exists(Request)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != ScenePath) return;
                System.IO.File.Delete(Request);
                Apply();
            };
        }

        [MenuItem("Tools/Finduck/Apply Apricot ground floor surfaces")]
        internal static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
                throw new InvalidOperationException("Open Finduck Environment Review in Edit Mode.");

            bool save = !scene.isDirty;
            var roots = scene.GetRootGameObjects();
            var basin = roots.Single(o => o.name == "PoolLevel").GetComponent<MeshRenderer>();
            var water = Load("Assets/_Project/Art/PoolPrototype/PoolWater.mat");
            var replacements = new Dictionary<Material, Material>();
            foreach (string name in new[] { "mv_Floor", "mv_pool_props", "mv_railing", "mv_dark_metal" })
            {
                var source = Load("Assets/Modern Villa/Materials/" + name + ".mat");
                replacements.Add(source, Load("Assets/_Project/Lighting/Apricot/Surfaces/" + name + ".mat"));
            }

            var counts = replacements.Values.Append(water).ToDictionary(m => m, m => 0);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Label);
            int changes = 0;
            try
            {
                foreach (var renderer in roots.SelectMany(o => o.GetComponentsInChildren<MeshRenderer>()))
                {
                    // Ground floor levels are 1.45 and 2.40. The guest upper floor starts at 4.25.
                    if (renderer.bounds.min.y >= 4.2f || renderer.bounds.max.y < 0) continue;
                    var slots = renderer.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        var current = slots[i];
                        if (!current) continue;
                        if (renderer == basin && i == 0) slots[i] = water;
                        else if (replacements.TryGetValue(current, out var target)) slots[i] = target;
                        if (counts.ContainsKey(slots[i])) counts[slots[i]]++;
                        changed |= current != slots[i];
                    }
                    if (!changed) continue;
                    Undo.RecordObject(renderer, Label);
                    renderer.sharedMaterials = slots;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    changes++;
                }
                if (basin.sharedMaterial != water || counts.Keys.Any(m => !m.shader || ShaderUtil.ShaderHasError(m.shader)))
                    throw new InvalidOperationException("Check the Apricot shaders and PoolLevel water surface.");
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                if (changes > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (save && !EditorSceneManager.SaveScene(scene))
                        throw new InvalidOperationException("Could not save the scene.");
                }
                Debug.Log($"Finduck Apricot applied: {changes} renderers, saved={!scene.isDirty}, " +
                    string.Join(", ", counts.Select(pair => $"{pair.Key.name}={pair.Value}")));
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static Material Load(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            return material ? material : throw new InvalidOperationException("Missing " + path);
        }
    }
}
