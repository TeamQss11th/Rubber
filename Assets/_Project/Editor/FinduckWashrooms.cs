using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class FinduckWashrooms
{
    static void EncloseBeachShower(Transform site, Material stone, Material wood, Material light)
    {
        if (site.Find("Single shower cabin")) return;
        var cabin = new GameObject("Single shower cabin").transform;
        cabin.SetParent(site,false);
        Undo.RegisterCreatedObjectUndo(cabin.gameObject,"Enclose beach shower");
        void Panel(string name, Vector3 position, Vector3 size, Material finish, bool solid = true)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(cabin,false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = finish;
            if (!solid) Object.DestroyImmediate(part.GetComponent<Collider>());
        }
        var back = site.Find("Rinse wall");
        Undo.RecordObject(back,"Extend shower wall to ceiling");
        back.localPosition = new Vector3(-.095f,1.32f,.91f);
        back.localScale = new Vector3(3.15f,2.64f,.18f);
        var baseSlab = site.Find("Stone plinth");
        Undo.RecordObject(baseSlab,"Support cabin walls");
        baseSlab.localPosition = new Vector3(-.09f,-.15f,0);
        baseSlab.localScale = new Vector3(3.28f,.23f,2.28f);
        foreach (float x in new[]{-1.60f,.33f})
            Panel("Limestone partition",new Vector3(x,1.265f,-.12f),new Vector3(.14f,2.61f,1.88f),stone);
        Panel("Roof",new Vector3(-.095f,2.74f,-.04f),new Vector3(3.52f,.22f,2.55f),stone);
        Panel("Teak soffit",new Vector3(-.095f,2.60f,-.04f),new Vector3(3.34f,.07f,2.39f),wood,false);
        foreach(float x in new[]{-.62f,.92f})
            Panel("Ceiling light",new Vector3(x,2.55f,-.35f),new Vector3(.24f,.032f,.12f),light,false);
        for(int i=0;i<11;i++)
            Panel("Teak side fin",new Vector3(-1.69f,1.28f,-.94f+i*.165f),new Vector3(.055f,2.55f,.088f),wood,false);
    }
    [MenuItem("Tools/Finduck/Add pool changing rooms and beach rinse")]
    static void Build()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/_Project/Scenes/Main/GameplayScene.unity" || Application.isPlaying) return;
        const string title = "Pool showers and changing rooms";
        const string beach = "Beach rinse and foot wash";
        if (GameObject.Find(title) || GameObject.Find(beach)) return;

        Material Finish(string path) => AssetDatabase.LoadAssetAtPath<Material>("Assets/" + path + ".mat");
        var stone = Finish("_Project/Art/Materials/VillaEstate/Warm limestone");
        var wood = Finish("Modern Villa/Materials/mv_WoodA");
        var dark = Finish("Modern Villa/Materials/mv_dark_metal");
        var blue = Finish("_Project/Art/MapIsland/Lagoon canvas");
        var light = Finish("Modern Villa/Materials/mv_Emitting White Light");
        if (!stone || !wood || !dark || !blue || !light) throw new System.Exception("Missing washroom finish");

        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Transform Site(string name, Vector3 position, float yaw)
        {
            var site = new GameObject(name).transform;
            site.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            Undo.RegisterCreatedObjectUndo(site.gameObject, title);
            return site;
        }
        var pool = Site(title, new Vector3(-30.32f, 1.565f, 20.9f), -90);
        var rinse = Site(beach, new Vector3(45.6f, 1.60f, 15.75f), 0);
        var parent = pool;
        Transform Part(string name, float x, float y, float z, float width, float height, float depth,
            Material material, bool solid = false, bool round = false)
        {
            var g = GameObject.CreatePrimitive(round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(x,y,z);
            g.transform.localScale = new Vector3(width, round ? height / 2 : height, depth);
            g.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g.transform;
        }
        void Shower(float x, float z)
        {
            Part("Riser", x, 1.57f, z, .038f, 1.34f, .038f, dark, false, true);
            Part("Mixer", x, 1.04f, z, .31f, .065f, .10f, dark);
            Part("Rain head", x, 2.18f, z-.58f, .33f, .055f, .33f, dark, false, true);
            Part("Spray plate", x, 2.15f, z-.58f, .30f, .008f, .30f, stone, false, true);
            Part("Channel drain", x, .005f, z-.62f, .72f, .009f, .082f, dark);
        }
        try
        {
            Part("Limestone sill", 0,-.125f,0, 8.6f,.25f,3.4f,stone,true);
            Part("Rear wall", 0,1.32f,1.51f, 8.5f,2.64f,.16f,stone,true);
            Part("Floating roof", 0,2.74f,0, 8.88f,.22f,3.78f,stone,true);
            Part("Teak soffit", 0,2.60f,0, 8.62f,.07f,3.58f,wood);
            for (int i = -2; i <= 2; i++)
                Part("Partition", i*2.08f,1.29f,0, .14f,2.58f,3.08f,stone,true);
            foreach (float x in new[]{-3.12f,-1.04f,1.04f,3.12f})
            {
                Part("Recessed light",x,2.55f,0,.21f,.032f,.21f,light,false,true);
                if (x < 0)
                {
                    Part("Marine tile",x,1.22f,1.41f,1.14f,2.44f,.037f,blue);
                    Shower(x,1.32f);
                }
                else
                {

                    Part("Changing bench",x,.43f,1.11f,1.64f,.09f,.48f,wood,true);
                    foreach (float dx in new[]{-.65f,.65f})
                        Part("Bench support",x+dx,.195f,1.11f,.09f,.39f,.38f,dark,true);
                    Part("Bag shelf",x,1.70f,1.25f,1.5f,.06f,.34f,wood);
                }
            }
            parent = rinse;
            Part("Stone plinth",0,-.15f,0,3.1f,.23f,2.28f,stone,true);
            for(int j=0;j<15;j++)
                Part("Teak duckboard",0,-.0175f,(j-7)*.15f,3.04f,.035f,.14f,wood);
            Part("Rinse wall",0,1.19f,.91f,2.96f,2.38f,.18f,stone,true);
            Part("Tile inset",-.57f,1.16f,.80f,1.34f,2.32f,.035f,blue);
            Shower(-.57f,.72f);
            Part("Low tap",.79f,.57f,.62f,.069f,.07f,.42f,dark);
            Part("Spout",.79f,.51f,.43f,.07f,.16f,.07f,dark,false,true);
            Part("Tap handle",.79f,.65f,.68f,.16f,.045f,.05f,dark);
            Part("Foot wash grate",.79f,.006f,.28f,.63f,.012f,.39f,dark);
            for(int j=-3;j<=3;j++)
                Part("Grate bar",.79f+j*.08f,.014f,.28f,.045f,.008f,.38f,stone);
            Part("Towel rail",.79f,1.61f,.72f,.77f,.038f,.04f,dark);
            foreach(float x in new[]{.43f,1.15f})
                Part("Rail mount",x,1.61f,.77f,.04f,.04f,.12f,dark);
            EncloseBeachShower(rinse, stone, wood, light);
            FinduckShowerFittings.Fit(pool, rinse, dark, blue);
            Physics.SyncTransforms();
            void Check(Transform site, float x, float z)
            {
                var point = site.TransformPoint(x,0,z);
                var feet = point + Vector3.up*.39f;
                if (Physics.CheckCapsule(feet, feet+Vector3.up*1.1f, .32f, ~0, QueryTriggerInteraction.Ignore))
                    throw new System.Exception("Blocked washroom at "+point);
            }
            foreach (float x in new[]{-3.12f,-1.04f,1.04f,3.12f})
            {
                Check(pool,x+.45f,-1.38f);
                Check(pool,x+.45f,-.75f);
                Check(pool,x-.45f,-.75f);
                Check(pool,x-.45f,.39f);
            }
            Check(rinse,-.57f,0);
            Check(rinse,.79f,-.24f);
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(scene);
            SceneView.lastActiveSceneView?.LookAt(pool.position+Vector3.up*1.15f,Quaternion.Euler(13,-104,0),6.3f);
            Debug.Log("Washrooms clear at 18 sample points");
        }
        catch
        {
            Undo.RevertAllDownToGroup(undo);
            throw;
        }
    }
}
