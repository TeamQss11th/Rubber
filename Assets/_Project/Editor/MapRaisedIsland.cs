using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Rubber.EditorTools
{
    public static class MapRaisedIsland
    {
        const string ScenePath = "Assets/_Project/Scenes/Test/map.unity";
        const string Folder = "Assets/_Project/Art/MapIsland";
        const float PlateauHeight = 3.2f;
        const string StateName = "Island Elevation State";
        const string RocksName = "Raised island - rock edge";

        static float Rise(Vector3 p)
        {
            float d = MapIslandOutline.TileDistance(p);
            float width = MapIslandOutline.BeachWidth(p);
            return PlateauHeight * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, width * .72f, d)));
        }

        public static void RunBatch()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Apply();
        }

        public static void FinalizeBatch()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            DisableExtraOceans(scene);
            var terrain = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>(true))
                .Single(t => t.name == "Terrain" && t.gameObject.activeInHierarchy);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Validate(scene, terrain, AssetDatabase.LoadAssetAtPath<TerrainData>(Folder + "/LowIslandTerrain.asset"));
            Preview();
            Debug.Log("MAP_RAISED_FINAL: extra ocean disabled; beach and plateau verified and saved.");
        }

        static void DisableExtraOceans(UnityEngine.SceneManagement.Scene scene)
        {
            var ocean = scene.GetRootGameObjects().Single(g => g.name == "Island Ocean");
            ocean.SetActive(true);
            foreach (var renderer in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
                if (renderer.gameObject != ocean && renderer.sharedMaterials.Any(m => m && m.shader.name == "Rubber/Island Ocean"))
                    renderer.gameObject.SetActive(false);
        }

        [MenuItem("Rubber/Map/Raise island and shape beach slopes")]
        public static void Apply()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath || Application.isPlaying || Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode, with no light bake running.");
            Directory.CreateDirectory("Docs/MapRaisedIsland/Backup");
            EditorSceneManager.SaveScene(scene, "Docs/MapRaisedIsland/Backup/map.unity", true);
            var terrain = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>(true))
                .Single(t => t.name == "Terrain" && t.gameObject.activeInHierarchy);
            DisableExtraOceans(scene);
            var data = terrain.terrainData;
            // Use a saved map material: the source scene referenced a terrain material absent from Assets.
            string terrainMaterialPath = Folder + "/IslandTerrain.mat";
            var terrainMaterial = AssetDatabase.LoadAssetAtPath<Material>(terrainMaterialPath);
            if (!terrainMaterial)
            {
                var terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (!terrainShader || ShaderUtil.ShaderHasError(terrainShader)) throw new InvalidOperationException("Terrain shader unavailable.");
                terrainMaterial = new Material(terrainShader);
                AssetDatabase.CreateAsset(terrainMaterial, terrainMaterialPath);
            }
            terrain.materialTemplate = terrainMaterial;
            terrain.drawHeightmap = true;
            terrain.lightmapIndex = -1;
            if (AssetDatabase.GetAssetPath(data) != Folder + "/IslandTerrain.asset")
                throw new InvalidOperationException("Map-only terrain is required.");
            string baselinePath = Folder + "/LowIslandTerrain.asset";
            var baseline = AssetDatabase.LoadAssetAtPath<TerrainData>(baselinePath);
            if (!baseline)
            {
                baseline = Object.Instantiate(data);
                baseline.name = "LowIslandTerrain";
                AssetDatabase.CreateAsset(baseline, baselinePath);
            }
            var state = scene.GetRootGameObjects().FirstOrDefault(g => g.name == StateName);
            float previousHeight = state ? state.transform.position.y : 0;
            float delta = PlateauHeight - previousHeight;
            if (!state) state = new GameObject(StateName);

            // Shift the existing architecture together, preserving all relative heights and pool depth.
            if (Mathf.Abs(delta) > .001f)
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root == state || root.name == RocksName || root.name == "Island Ocean" || root.GetComponent<Terrain>() || root.GetComponent<Light>()) continue;
                    root.transform.position += Vector3.up * delta;
                }
                foreach (var component in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)))
                {
                    if (!component) continue;
                    var serialized = new SerializedObject(component);
                    var property = serialized.GetIterator();
                    while (property.Next(true))
                    {
                        if (property.propertyType == SerializedPropertyType.Vector3 &&
                            (property.propertyPath.EndsWith(".feet") || property.propertyPath.EndsWith(".approach") ||
                             property.propertyPath.StartsWith("spots.Array.data[") && property.propertyPath.EndsWith(".position") || property.propertyPath == "poolReturnPoint"))
                        {
                            var p = property.vector3Value;
                            p.y += Rise(p) * (delta / PlateauHeight);
                            property.vector3Value = p;
                        }
                        if (component.GetType().Name == "VillaPoolWater" && property.propertyPath == "bottom") property.floatValue += delta;
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                // Standalone beach furniture and vegetation follow the sloped sand instead of floating at plateau height.
                var prefabs = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                    .Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                        (!t.parent || !PrefabUtility.IsPartOfPrefabInstance(t.parent.gameObject))).ToArray();
                foreach (var t in prefabs)
                {
                    var renderers = t.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length == 0) continue;
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    float rise = Rise(bounds.center);
                    t.position += Vector3.up * (rise - PlateauHeight) * (delta / PlateauHeight);
                }
            }
            state.transform.position = Vector3.up * PlateauHeight;
            int n = data.heightmapResolution;
            var heights = baseline.GetHeights(0, 0, n, n);
            var origin = terrain.transform.position;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                var p = origin + new Vector3(x / (float)(n - 1) * data.size.x, 0, z / (float)(n - 1) * data.size.z);
                float distance = MapIslandOutline.TileDistance(p);
                if (distance > 0)
                {
                    float width = MapIslandOutline.BeachWidth(p);
                    float baseY = distance <= width + 4
                        ? Mathf.Lerp(.025f, -1.325f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(width - 4, width + 4, distance)))
                        : Mathf.Lerp(-1.325f, -4, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(width + 4, width + 11, distance)));
                    heights[z, x] = (baseY + Rise(p) - origin.y) / data.size.y;
                }
                else heights[z, x] += Rise(p) / data.size.y;
            }
            data.SetHeights(0, 0, heights);
            terrain.Flush();
            BuildGroundSurface(scene, terrain);
            BuildRocks(scene, terrain);
            Physics.SyncTransforms();
            EditorUtility.SetDirty(data);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Validate(scene, terrain, baseline);
            Preview();
            Debug.Log("MAP_RAISED_COMPLETE: 3.2m plateau; graduated beach slopes; faceted northern/western stone edge; scene saved.");
        }

        internal static void BuildGroundSurface(UnityEngine.SceneManagement.Scene scene, Terrain terrain)
        {
            const string name = "Raised island - ground surface";
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
            if (old) Object.DestroyImmediate(old);
            // One visible surface follows the same heightfield as the TerrainCollider.
            // This also avoids relying on editor-only terrain render caches in batch previews.
            const float step = .8f, minX = -85, minZ = -125;
            const int columns = 214, rows = 294;
            var vertices = new Vector3[columns * rows]; var uv = new Vector2[vertices.Length];
            var triangles = new List<int>();
            for (int z = 0; z < rows; z++) for (int x = 0; x < columns; x++)
            {
                int i = z * columns + x;
                var p = new Vector3(minX + x * step, 0, minZ + z * step);
                var local = p - terrain.transform.position;
                p.y = terrain.terrainData.GetInterpolatedHeight(local.x / terrain.terrainData.size.x, local.z / terrain.terrainData.size.z) + terrain.transform.position.y;
                vertices[i] = p; uv[i] = new Vector2(p.x * .5f, p.z * .5f);
                if (x == columns - 1 || z == rows - 1) continue;
                var center = p + new Vector3(step * .5f, 0, step * .5f);
                // Keep the terrain at the cliff-to-beach ends so the two surfaces overlap without a hole.
                if (MapIslandOutline.RockWeight(center) > .75f && MapIslandOutline.PavingDistance(center) > -.4f) continue;
                if (MapIslandOutline.CoastDistance(p + new Vector3(step * .5f, 0, step * .5f)) > 6) continue;
                triangles.AddRange(new[] { i, i + columns, i + columns + 1, i, i + columns + 1, i + 1 });
            }
            string path = Folder + "/RaisedGroundSurface.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); } else mesh.Clear();
            mesh.name = "RaisedGroundSurface"; mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices; mesh.uv = uv; mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
            string materialPath = Folder + "/RaisedSand.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var sand = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Modern Villa/Materials/terrain/Terrrain_SandLayer.terrainlayer");
                material.SetTexture("_BaseMap", sand.diffuseTexture);
                material.SetFloat("_Smoothness", .03f);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var go = new GameObject(name); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            // The original heightfield remains the collision surface; don't draw it twice.
            terrain.drawHeightmap = false;
        }

        static void BuildRocks(UnityEngine.SceneManagement.Scene scene, Terrain terrain)
        {
            MapCliffCorrection.BuildRockWall(scene);
        }

        static void Validate(UnityEngine.SceneManagement.Scene scene, Terrain terrain, TerrainData baseline)
        {
            var p = new Vector3(0, 0, 60);
            float raised = terrain.SampleHeight(p) + terrain.transform.position.y;
            var local = p - terrain.transform.position;
            float original = baseline.GetInterpolatedHeight(local.x / baseline.size.x, local.z / baseline.size.z) + terrain.transform.position.y;
            if (Mathf.Abs(raised - original - PlateauHeight) > .1f) throw new InvalidOperationException("Plateau height verification failed.");
            var ocean = scene.GetRootGameObjects().Single(g => g.name == "Island Ocean");
            if (Mathf.Abs(ocean.transform.position.y + .65f) > .001f) throw new InvalidOperationException("Ocean height changed.");
            string report = $"OK: plateau lift={raised - original:F3}m; sea level={ocean.transform.position.y:F2}m; buildings, paving, colliders and saved world positions shifted; beach slopes and rock belt saved.\n";
            foreach (var sample in new[] { new Vector3(10,0,-32), new Vector3(18,0,-32), new Vector3(26,0,-32), new Vector3(45,0,45) })
            {
                var uv = sample - terrain.transform.position;
                float y = terrain.terrainData.GetInterpolatedHeight(uv.x / terrain.terrainData.size.x, uv.z / terrain.terrainData.size.z) + terrain.transform.position.y;
                report += $"Beach {sample}: tileDistance={MapIslandOutline.TileDistance(sample):F2}; width={MapIslandOutline.BeachWidth(sample):F2}; y={y:F3}; rise={Rise(sample):F3}\n";
            }
            File.WriteAllText("Docs/MapRaisedIsland/result.txt", report);
        }

        internal static void Preview()
        {
            var go = new GameObject("Raised island preview") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>(); camera.fieldOfView = 48; camera.farClipPlane = 1800;
            var target = new RenderTexture(1440, 1000, 24); var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                void Capture(Vector3 position, Vector3 look, string path)
                {
                    go.transform.position = position; go.transform.LookAt(look); camera.Render(); RenderTexture.active = target;
                    var image = new Texture2D(1440, 1000, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, 1440, 1000), 0, 0); image.Apply(); File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
                }
                Capture(new Vector3(105, 95, -135), new Vector3(0, 2, 25), "Docs/MapRaisedIsland/overview.png");
                Capture(new Vector3(48, 16, -43), new Vector3(-5, 2, -12), "Docs/MapRaisedIsland/beach.png");
                Capture(new Vector3(-72, 22, 76), new Vector3(-20, 2, 65), "Docs/MapRaisedIsland/rocks.png");
            }
            finally { camera.targetTexture = null; RenderTexture.active = previous; Object.DestroyImmediate(target); Object.DestroyImmediate(go); }
        }
    }
}
