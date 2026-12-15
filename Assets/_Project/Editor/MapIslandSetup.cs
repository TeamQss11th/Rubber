using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Rubber.EditorTools
{
    public static class MapIslandSetup
    {
        const string ScenePath = "Assets/_Project/Scenes/Test/map.unity";
        const string Folder = "Assets/_Project/Art/MapIsland";
        static bool Outside(Vector3 p) => p.x < -40 || p.x > 40 || p.z < -23 || p.z > 50;

        [MenuItem("Rubber/Map/Surround walls with ocean")]
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var terrain = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).Single();
            string terrainPath = Folder + "/IslandTerrain.asset";
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(terrainPath);
            if (!data)
            {
                data = Object.Instantiate(terrain.terrainData);
                AssetDatabase.CreateAsset(data, terrainPath);
            }
            terrain.terrainData = data;
            terrain.GetComponent<TerrainCollider>().terrainData = data;
            int n = data.heightmapResolution;
            var heights = data.GetHeights(0, 0, n, n);
            var origin = terrain.transform.position;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                float wx = origin.x + x / (float)(n - 1) * data.size.x;
                float wz = origin.z + z / (float)(n - 1) * data.size.z;
                float distance = Mathf.Max(Mathf.Abs(wx) - 40, Mathf.Max(-23 - wz, wz - 50));
                if (distance <= 0) continue;
                float seabed = (-4 - origin.y) / data.size.y;
                heights[z, x] = Mathf.Lerp(heights[z, x], seabed, Mathf.SmoothStep(0, 1, distance / 1.5f));
            }
            data.SetHeights(0, 0, heights);
            data.treeInstances = data.treeInstances.Where(t => !Outside(origin + Vector3.Scale(t.position, data.size))).ToArray();
            // Remove exterior grass as well as tree instances painted into the terrain.
            for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
            {
                var details = data.GetDetailLayer(0, 0, data.detailWidth, data.detailHeight, layer);
                for (int z = 0; z < data.detailHeight; z++)
                for (int x = 0; x < data.detailWidth; x++)
                    if (Outside(origin + new Vector3((x+.5f)/data.detailWidth*data.size.x, 0, (z+.5f)/data.detailHeight*data.size.z)))
                        details[z, x] = 0;
                data.SetDetailLayer(0, 0, layer, details);
            }
            int removed = 0;
            var plants = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t =>
                t.name.StartsWith("Palm", StringComparison.OrdinalIgnoreCase) ||
                t.name.StartsWith("Plant", StringComparison.OrdinalIgnoreCase) && t.name != "Plants" ||
                t.name.StartsWith("Shrub", StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach (var t in plants)
            {
                if (!t) continue;
                // Prefabs' pivots are not always at their trunks; use their world-space footprint.
                var renderers = t.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                if (!Outside(bounds.center)) continue;
                Object.DestroyImmediate(t.gameObject);
                removed++;
            }
            var shader = Shader.Find("Rubber/Island Ocean");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Ocean shader failed to compile.");
            string materialPath = Folder + "/Ocean.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Island Ocean");
            if (old) Object.DestroyImmediate(old);
            var ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "Island Ocean";
            ocean.transform.position = new Vector3(0, -.65f, 13.5f);
            ocean.transform.localScale = new Vector3(200, 1, 200);
            Object.DestroyImmediate(ocean.GetComponent<Collider>());
            var renderer = ocean.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            EditorUtility.SetDirty(data);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            if (scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true)).Any())
                throw new InvalidOperationException("Unexpected Light in map scene.");
            Debug.Log($"MAP_ISLAND_COMPLETE: removed {removed} exterior plant objects; terrain cloned; ocean saved.");
        }
    }
}
