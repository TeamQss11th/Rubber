using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class FinduckEnvironmentWindow : EditorWindow
{
    FinduckEnvironmentPlan plan;
    EnvironmentZone zone;
    EnvironmentPhase phase;
    GameObject prefab;
    float rotation;
    float scale = 1;
    string report = "";
    bool picking;
    const string RootName = "GeneratedEnvironment";
    [MenuItem("Tools/Finduck/Environment Placement")]
    static void Open() => GetWindow<FinduckEnvironmentWindow>("Finduck Environment");

    void OnEnable() => SceneView.duringSceneGui += SceneGUI;
    void OnDisable() => SceneView.duringSceneGui -= SceneGUI;
    void OnGUI()
    {
        EditorGUILayout.HelpBox("작업 씬에서 구역과 단계를 선택하고 Scene 뷰의 지면을 Shift+클릭해 배치 계획을 작성하세요. 생성 전 프로젝트를 저장하세요.", MessageType.Info);
        plan = (FinduckEnvironmentPlan)EditorGUILayout.ObjectField("Plan", plan, typeof(FinduckEnvironmentPlan), false);
        if (GUILayout.Button("Create plan asset"))
        {
            var path = EditorUtility.SaveFilePanelInProject("Environment plan", "Environment Plan", "asset", "저장할 위치");
            if (!string.IsNullOrEmpty(path)) { plan = CreateInstance<FinduckEnvironmentPlan>(); AssetDatabase.CreateAsset(plan, path); }
        }
        zone = (EnvironmentZone)EditorGUILayout.EnumPopup("Zone", zone);
        phase = (EnvironmentPhase)EditorGUILayout.EnumPopup("Phase", phase);
        prefab = (GameObject)EditorGUILayout.ObjectField("Prefab", prefab, typeof(GameObject), false);
        rotation = EditorGUILayout.FloatField("Rotation", rotation);
        scale = Mathf.Max(.1f, EditorGUILayout.FloatField("Scale", scale));
        picking = EditorGUILayout.Toggle("Shift-click to plan", picking);
        if (GUILayout.Button("Analyze environment assets")) Analyze();
        if (GUILayout.Button("Generate selected zone and phase")) Generate();
        if (GUILayout.Button("Clear selected zone and phase")) Clear();
        if (GUILayout.Button("Validate selected zone and phase")) Validate();
        EditorGUILayout.HelpBox(report, MessageType.None);
    }
    void SceneGUI(SceneView view)
    {
        if (!plan || !picking || !prefab || !PrefabUtility.IsPartOfPrefabAsset(prefab)) return;
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 0 || !e.shift) return;
        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        var hits = Physics.RaycastAll(ray, 1000).OrderBy(h => h.distance);
        foreach (var hit in hits)
        {
            if (!hit.collider.gameObject.scene.IsValid() || hit.collider.isTrigger) continue;
            Undo.RecordObject(plan, "Add environment placement");
            plan.placements.Add(new FinduckEnvironmentPlan.Placement { zone = zone, phase = phase, prefab = prefab, position = hit.point, rotation = rotation, scale = scale });
            EditorUtility.SetDirty(plan);
            e.Use(); Repaint(); break;
        }
    }
    Transform FindRoot()
    {
        var roots = SceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name == RootName).ToArray();
        return roots.Length == 1 ? roots[0].transform : null;
    }
    Transform Group(bool create)
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || Application.isPlaying) throw new InvalidOperationException("열려 있는 작업 씬의 편집 모드에서 실행하세요.");
        var roots = scene.GetRootGameObjects().Where(g => g.name == RootName).ToArray();
        if (roots.Length > 1) throw new InvalidOperationException("GeneratedEnvironment 루트가 중복됩니다.");
        var root = roots.Length == 1 ? roots[0].transform : null;
        if (!root && create) { var g = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(g, "Create environment"); root = g.transform; }
        if (!root) return null;
        foreach (string name in new[] { zone.ToString(), phase.ToString() })
        {
            var found = root.Find(name);
            if (!found && create) { var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Create environment group"); Undo.SetTransformParent(g.transform, root, "Group environment"); found = g.transform; }
            if (!found) return null;
            root = found;
        }
        return root;
    }
    static Bounds BoundsOf(GameObject obj)
    {
        var renderers = obj.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        if (renderers.Length == 0) throw new InvalidOperationException("Renderer가 없습니다.");
        var bounds = renderers[0].bounds;
        foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
        return bounds;
    }
    void Generate()
    {
        if (!plan) { report = "Plan을 선택하세요."; return; }
        if (Group(false)) { report = "이미 생성된 단계입니다. 기존 단계를 확인하고 제거한 뒤 다시 생성하세요."; return; }
        int added = 0, skipped = 0;
        foreach (var item in plan.placements.Where(p => p.zone == zone && p.phase == phase))
        {
            if (!item.prefab || !PrefabUtility.IsPartOfPrefabAsset(item.prefab)) { skipped++; continue; }
            var layout = Rubber.EditorTools.FinduckTerrainSettings.Load();
            var point = new Vector2(item.position.x,item.position.z);
            bool nearWalk = layout.routes.Where(r => r.enabled).Any(r =>
                Rubber.EditorTools.FinduckTerrainBase.Curve(r.points).Any(p => Vector2.Distance(p,point) < r.width * .5f + item.clearance + 1f));
            if (nearWalk) { skipped++; continue; }
            var hits = Physics.RaycastAll(item.position + Vector3.up * 5, Vector3.down, 10).OrderBy(h => h.distance);
            var ground = hits.FirstOrDefault(h => h.collider && !h.collider.isTrigger && h.collider.gameObject.scene == SceneManager.GetActiveScene() && (!FindRoot() || !h.collider.transform.IsChildOf(FindRoot())));
            if (!ground.collider || Mathf.Abs(ground.point.y - item.position.y) > 1 || Vector3.Angle(ground.normal, Vector3.up) > 25) { skipped++; continue; }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(item.prefab, SceneManager.GetActiveScene());
            Undo.RegisterCreatedObjectUndo(instance, "Place environment");
            instance.transform.SetPositionAndRotation(ground.point, Quaternion.Euler(0, item.rotation, 0));
            instance.transform.localScale *= item.scale;
            try
            {
                var b = BoundsOf(instance);
                instance.transform.position += Vector3.up * (ground.point.y - b.min.y);
                b = BoundsOf(instance);
                var center = b.center; center.y = b.min.y + .3f;
                var extent = new Vector3(Mathf.Max(.05f,b.extents.x+item.clearance), .25f, Mathf.Max(.05f,b.extents.z+item.clearance));
                bool blocked = Physics.OverlapBox(center, extent, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => !c.transform.IsChildOf(instance.transform) && c != ground.collider && c.gameObject.scene == SceneManager.GetActiveScene());
                if (blocked) { Undo.DestroyObjectImmediate(instance); skipped++; continue; }
                Undo.SetTransformParent(instance.transform, Group(true), "Organize environment"); added++;
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); Undo.DestroyObjectImmediate(instance); skipped++; }
        }
        report = $"생성 {added}, 안전 검사로 제외 {skipped}. 씬은 자동 저장되지 않습니다.";
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }
    void Clear()
    {
        var group = Group(false);
        if (!group) { report = "생성된 단계가 없습니다."; return; }
        Undo.DestroyObjectImmediate(group.gameObject);
        report = "선택한 생성 단계만 제거했습니다.";
    }
    void Validate()
    {
        var group = Group(false);
        if (!group) { report = "생성된 단계가 없습니다."; return; }
        var result = new StringBuilder();
        foreach (Transform child in group)
        {
            try
            {
                var b = BoundsOf(child.gameObject);
                var hits = Physics.RaycastAll(new Vector3(b.center.x,b.min.y+.2f,b.center.z), Vector3.down, 1)
                    .Where(h => !h.collider.transform.IsChildOf(child) && !h.collider.isTrigger).ToArray();
                if (hits.Length == 0) result.AppendLine(child.name + " 지면을 확인하세요.");
            }
            catch (Exception ex) { result.AppendLine(child.name + " " + ex.Message); }
        }
        report = result.Length == 0 ? "중심점 지면 검사 통과. 시각 및 이동 검사가 필요합니다." : result.ToString();
    }
    void Analyze()
    {
        var lines = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset) continue;
            var renderers = asset.GetComponentsInChildren<Renderer>(true);
            var meshes = asset.GetComponentsInChildren<MeshFilter>(true).Select(m => m.sharedMesh ? m.sharedMesh.name : "").Where(n => n.Length > 0);
            var materials = renderers.SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).Distinct();
            lines.Add(path + " | meshes=" + string.Join(",", meshes) + " | materials=" + string.Join(",", materials) + " | renderers=" + renderers.Length);
        }
        System.IO.Directory.CreateDirectory("Library/Finduck");
        System.IO.File.WriteAllLines("Library/Finduck/EnvironmentAssets.txt", lines);
        report = $"프리팹 {lines.Count}개 분석 결과를 Library/Finduck/EnvironmentAssets.txt에 저장했습니다. 크기와 피벗은 씬 미리보기에서 확인하세요.";
    }
}
public static class FinduckEnvironmentBuild
{
    const string Source = "Assets/_Project/Scenes/Test/Finduck Terrain Base.unity";
    const string Output = "Assets/_Project/Scenes/Test/Finduck Environment Review.unity";
    const string PlanPath = "Assets/_Project/Editor/Finduck Environment Plan.asset";
    [MenuItem("Tools/Finduck/Create environment review scene")]
    public static void Build()
    {
        if (File.Exists(Output) || File.Exists(PlanPath))
            throw new InvalidOperationException("Review scene or plan already exists. Preserve it and choose a new path before building.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != Source || Application.isPlaying)
            throw new InvalidOperationException("Open Finduck Terrain Base in edit mode before creating the review.");
        if (!EditorSceneManager.SaveScene(scene, Output, true)) throw new InvalidOperationException("Scene copy failed");
        scene = EditorSceneManager.OpenScene(Output, OpenSceneMode.Single);
        var plan = ScriptableObject.CreateInstance<FinduckEnvironmentPlan>();
        AssetDatabase.CreateAsset(plan, PlanPath);
        var ground = scene.GetRootGameObjects().First(g => g.name == "Island terrain - lawns, rock and promenade").GetComponent<MeshCollider>();
        var lines = new System.Collections.Generic.List<string>();
        void Add(EnvironmentZone z, EnvironmentPhase phase, string asset, float x, float y, float turn, float size = 1)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(asset);
            if (!prefab) { lines.Add("Missing: " + asset); return; }
            if (!ground.Raycast(new Ray(new Vector3(x,30,y),Vector3.down),out var hit,40))
            { lines.Add("No ground: " + z + " " + x + "," + y); return; }
            plan.placements.Add(new FinduckEnvironmentPlan.Placement {
                zone=z,phase=phase,prefab=prefab,position=hit.point,rotation=turn,scale=size,clearance=.5f });
        }
        const string plant="Assets/Modern Villa/Prefabs/Plants/";
        const string furniture="Assets/Modern Villa/Prefabs/furniture/";
        Add(EnvironmentZone.DuckMonument,EnvironmentPhase.Furniture,furniture+"BenchStraight.prefab",-36,-55,200);
        Add(EnvironmentZone.DuckMonument,EnvironmentPhase.Decoration,plant+"PottedPlantA.prefab",-38,-48,0);
        Add(EnvironmentZone.NorthGarden,EnvironmentPhase.Furniture,furniture+"BenchStraight.prefab",-22,66,25);
        Add(EnvironmentZone.EastGarden,EnvironmentPhase.Furniture,furniture+"BenchStraight.prefab",30,69,70);
        Add(EnvironmentZone.PicnicGarden,EnvironmentPhase.Furniture,furniture+"BenchStraight.prefab",-25,-14,50);
        Add(EnvironmentZone.PicnicGarden,EnvironmentPhase.Furniture,furniture+"SideTable Variant.prefab",-23,-12,50);
        Add(EnvironmentZone.Resort,EnvironmentPhase.Decoration,plant+"PottedPlantB.prefab",-13,3,0);
        Add(EnvironmentZone.Resort,EnvironmentPhase.Decoration,plant+"PottedPlantB.prefab",-13,25,180);
        Add(EnvironmentZone.OceanTerrace,EnvironmentPhase.Furniture,furniture+"GardenChair.prefab",28,80,180);
        Add(EnvironmentZone.OceanTerrace,EnvironmentPhase.Furniture,furniture+"SideTable Variant.prefab",30,80,0);
        Add(EnvironmentZone.Beach,EnvironmentPhase.Furniture,furniture+"Lounger.prefab",54,5,110);
        Add(EnvironmentZone.Beach,EnvironmentPhase.Furniture,furniture+"Lounger.prefab",56,7,105);
        Add(EnvironmentZone.Beach,EnvironmentPhase.Furniture,furniture+"SideTable Variant.prefab",55,6,0);
        Add(EnvironmentZone.Beach,EnvironmentPhase.Furniture,furniture+"Lounger.prefab",59,35,95);
        Add(EnvironmentZone.Beach,EnvironmentPhase.Furniture,furniture+"Lounger.prefab",61,37,95);
        EditorUtility.SetDirty(plan);
        var window=ScriptableObject.CreateInstance<FinduckEnvironmentWindow>();
        var type=typeof(FinduckEnvironmentWindow);
        void Field(string n,object value)=>type.GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(window,value);
        Field("plan",plan);
        foreach(EnvironmentZone z in Enum.GetValues(typeof(EnvironmentZone)))
        foreach(EnvironmentPhase p in Enum.GetValues(typeof(EnvironmentPhase)))
        {
            Field("zone",z); Field("phase",p);
            type.GetMethod("Generate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(window,null);
            lines.Add(z+" / "+p+" "+type.GetField("report",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window));
        }
        UnityEngine.Object.DestroyImmediate(window);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Review scene save failed");
        Directory.CreateDirectory("Library/Finduck");
        File.WriteAllLines("Library/Finduck/EnvironmentBuild.txt",lines);
        Debug.Log("Finduck environment review created");
    }
}

