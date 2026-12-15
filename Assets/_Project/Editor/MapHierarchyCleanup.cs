using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Rubber.EditorTools
{
    internal static class MapHierarchyCleanup
    {
        static string Family(GameObject g) => Regex.Replace(g.name, @" \(\d+\)$", "");
        static string Source(GameObject g) => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) ?? "";

        static void Pair(Transform source, Transform target, Dictionary<Object,Object> links)
        {
            links[source.gameObject] = target.gameObject;
            var targetComponents = target.GetComponents<Component>().Where(c => c).ToLookup(c => c.GetType());
            foreach (var group in source.GetComponents<Component>().Where(c => c).GroupBy(c => c.GetType()))
            {
                var equivalents = targetComponents[group.Key].ToArray();
                int index = 0;
                foreach (var component in group)
                {
                    if (index < equivalents.Length) links[component] = equivalents[index];
                    index++;
                }
            }
            var children = target.Cast<Transform>().GroupBy(c => c.name)
                .ToDictionary(g => g.Key, g => new List<Transform>(g));
            foreach (Transform child in source)
            {
                if (!children.TryGetValue(child.name, out var candidates) || candidates.Count == 0) continue;
                var match = candidates.OrderBy(c => (c.localPosition-child.localPosition).sqrMagnitude).First();
                candidates.Remove(match);
                Pair(child,match,links);
            }
        }

        internal static void Run()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/_Project/Scenes/Test/map.unity" || Application.isPlaying)
                throw new InvalidOperationException("Open map in Edit Mode.");
            const string folder = "Temp/reference-coast-layout";
            Directory.CreateDirectory(folder);
            var roots = scene.GetRootGameObjects();
            var links = new Dictionary<Object,Object>();
            var duplicates = new List<GameObject>();
            foreach (var family in roots.GroupBy(g => (Family(g),Source(g))))
            {
                var kept = new List<GameObject>();
                foreach (var obj in family.OrderByDescending(g => g.activeSelf).ThenBy(g => g.name.Length).ThenBy(g => g.name))
                {
                    var t = obj.transform;
                    var match = kept.FirstOrDefault(g =>
                        ((g.transform.position-t.position).sqrMagnitude < .0004f ||
                         (g.name=="Island Ocean" && obj.name=="Island Ocean (1)" && !obj.activeSelf)) &&
                        Quaternion.Angle(g.transform.rotation,t.rotation)<.1f &&
                        (g.transform.localScale-t.localScale).sqrMagnitude<.0001f);
                    if (!match) { kept.Add(obj); continue; }
                    Pair(t,match.transform,links);
                    duplicates.Add(obj);
                }
            }
            var discarded = duplicates.ToHashSet();
            var edits = new List<(Component component,string property,Object value)>();
            foreach (var root in roots.Where(r => !discarded.Contains(r)))
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (!c || c is Transform) continue;
                using var serialized = new SerializedObject(c);
                var it = serialized.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var value = it.objectReferenceValue;
                    if (!value) continue;
                    if (links.TryGetValue(value,out var replacement))
                        edits.Add((c,it.propertyPath,replacement));
                    else
                    {
                        var tr = value is Component comp ? comp.transform : (value as GameObject)?.transform;
                        if(tr && discarded.Contains(tr.root.gameObject))
                            throw new InvalidOperationException($"Unmatched live reference: {c.name}.{it.propertyPath} to {tr.name}");
                    }
                }
            }
            var report = duplicates.Select(g => g.name+" -> "+links[g].name).ToList();
            if (duplicates.Count>0)
            {
                string backup=folder+"/before-hierarchy-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity";
                if (!EditorSceneManager.SaveScene(scene,backup,true)) throw new IOException("Scene backup failed.");
                foreach(var edit in edits)
                {
                    using var so=new SerializedObject(edit.component);
                    so.FindProperty(edit.property).objectReferenceValue=edit.value;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach(var duplicate in duplicates) Object.DestroyImmediate(duplicate);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Map save failed.");
            }
            report.Add($"Removed {duplicates.Count} roots; remapped {edits.Count} references.");
            report.AddRange(scene.GetRootGameObjects().GroupBy(Family).Where(g=>g.Count()>1)
                .Select(g=>"Remaining: "+string.Join(" | ",g.Select(r=>r.name+" "+r.transform.position))));
            File.WriteAllLines(folder+"/hierarchy-result.txt",report);
        }
    }
}
