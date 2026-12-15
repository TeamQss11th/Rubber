using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class FinduckMapBuilder : EditorWindow
{
    const string Profile = "Assets/_Project/Editor/Right Plaza.asset";
    const string Label = "FinduckMapBuilderWorkingCopy";
    FinduckPlazaSettings settings;
    bool preview;
    string report;
    readonly List<Bounds> boxes = new List<Bounds>();
    Scene Scene => SceneManager.GetActiveScene();
    FinduckGeneratedArea Owner => Scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FinduckGeneratedArea>(true)).SingleOrDefault();
    bool Working => !Application.isPlaying && SceneManager.sceneCount==1 && AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(Scene.path)).Contains(Label);
    [MenuItem("Tools/Finduck/Map Builder")]
    static void Open() => GetWindow<FinduckMapBuilder>("Finduck Map Builder");
    void OnEnable(){ SceneView.duringSceneGui+=Draw; settings=AssetDatabase.LoadAssetAtPath<FinduckPlazaSettings>(Profile); }
    void OnDisable(){ SceneView.duringSceneGui-=Draw; }
    void OnGUI()
    {
        if(!settings && GUILayout.Button("Create plaza settings")) settings=Defaults();
        settings=(FinduckPlazaSettings)EditorGUILayout.ObjectField("Settings",settings,typeof(FinduckPlazaSettings),false);
        if(!settings)return;
        EditorGUILayout.EnumPopup("Select Area",settings.area);
        if(GUILayout.Button("Edit area in Inspector"))Selection.activeObject=settings;
        if(GUILayout.Button("Analyze Scene")) Analyze();
        if(GUILayout.Button("Duplicate working scene")) Run(Duplicate);
        if(GUILayout.Button("Preview")) Run(()=>{Plan();preview=true;SceneView.RepaintAll();});
        using(new EditorGUI.DisabledScope(string.IsNullOrEmpty(Scene.path)||!Working)){
            if(GUILayout.Button("Blockout")) Run(()=>Build(true,true));
            if(GUILayout.Button("Generate")) Run(()=>Build(false,false));
            if(GUILayout.Button("Regenerate")) Run(()=>Build(false,true));
            if(GUILayout.Button("Clear Generated")) Run(()=>Clear());
        }
        if(GUILayout.Button("Validate")) Run(Validate);
        foreach(string view in new[]{"Top down","Area oblique","Player eye"})
            if(GUILayout.Button("Screenshot - "+view))Run(()=>Capture(view));
        EditorGUILayout.HelpBox(report??"Duplicate the saved map to enable editing.",MessageType.Info);
    }
    void Run(Action action){try{action();}catch(Exception ex){report=ex.Message;Debug.LogException(ex);}Repaint();}
    static FinduckPlazaSettings Defaults()
    {
        var existing=AssetDatabase.LoadAssetAtPath<FinduckPlazaSettings>(Profile);
        if(existing)return existing;
        var s=CreateInstance<FinduckPlazaSettings>();
        void Add(string path,PlazaStage stage,float x,float z,float yaw){
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/"+path+".prefab");
            if(!prefab)throw new FileNotFoundException(path);
            s.placements.Add(new FinduckPlazaSettings.Placement{prefab=prefab,stage=stage,position=new Vector2(x,z),yaw=yaw,
                yawRange=stage==PlazaStage.Plant?new Vector2(-8,8):Vector2.zero});
        }
        Add("Plants/PalmB",PlazaStage.Landmark,45,54,90);
        Add("Props/GrandSunshade",PlazaStage.Facility,46,43,11);
        Add("furniture/BenchStraight",PlazaStage.Facility,33,48,210);
        Add("furniture/CouchTableD",PlazaStage.Prop,42,42,17);
        Add("furniture/GardenChair",PlazaStage.Prop,41,38,48);
        Add("furniture/GardenChair",PlazaStage.Prop,42,44,205);
        Add("Plants/Shrub",PlazaStage.Plant,32,51,66);
        Add("Plants/PlantC",PlazaStage.Plant,34,50.7f,86);
        Add("Plants/FlowerD",PlazaStage.Detail,32,46,20);
        Add("Plants/VasePalmSmall",PlazaStage.Plant,47,47,68);
        AssetDatabase.CreateAsset(s,Profile);return s;
    }
    void Duplicate(){
        if(Scene.isDirty||string.IsNullOrEmpty(Scene.path)||Application.isPlaying||SceneManager.sceneCount!=1)
            throw new InvalidOperationException("Open one saved scene in Edit Mode first.");
        var path=AssetDatabase.GenerateUniqueAssetPath(Path.Combine(Path.GetDirectoryName(Scene.path),"Finduck Plaza Work.unity").Replace('\\','/'));
        if(!AssetDatabase.CopyAsset(Scene.path,path))throw new IOException(path);
        AssetDatabase.SetLabels(AssetDatabase.LoadMainAssetAtPath(path),new[]{Label});
        EditorSceneManager.OpenScene(path);boxes.Clear();report=path;
    }
    IEnumerable<T> Components<T>() where T:Component => Scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>());
    void Analyze(){
        var groups=Components<MeshRenderer>().Where(r=>r.enabled).GroupBy(r=>r.transform.root.name);
        report=Scene.name+" | Unity "+Application.unityVersion+"\n"+string.Join("\n",groups.Where(g=>new[]{"Individual floor tiles","BuildingD","PoolLevel","Unified island ground"}.Contains(g.Key)).Select(g=>g.Key+" "+g.Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;})))+
            "\nTerrain: "+string.Join(", ",Components<Terrain>().Select(t=>t.terrainData.size.ToString()))+"\nPlayer capsules: "+string.Join(", ",Components<CapsuleCollider>().Where(c=>c.GetComponent<Rigidbody>()).Select(c=>c.height+"/"+c.radius).Distinct())+
            "\nAssigned prefabs: "+settings.placements.Count(p=>p.prefab);
    }
    static Rect Foot(Bounds b,float gap=0)=>Rect.MinMaxRect(b.min.x-gap,b.min.z-gap,b.max.x+gap,b.max.z+gap);
    static Bounds Measure(GameObject go){
        var rs=go.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
        if(rs.Length==0)throw new InvalidOperationException(go.name+" has no active renderer.");
        var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;
    }
    bool Ground(float x,float z,out float y){
        var hits=Physics.RaycastAll(new Vector3(x,100,z),Vector3.down,200,~0,QueryTriggerInteraction.Ignore);
        foreach(var h in hits.OrderBy(h=>h.distance))
            if(h.collider.gameObject.scene==Scene && h.collider.transform.root.name=="Individual floor tiles" && h.normal.y>.95f){y=h.point.y;return true;}
        y=0;return false;
    }
    List<(GameObject prefab,Vector3 position,Quaternion rotation,Vector3 scale,Bounds bounds)> Plan(){
        boxes.Clear();Physics.SyncTransforms();
        var result=new List<(GameObject,Vector3,Quaternion,Vector3,Bounds)>();
        var owner=Owner;
        var owned=owner?owner.instances.Where(o=>o).Select(o=>o.transform).ToArray():Array.Empty<Transform>();
        var obstacles=Components<MeshRenderer>().Where(r=>r.enabled && !new[]{"Individual floor tiles","Unified island ground","Sand filling removed tiles","Coast fill transitions","Windblown sand over paving","Sand around cliff foot","West coastal rock outcrop"}.Contains(r.transform.root.name) && !owned.Any(t=>r.transform.IsChildOf(t))).Select(r=>r.bounds).ToArray();
        var scratch=EditorSceneManager.NewPreviewScene();var rng=new System.Random(settings.seed);var rejected=new List<string>();
        try{
            foreach(var p in settings.placements.OrderBy(p=>p.stage)){
                if(!p.prefab){rejected.Add("Missing prefab");continue;}
                bool plant=p.stage==PlazaStage.Plant;
                if(plant && rng.NextDouble()>settings.plantDensity)continue;
                var temp=(GameObject)PrefabUtility.InstantiatePrefab(p.prefab,scratch);
                var t=temp.transform;
                t.rotation=Quaternion.Euler(0,p.yaw+(plant?Mathf.Lerp(p.yawRange.x,p.yawRange.y,(float)rng.NextDouble()):0),0);
                t.localScale*=Mathf.Lerp(p.scaleRange.x,p.scaleRange.y,plant?(float)rng.NextDouble():0);
                var b=Measure(temp);
                var x=p.position.x;var z=p.position.y;
                bool grounded=Ground(x,z,out var y);
                var delta=new Vector3(x-b.center.x,y-b.min.y,z-b.center.z);
                b.center+=delta;var f=Foot(b);var padded=Foot(b,settings.clearance);
                bool valid=grounded && settings.bounds.Contains(f.min) && settings.bounds.Contains(f.max) && !padded.Overlaps(settings.promenade)
                    && !settings.exclusions.Any(e=>e.Overlaps(padded)) && !boxes.Any(other=>Foot(other).Overlaps(padded))
                    && !obstacles.Any(o=>o.max.y>y+.12f && o.min.y<b.max.y && Foot(o).Overlaps(padded));
                foreach(var corner in new[]{f.min,f.max,new Vector2(f.xMin,f.yMax),new Vector2(f.xMax,f.yMin)})
                    valid &= Ground(corner.x,corner.y,out var cy) && Mathf.Abs(cy-y)<.12f;
                if(valid){boxes.Add(b);result.Add((p.prefab,t.position+delta,t.rotation,t.localScale,b));}
                else rejected.Add(p.prefab.name+" "+p.position);
            }
        }finally{EditorSceneManager.ClosePreviewScene(scratch);}
        report=$"Placeable {result.Count}. Skipped {rejected.Count}.\n"+string.Join("\n",rejected);
        return result;
    }
    void Validate(){
        var planned=Plan();
        var o=Owner;if(!o)return;
        var live=o.instances.Where(g=>g).Select(Measure).ToArray();
        int displaced=live.Count(b=>!planned.Any(p=>Vector3.Distance(p.bounds.center,b.center)<.08f && Vector3.Distance(p.bounds.size,b.size)<.12f));
        report+=$"\nPlaced {live.Length}, missing references {o.instances.Count-live.Length}, unexpected positions or sizes {displaced}.";
    }
    void Clear(){
        var o=Owner;if(!o)return;
        foreach(var g in o.instances.Where(g=>g).ToArray()){
            foreach(var child in g.GetComponentsInChildren<Transform>(true).Where(t=>t!=g.transform && (!PrefabUtility.GetCorrespondingObjectFromSource(t) || PrefabUtility.IsAddedGameObjectOverride(t.gameObject))).ToArray())
                if(child && (child.parent==g.transform || PrefabUtility.GetCorrespondingObjectFromSource(child.parent))) Undo.SetTransformParent(child,o.transform,"Keep manual addition");
            Undo.DestroyObjectImmediate(g);
        }
        if(o.transform.childCount==0)Undo.DestroyObjectImmediate(o.gameObject);
        else{Undo.RecordObject(o,"Clear records");o.instances.Clear();}
        boxes.Clear();
    }
    void Build(bool block,bool replace){
        var old=Owner;
        if(old && old.instances.Any(g=>g) && !replace && !old.blockout){report="Already generated. Use Regenerate to apply changes.";return;}
        var plan=Plan();if(plan.Count==0)return;
        Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
        try{
            Clear();var o=Owner;
            if(!o){var root=new GameObject("Finduck - Right Plaza");Undo.RegisterCreatedObjectUndo(root,"Create plaza");o=Undo.AddComponent<FinduckGeneratedArea>(root);}
            Undo.RecordObject(o,"Record plaza placements");o.blockout=block;
            foreach(var p in plan){
                var g=block?GameObject.CreatePrimitive(PrimitiveType.Cube):(GameObject)PrefabUtility.InstantiatePrefab(p.prefab,Scene);
                Undo.RegisterCreatedObjectUndo(g,"Place "+p.prefab.name);
                Undo.SetTransformParent(g.transform,o.transform,"Group placement");
                if(block){DestroyImmediate(g.GetComponent<Collider>());g.name="Block - "+p.prefab.name;g.transform.position=p.bounds.center;g.transform.localScale=p.bounds.size;}
                else{g.transform.SetPositionAndRotation(p.position,p.rotation);g.transform.localScale=p.scale;PrefabUtility.RecordPrefabInstancePropertyModifications(g.transform);}
                o.instances.Add(g);
            }
            EditorUtility.SetDirty(o);EditorSceneManager.MarkSceneDirty(Scene);Undo.CollapseUndoOperations(group);
        }catch{Undo.RevertAllDownToGroup(group);throw;}
    }
    void Draw(SceneView view){
        if(!preview||!settings)return;
        var r=settings.promenade;Ground(r.center.x,r.center.y,out var y);
        Handles.color=Color.cyan;Handles.DrawWireCube(new Vector3(r.center.x,y+.1f,r.center.y),new Vector3(r.width,.1f,r.height));
        Handles.color=Color.yellow;foreach(var b in boxes)Handles.DrawWireCube(b.center,b.size);
    }
    void Capture(string view){
        var path=EditorUtility.SaveFilePanel("Save "+view,"",view+".png","png");if(path.Length==0)return;
        CaptureTo(view,path);
    }
    void CaptureTo(string view,string path){
        var go=new GameObject("Finduck capture"){hideFlags=HideFlags.HideAndDontSave};var cam=go.AddComponent<Camera>();
        var rt=RenderTexture.GetTemporary(1280,800,24);var previous=RenderTexture.active;Texture2D image=null;
        try{
            var r=settings.bounds;var center=new Vector3(r.center.x,1.5f,r.center.y);
            if(view=="Top down"){
                var b=Components<MeshRenderer>().Where(m=>m.transform.root.name=="Individual floor tiles"||m.transform.root.name=="Unified island ground").Select(m=>m.bounds).Aggregate((a,v)=>{a.Encapsulate(v);return a;});
                go.transform.position=b.center+Vector3.up*150;go.transform.rotation=Quaternion.Euler(90,0,0);cam.orthographic=true;cam.orthographicSize=Mathf.Max(b.extents.z,b.extents.x/1.6f)*1.12f;
            }else{
                var p=settings.promenade.center;Ground(p.x,p.y,out var y);
                go.transform.position=view=="Player eye"?new Vector3(p.x,y+1.6f,p.y):center+new Vector3(-1,1,-1)*Mathf.Max(r.width,r.height);
                go.transform.LookAt(center);
            }
            cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
        }finally{cam.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);if(image)DestroyImmediate(image);DestroyImmediate(go);}
    }
}
