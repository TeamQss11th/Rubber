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
    [InitializeOnLoad]
    public static class MapBeachSetup
    {
        const string ScenePath = "Assets/_Project/Scenes/Test/map.unity";
        const string Folder = "Assets/_Project/Art/MapIsland";
        static MapBeachSetup() { EditorApplication.update += Poll; }
        static void Poll()
        {
            const string request = "Library/MapBeach.request";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(request)) return;
            string command = File.ReadAllText(request).Trim();
            File.Delete(request);
            try
            {
                if (command == "apply") Apply();
                if (command == "preview") Preview();
                if (command == "match-west-cliff") MapSurfaceCleanup.MatchWestCliff();
                if (command == "consolidate-map") MapHierarchyCleanup.Run();
                if (command == "reference-coast-preview" || command == "block-28-13-preview" || command == "west-shelf-preview" || command == "west-block-preview" || command == "beach-junction-preview")
                {
                    AssetDatabase.Refresh();
                    var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    if (active.path != ScenePath || active.isDirty)
                        throw new InvalidOperationException("Coast preview requires the saved map scene.");
                    if (!GameObject.Find("West coastal rock outcrop")) EditorSceneManager.OpenScene(ScenePath);
                    var go = new GameObject("Coast review camera");
                    var camera = go.AddComponent<Camera>();
                    var target = new RenderTexture(1200, 800, 24);
                    var previous = RenderTexture.active;
                    try
                    {
                        go.transform.position = new Vector3(0, 160, -196);
                        go.transform.LookAt(new Vector3(0, 0, 10));
                        if (command == "block-28-13-preview")
                        {
                            go.transform.position = new Vector3(68, 16, 18);
                            go.transform.LookAt(new Vector3(59, 0.7f, 27));
                        }
                        if (command == "west-shelf-preview")
                        {
                            go.transform.position = new Vector3(-76, 18, -74);
                            go.transform.LookAt(new Vector3(-44, .4f, -55));
                        }
                        if (command == "west-block-preview" || command == "beach-junction-preview")
                        {
                            var focus = command == "west-block-preview" ? new Vector3(-51,1.4f,9) : new Vector3(-5,.55f,-83);
                            go.transform.position = focus + new Vector3(-8,9,-10);
                            go.transform.LookAt(focus);
                        }
                        camera.fieldOfView = 42;
                        camera.farClipPlane = 1200;
                        camera.targetTexture = target;
                        camera.Render();
                        RenderTexture.active = target;
                        var image = new Texture2D(1200, 800, TextureFormat.RGB24, false);
                        image.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0);
                        image.Apply();
                        Directory.CreateDirectory("Temp/reference-coast-layout");
                        File.WriteAllBytes(command == "west-block-preview" || command == "beach-junction-preview" ? "Temp/reference-coast-layout/"+command+".png" : command == "west-shelf-preview" ? "Temp/reference-coast-layout/west-shelf.png" : command == "block-28-13-preview" ? "Temp/reference-coast-layout/block-28-13.png" : "Temp/reference-coast-layout/unity.png", image.EncodeToPNG());
                        Object.DestroyImmediate(image);
                    }
                    finally
                    {
                        camera.targetTexture = null;
                        RenderTexture.active = previous;
                        Object.DestroyImmediate(target);
                        Object.DestroyImmediate(go);
                    }
                }
                if (command == "soften") MapShorelineFinish.Apply();
                if (command == "extend") MapNorthernExtension.Apply();
                if (command == "raise") MapRaisedIsland.Apply();
                if (command == "cliff") MapCliffCorrection.Apply();
                if (command == "sketch") MapSketchExact.Apply();
                if (command == "under-rocks") MapSketchExact.BuryStoneBand();
                if (command == "gentle-beach") MapIslandSoftening.Apply();
                if (command == "tile-edge") MapTileEdgeRefinement.Apply();
                if (command == "black-line") MapBlackLineFloor.Apply();
                if (command == "surface-cleanup") MapSurfaceCleanup.Apply();
                if (command == "beach-join") MapSurfaceCleanup.ExtendAndJoinBeach();
                if (command == "inspect-minus27-6") MapLocalSandRefine.Inspect();
                if (command == "refine-minus27-6") MapLocalSandRefine.RestoreAndApply();
                if (command == "smooth-minus27-6") MapLocalSandRefine.Apply();
                if (command == "smooth-30-19") MapBlockSandSmooth.Apply();
                if (command == "fill-30-19") MapBlockGapFill.Apply();
                if (command == "finalize-cliff-overlap") MapSquareTilesAndSand.FinalizeCliffOverlap();
                if (command == "coast-transitions") MapSquareTilesAndSand.CompleteTransitions();
                if (command == "square-tiles-sand") MapSquareTilesAndSand.Apply();
                if (command == "individual-tiles") MapIndividualTiles.Apply();
                if (command == "finish-cliffs") MapSurfaceCleanup.FinishStraightCliffs();
                if (command == "validate-join") MapSurfaceCleanup.ValidateJoin();
                if (command == "reduce-floor") MapSurfaceCleanup.ReduceFloorAndSoftenEnds();
            }
            catch (Exception e) { File.WriteAllText("Temp/map-beach-result.txt", e.ToString()); Debug.LogException(e); }
        }

        static float Distance(Vector3 p)
        {
            var q = new Vector2(Mathf.Abs(p.x) - 40, Mathf.Abs(p.z - 13.5f) - 36.5f);
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0);
        }

        [MenuItem("Rubber/Map/Add 15m beach and daylight")]
        public static void Apply()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath || Application.isPlaying || Lightmapping.isRunning)
                throw new InvalidOperationException("Open map in Edit Mode with no bake running.");
            // Preserve the current scene, including any edits made since the ocean pass.
            Directory.CreateDirectory("Temp/MapBeachBackup");
            EditorSceneManager.SaveScene(scene, "Temp/MapBeachBackup/map.unity", true);
            var terrain = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>(true))
                .Single(t => t.name == "Terrain" && AssetDatabase.GetAssetPath(t.terrainData) == Folder + "/IslandTerrain.asset");
            var data = terrain.terrainData;
            foreach (var duplicate in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>(true)))
                if (duplicate != terrain && duplicate.terrainData == data && Vector3.Distance(duplicate.transform.position, terrain.transform.position) < .001f)
                    duplicate.gameObject.SetActive(false);
            if (AssetDatabase.GetAssetPath(data) != Folder + "/IslandTerrain.asset")
                throw new InvalidOperationException("Map must use its own IslandTerrain asset.");
            var origin = terrain.transform.position;
            int n = data.heightmapResolution;
            var heights = data.GetHeights(0, 0, n, n);
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                var p = origin + new Vector3(x / (float)(n-1) * data.size.x, 0, z / (float)(n-1) * data.size.z);
                float d = Distance(p);
                if (d <= 0) continue;
                // Sea level is -0.65m. The gently sloping beach meets it at 15m.
                float y = d <= 18 ? Mathf.Lerp(.025f, -1.325f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12, 18, d)))
                    : Mathf.Lerp(-1.325f, -4, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18, 24, d)));
                heights[z,x] = (y-origin.y)/data.size.y;
            }
            data.SetHeights(0, 0, heights);
            int sand = Array.FindIndex(data.terrainLayers, t => t && t.name.IndexOf("sand", StringComparison.OrdinalIgnoreCase) >= 0);
            if (sand < 0) throw new InvalidOperationException("Sand terrain layer missing.");
            int a = data.alphamapResolution;
            var alpha = data.GetAlphamaps(0, 0, a, a);
            for (int z = 0; z < a; z++)
            for (int x = 0; x < a; x++)
            {
                var p = origin + new Vector3((x+.5f)/a*data.size.x, 0, (z+.5f)/a*data.size.z);
                if (Distance(p) <= 0) continue;
                for (int layer = 0; layer < data.alphamapLayers; layer++) alpha[z,x,layer] = layer == sand ? 1 : 0;
            }
            data.SetAlphamaps(0, 0, alpha);
            int removed = 0;
            var borders = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name.StartsWith("Wall2x2", StringComparison.OrdinalIgnoreCase) || t.name.StartsWith("GlasRailing2m", StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach (var t in borders)
            {
                if (!t) continue;
                var rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var p = b.center;
                bool edge = (Mathf.Abs(Mathf.Abs(p.x)-40) < 1 && p.z >= -24 && p.z <= 51)
                    || (Mathf.Abs(p.z-50) < 1 && Mathf.Abs(p.x) <= 41)
                    || (Mathf.Abs(p.z+23) < 1 && Mathf.Abs(p.x) <= 41);
                if (!edge) continue;
                Object.DestroyImmediate(t.gameObject);
                removed++;
            }
            string skyPath = Folder + "/DaySky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (!sky) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
            sky.SetColor("_SkyTint", new Color(.44f, .62f, .85f));
            sky.SetColor("_GroundColor", new Color(.56f, .64f, .7f));
            sky.SetFloat("_AtmosphereThickness", .85f);
            sky.SetFloat("_Exposure", 1.2f);
            sky.SetFloat("_SunSize", .035f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.65f,.76f,.9f);
            RenderSettings.ambientEquatorColor = new Color(.55f,.61f,.66f);
            RenderSettings.ambientGroundColor = new Color(.37f,.34f,.28f);
            RenderSettings.ambientIntensity = 1;
            RenderSettings.reflectionIntensity = .8f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.64f,.8f,.9f);
            RenderSettings.fogDensity = .0012f;
            var sunObject = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Island Day Sun");
            if (!sunObject) sunObject = new GameObject("Island Day Sun");
            var sun = sunObject.GetComponent<Light>();
            if (!sun) sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1,.95f,.84f);
            sun.intensity = 1.8f;
            sun.shadows = LightShadows.Soft;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sun.transform.rotation = Quaternion.Euler(52,-35,0);
            RenderSettings.sun = sun;
            EditorUtility.SetDirty(data);
            EditorUtility.SetDirty(sky);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            DynamicGI.UpdateEnvironment();
            File.WriteAllText("Temp/map-beach-result.txt", $"OK: removed {removed} boundary wall/railing objects; 15m beach; daylight saved.");
            Preview();
        }

        internal static void Preview()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var go = new GameObject("Beach preview camera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>();
            go.transform.position = new Vector3(0,180,25);
            go.transform.rotation = Quaternion.Euler(90,0,0);
            camera.orthographic = true;
            camera.orthographicSize = 100;
            camera.farClipPlane = 1800;
            camera.fieldOfView = 48;
            var target = new RenderTexture(1440,1000,24);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(1440,1000,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,1440,1000),0,0);
                image.Apply();
                File.WriteAllBytes("Temp/map-beach-preview.png",image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(go);
            }
        }
    }
}
