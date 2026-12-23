using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

internal static class FinduckBeachClub
{
    const string ScenePath = "Assets/_Project/Scenes/Main/GameplayScene.unity";
    const string UpgradeTitle = "Build beach bar and outdoor lounge";

    [MenuItem("Tools/Finduck/" + UpgradeTitle)]
    public static void Build()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.path!=ScenePath || Application.isPlaying)throw new System.InvalidOperationException("Open GameplayScene in Edit Mode");
        const string label="Finduck | Beach club draft";
        var root = scene.GetRootGameObjects().SingleOrDefault(o => o.name == label);
        bool addBeachSeating = !root;
        Physics.SyncTransforms();
        var deck=GameObject.Find("Villa terraces - limestone and timber").GetComponent<MeshCollider>();
        if(!deck.Raycast(new Ray(new Vector3(28,10,82),Vector3.down),out var h,15))throw new System.Exception("Missing deck");
        var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Modern Villa/Materials/mv_WoodA.mat");
        var ivory = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/VillaEstate/Warm limestone.mat");
        var trim = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/MapIsland/Espresso frame.mat");
        if (!wood || !ivory || !trim)
            throw new System.InvalidOperationException("Missing beach bar finishes.");

        // Keep the furniture within the level 12 m by 8 m overlook landing.
        foreach (float x in new[] { 22.8f, 28.35f, 29.4f, 33.3f })
        foreach (float z in new[] { 80.1f, 85.4f })
        {
            if (!deck.Raycast(new Ray(new Vector3(x, 10, z), Vector3.down), out var floor, 15)
                || Mathf.Abs(floor.point.y - h.point.y) > .06f)
                throw new System.InvalidOperationException($"The overlook deck does not support ({x}, {z}).");
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UpgradeTitle);

        if (!root)
        {
            root = new GameObject(label);
            Undo.RegisterCreatedObjectUndo(root, UpgradeTitle);
        }
        foreach (string name in new[] { "Lagoon Bar", "Beach Bar Pavilion", "Outdoor Lounge" })
        {
            var previous = root.transform.Find(name);
            if (previous)
                Undo.DestroyObjectImmediate(previous.gameObject);
        }
        Transform Group(string name,Vector3 at){
            var g=new GameObject(name).transform;
            g.SetParent(root.transform);
            g.position = at;
            Undo.RegisterCreatedObjectUndo(g.gameObject, UpgradeTitle);
            return g;
        }
        var bar = Group("Beach Bar Pavilion", new Vector3(25.65f, h.point.y, 83.05f));
        var lounge = Group("Outdoor Lounge", new Vector3(31.35f, h.point.y, 82.95f));
        void Block(Transform parent,string name,float x,float y,float z,float w,float height,float depth,Material material,bool solid=false,bool round=false){
            var obj=GameObject.CreatePrimitive(round?PrimitiveType.Cylinder:PrimitiveType.Cube);
            obj.name=name;obj.transform.SetParent(parent,false);
            obj.transform.localPosition=new Vector3(x,y,z);
            obj.transform.localScale=new Vector3(w,round?height*.5f:height,depth);
            obj.GetComponent<Renderer>().sharedMaterial=material;
            if(!solid)Object.DestroyImmediate(obj.GetComponent<Collider>());
        }
        void Prop(Transform parent,string path,float x,float y,float z,float yaw=0,float size=1){
            var src=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modern Villa/Prefabs/"+path+".prefab");
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(src,parent);
            obj.transform.rotation=Quaternion.Euler(0,yaw,0);
            obj.transform.localScale*=size;
            var bounds=obj.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
            obj.transform.position+=parent.position+new Vector3(x,y,z)-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        }
        foreach (float x in new[] { -2.55f, 2.55f })
        {
            foreach (float z in new[] { -1.8f, 1.85f })
                Block(bar, "Limestone pier", x, 1.46f, z, .27f, 2.92f, .34f, ivory, true);
            Block(bar, "Limestone side fascia", x, 2.92f, .025f, .28f, .36f, 4.22f, ivory);
        }
        foreach (float z in new[] { -1.98f, 2.03f })
            Block(bar, "Limestone fascia", 0, 2.92f, z, 5.52f, .36f, .22f, ivory);
        Block(bar, "Roof cap", 0, 3.085f, .025f, 5.52f, .11f, 4.22f, ivory);
        for (int i = -17; i <= 17; i++)
            Block(bar, "Timber ceiling slat", i * .14f, 2.88f, .025f, .074f, .095f, 3.83f, wood);

        Block(bar, "Counter base", 0, .505f, -.81f, 4.42f, 1.01f, .7f, wood, true);
        for (int i = -18; i <= 18; i++)
            Block(bar, "Counter timber rib", i * .118f, .53f, -1.17f, .068f, .91f, .049f, wood);
        Block(bar, "Limestone countertop", 0, 1.065f, -.85f, 4.62f, .13f, .98f, ivory, true);
        Block(bar, "Foot rail", 0, .22f, -1.32f, 4.1f, .045f, .05f, trim);

        Block(bar, "Back wall", 0, 1.4f, 1.98f, 4.82f, 2.8f, .16f, ivory, true);
        Block(bar, "Back cabinet", 0, .43f, 1.55f, 4.7f, .86f, .68f, wood, true);
        Block(bar, "Prep counter", 0, .91f, 1.55f, 4.78f, .1f, .76f, ivory);
        foreach (float x in new[] { -2.31f, -.77f, .77f, 2.31f })
            Block(bar, "Shelf divider", x, 1.84f, 1.72f, .085f, 1.74f, .42f, ivory);
        foreach (float y in new[] { 1.42f, 1.98f, 2.5f })
            Block(bar, "Timber shelf", 0, y, 1.69f, 4.7f, .065f, .46f, wood);

        foreach (float x in new[] { -1.65f, -.55f, .55f, 1.65f })
        {
            foreach (float dx in new[] { -.173f, .173f })
            foreach (float dz in new[] { -.16f, .16f })
                Block(bar, "Stool leg", x + dx, .35f, -1.95f + dz, .035f, .7f, .035f, trim);
            Block(bar, "Stool footrest", x, .255f, -2.11f, .36f, .035f, .035f, trim);
            Block(bar, "Stool seat", x, .73f, -1.95f, .45f, .08f, .43f, ivory, true);
            Block(bar, "Stool back", x, .95f, -2.145f, .43f, .37f, .067f, wood);
            Prop(bar, "Props/BottleA", x, 1.458f, 1.64f, 23 * x);
        }
        foreach (float x in new[] { -1.32f, 1.32f })
        {
            Block(bar, "Pendant cord", x, 2.64f, -.82f, .022f, .47f, .022f, trim);
            Prop(bar, "lighting/RoofLamp", x, 2.18f, -.82f, 0, .72f);
        }
        Prop(bar, "Props/JugA", -1.9f, 1.13f, -.91f);
        Prop(bar, "Props/Bowl", 1.7f, 1.13f, -.86f);
        Prop(bar, "Props/Glas", .65f, 1.13f, -.86f);
        Prop(bar, "Props/Lantern", -1.9f, 1.458f, 1.65f, 15, .6f);

        Prop(lounge, "furniture/CouchPoolStraight", 0, 0, 1.33f, 180, 1.12f);
        Prop(lounge, "furniture/GardenChair", 1.08f, 0, -.53f, -32, .85f);
        Prop(lounge, "furniture/GardenChair", -1.08f, 0, -.53f, 32, .85f);
        Prop(lounge, "furniture/CouchTableD", 0, 0, .18f, 0, .84f);
        Prop(lounge, "Plants/VasePalmLarge", 1.52f, 0, 2.03f, 25, .94f);
        Prop(lounge, "Plants/VasePalmSmall", -1.55f, 0, 1.95f, -40, 1.05f);
        float Sand(float x,float z){
            var hit=Physics.RaycastAll(new Vector3(x,9,z),Vector3.down,10).Where(a=>a.collider.name.StartsWith("Island terrain")||a.collider.name=="Unified island ground"||a.collider.name=="Coast fill transitions"||a.collider.name=="Sand filling removed tiles").OrderBy(a=>a.distance).First();
            return hit.point.y;
        }
        void Pair(string name,float x,float z,float yaw){
            var g=Group(name,new Vector3(x,Sand(x,z),z));
            void Place(string asset,float dx,float dz,float size){
                var p=Quaternion.Euler(0,yaw,0)*new Vector3(dx,0,dz);
                Prop(g,asset,p.x,Sand(x+p.x,z+p.z)-g.position.y-.02f,p.z,yaw,size);
            }
            Place("Props/Sunshade",0,-.75f,.9f);
            Place("furniture/Lounger",-1,0,1);
            Place("furniture/Lounger",1,0,1);
        }
        if (addBeachSeating)
        {
            Pair("West cove", 39, -31, 112);
            Pair("Boardwalk west", 49, -5, 98);
            Pair("Swim beach", 55, 14, 79);
            Pair("East bay", 59, 26, 105);
        }
        Physics.SyncTransforms();
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = bar.gameObject;
        if (SceneView.lastActiveSceneView is { } view)
            view.LookAt(new Vector3(28.4f, h.point.y + 1.18f, 82.75f), Quaternion.Euler(14, -13, 0), 8.3f);
        Debug.Log("Beach bar and outdoor lounge built on the overlook deck.");
    }
}
