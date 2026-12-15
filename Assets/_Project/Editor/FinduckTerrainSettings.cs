using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rubber.EditorTools
{
    public sealed class FinduckTerrainSettings : ScriptableObject
    {
        const string Path = "Assets/_Project/Editor/FinduckTerrainSettings.asset";

        [Serializable]
        public class Route
        {
            public string name;
            public bool enabled = true;
            [Range(1.5f, 8)] public float width;
            [Range(.1f, 8)] public float junctionRadius;
            public Vector2[] points;
            [Tooltip("Width multiplier per control point. Missing values keep the base width.")]
            public float[] widthScale;

            public Route(string name, float width, float radius, params Vector2[] points)
            {
                this.name = name;
                this.width = width;
                junctionRadius = radius;
                this.points = points;
            }
        }

        [Header("Elevation (metres)")]
        [Range(0, 3)] public float meadowScale = 1;
        [Range(0, 4)] public float gardenHeight = 1.6f;
        [Range(0, 5)] public float gardenCrest = 3.6f;
        [Range(0, 6)] public float ridgeHeight = 3.1f;
        [Range(0, 9)] public float westSummitLift = 6.2f;
        [Range(0, 3)] public float saddleHeight = 1.25f;
        [Range(0, 2)] public float ledgeHeight = 1.05f;
        [Range(0, 2)] public float headlandHeight = 1.25f;
        [Range(3, 18)] public float pathFalloff = 9;
        [Header("Ground cover")]
        [Range(0, 1)] public float rockThreshold = .32f;
        [Range(0, 8)] public float coastalRockWidth = 3.4f;
        [Range(1, 10)] public float beachWidth = 5;
        [Range(0, 2)] public float bayVariation = 1;
        [Header("Architecture (world X, Z)")]
        public bool resortFloors;
        [Range(2.55f,3.1f)] public float overlookHeight=2.72f;
        public Vector2[] terrace = {
            new(-19,-6),new(-3,-6),new(-3,-3),new(16,-3),new(16,2),
            new(23,2),new(23,4),new(37,4),new(37,33),new(33,33),
            new(33,42),new(40,42),new(40,57),new(35,57),new(35,67),
            new(20,67),new(20,61),new(14,61),new(14,49),new(20,49),
            new(20,44),new(25,44),new(25,33),new(22,33),new(22,28),
            new(10,28),new(10,33),new(4,33),new(4,28),new(-5,28),
            new(-5,26),new(-19,26)
        };
        [Header("Walks (world X, Z)")]
        public Route[] routes = {
            new("Lookout",3.2f,3f,new(-16,3),new(-22,-6),new(-31,-13),new(-37,-27),new(-39,-37),new(-32,-48),new(-26,-50),new(-19,-45),new(-15,-33),new(-6,-25),new(5,-16),new(9,0)),
            new("Garden",3.6f,3f,new(-16,20),new(-29,21),new(-38,29),new(-40,42),new(-34,48),new(-23,50),new(-12,59)),
            new("Lounge",3f,3f,new(-12,59),new(-4,66),new(6,70),new(13,67),new(19,59)),
            new("Garden link",4f,3f,new(-17,24),new(-12,31),new(-2,35),new(0,45),new(7,51),new(17,52)) { enabled = false },
            new("Villa walk",3f,2.5f,new(7,31),new(4,35),new(-2,35)) { enabled = false },
            new("Hill walk",2.6f,2.5f,new(-12,59),new(-10,52),new(-5,47),new(0,45)) { enabled = false },
            new("Beach walk",4.4f,4,new(-6,-25),new(9,-28),new(28,-18),new(42,-3),new(47,13),new(44,28),new(37,35),new(30,39)),
            new("Beach access",3.8f,4,new(32,17),new(41,17),new(47,13))
        };

        internal static FinduckTerrainSettings Load()
        {
            if(FinduckTerrainBase.Shifted(SceneManager.GetActiveScene()))
                return AssetDatabase.LoadAssetAtPath<FinduckTerrainSettings>(SetbackPath)
                    ?? throw new InvalidOperationException("Missing setback layout.");
            var settings = AssetDatabase.LoadAssetAtPath<FinduckTerrainSettings>(Path);
            if (settings) return settings;
            if (System.IO.File.Exists(Path)) throw new InvalidOperationException("Cannot load " + Path);
            settings = CreateInstance<FinduckTerrainSettings>();
            AssetDatabase.CreateAsset(settings, Path);
            return settings;
        }

        [MenuItem("Tools/Finduck/Terrain Builder")]
        static void SelectSettings() => Selection.activeObject = Load();

        internal const string SetbackPath="Assets/_Project/Editor/FinduckSetback.asset";
        internal static Route PlazaLink()=>new Route("Plaza link",3.2f,2.8f,
            new(-2,51),new(3,51.4f),new(10,54),new(16,54));
        internal void TraceWalks()
        {
            // Keep the guest wing and plaza fixed. Extend the central forecourt.
            for(int i=0;i<terrace.Length;i++)
                if(i<5 || i>=25) terrace[i].x-=10;
            routes=new Route[]{
                new("Villa to headland",3.4f,2.5f,new(-2,-2.85f),new(-2,-15),new(-7,-33),
                    new(-15,-42),new(-25,-45),new(-34,-40),new(-37,-30),new(-42,-13),new(-43,14)),
                new("Garden return",3.4f,2.5f,new(-43,14),new(-45,29),new(-40,43),new(-31,50),
                    new(-21,55),new(-12,60),new(-4,58),new(-2,51),new(-2,31)),
                new("Pool gate",2.7f,2.5f,new(-43,14),new(-37,15),new(-33,17.5f),new(-28.7f,18)),
                new("Beach walk",3.6f,3,new(-5,-28),new(7,-28),new(20,-23),
                    new(30,-14),new(39,-2),new(42,9),new(41,13),new(35,14)),
                new("Sand access",2.8f,2,new(40,13),new(45,13),new(50,13)),
                PlazaLink()
            };
            ShapeCourtyard();
            BranchWalks();
            RefineGrounds();
        }

        internal void RefineGrounds()
        {
            var rear=routes.Single(r=>r.name=="Rear promenade");
            if(rear.points.Length==7 && rear.points[1]==new Vector2(-43,3)){
                rear.points[1]=new(-45,3);
                rear.widthScale=new[]{1f,.94f,1.18f,.92f,1f,1.06f,1f};
            }
            if(rear.points.Length==7 && rear.points[1]==new Vector2(-45,3)){
                rear.points[3]=new(-41,25);
                rear.points[4]=new(-40,34);
            }
            var rise=routes.Single(r=>r.name=="Garden rise");
            if(rise.points.Last()==new Vector2(-22,65)){
                rise.points=new Vector2[]{new(-28,36),new(-31,45),new(-30,54),new(-24,60),new(-16,62),new(-13,69)};
                rise.widthScale=new[]{1f,.93f,.88f,.96f,1.08f,1.85f};
            }
            var outline=terrace.ToList();
            int west=outline.IndexOf(new Vector2(10,11));
            if(west>=0 && outline[west+1]==new Vector2(20,11)){
                outline.RemoveRange(west,2);
                outline.InsertRange(west,new Vector2[]{new(10,5),new(14,5),new(14,11),new(20,11)});
            }
            int east=outline.IndexOf(new Vector2(19,17));
            if(east>=0 && outline[east+1]==new Vector2(10,17)){
                outline.RemoveRange(east,2);
                outline.InsertRange(east,new Vector2[]{new(19,24),new(16,24),new(16,17),new(10,17)});
            }
            int start=outline.IndexOf(new Vector2(33,42));
            int end=outline.IndexOf(new Vector2(25,44));
            if(start>=0 && end==start+11){
                outline.RemoveRange(start,end-start+1);
                outline.InsertRange(start,new Vector2[]{new(33,43),new(37,43),new(37,59),
                    new(34,59),new(34,66),new(22,66),new(22,59),new(14,59),new(14,49),new(25,49)});
            }
            terrace=outline.ToArray();
        }

        internal void BranchWalks()
        {
            if(routes.Any(r=>r.name=="Villa garden entry"))return;
            // Preserve the existing entries, beach and the link to the plaza.
            var west=routes.Single(r=>r.name=="Villa to headland");
            west.points=new Vector2[]{west.points[0],new(-2,-15),new(-7,-33),
                new(-17,-35),new(-28,-26),new(-34,-14),new(-41,-7)};
            west.widthScale=new[]{1.18f,1,.93f,1.04f,.83f,.89f,.85f};
            var garden=routes.Single(r=>r.name=="Garden return");
            garden.points=new Vector2[]{new(-28,36),new(-17,36),new(-10,46),new(-2,51)};
            garden.width=2.85f;
            garden.widthScale=new[]{1f,1.08f,.9f,1.15f};
            routes=routes.Where(r=>r.name!="Rear promenade" && r.name!="Rock lookout" && r.name!="Garden rise").Concat(new Route[]{
                new("Villa garden entry",3.25f,2.3f,new(-2,31),new(-2,40),new(-2,51)),
                new("Rear promenade",2.65f,2,new(-41,-7),new(-43,3),new(-43,14),new(-43,26),
                    new(-40,34),new(-34,36),new(-28,36)),
                HeadlandWalk(),
                new("Garden rise",2.35f,2,new(-28,36),new(-30,46),new(-25,55),new(-22,65))
                    {widthScale=new[]{1f,.95f,.9f,1.6f}}
            }).ToArray();
        }

        internal static Route HeadlandWalk()=>new Route("Rock lookout",2.45f,2.4f,
            new(-17,-35),new(-23,-40),new(-32,-42),new(-38,-46),new(-42,-52))
            {widthScale=new[]{1f,.93f,.88f,1f,1.35f}};

        internal void ShapeCourtyard()
        {
            // Recess the two facing terrace edges, leaving a 6 m paved axis.
            var outline=new System.Collections.Generic.List<Vector2>();
            for(int i=0;i<terrace.Length;i++){
                var a=terrace[i];var b=terrace[(i+1)%terrace.Length];
                outline.Add(a);
                if(a==new Vector2(6,2) && b==new Vector2(23,2))
                    outline.AddRange(new Vector2[]{new(10,2),new(10,11),new(20,11),new(20,2)});
                if(a==new Vector2(22,28) && b==new Vector2(0,28))
                    outline.AddRange(new Vector2[]{new(19,28),new(19,17),new(10,17),new(10,28)});
            }
            terrace=outline.ToArray();
            foreach(var r in routes){
                switch(r.name){
                    case "Villa to headland" when r.points.Length==9:
                        r.widthScale=new[]{1.22f,1f,1.06f,.91f,1.1f,.93f,.86f,.94f,1.08f};
                        break;
                    case "Garden return" when r.points.Length==9:
                        r.widthScale=new[]{1.08f,.9f,.82f,.92f,1.12f,.96f,.9f,1.15f,1.24f};
                        break;
                    case "Beach walk" when r.points.Length==8:
                        r.points[1]=new(7,-27);r.points[2]=new(19,-21);
                        r.widthScale=new[]{1.05f,.9f,.86f,.96f,.94f,1f,1.08f,1.18f};
                        break;
                    case "Pool gate":case "Plaza link":
                        r.widthScale=new[]{1.05f,.95f,.98f,1.22f};
                        break;
                }
            }
        }

        internal void ValidateLayout()
        {
            if (terrace == null || terrace.Length < 3)
                throw new InvalidOperationException("Terrace needs at least three points.");
            foreach (var route in routes)
            {
                if (!route.enabled) continue;
                if (route.points == null || route.points.Length < 2 || route.width <= 0 || route.junctionRadius <= 0)
                    throw new InvalidOperationException("Invalid walk settings: " + route.name);
            }
        }
    }

    [CustomEditor(typeof(FinduckTerrainSettings))]
    sealed class FinduckTerrainSettingsEditor : Editor
    {
        int editLayer;
        void OnEnable() => SceneView.duringSceneGui += DrawLayout;
        void OnDisable() => SceneView.duringSceneGui -= DrawLayout;

        void DrawLayout(SceneView view)
        {
            if (editLayer == 0 || EditorApplication.isPlayingOrWillChangePlaymode ||
                SceneManager.GetActiveScene().name != "Finduck Terrain Base") return;
            var settings = (FinduckTerrainSettings)target;
            if (editLayer > settings.routes.Length + 1) return;
            bool architecture = editLayer == 1;
            var points = architecture ? settings.terrace : settings.routes[editLayer-2].points;
            if (points.Length < 2) return;
            var line = architecture ? points.Append(points[0]) : FinduckTerrainBase.Curve(points);
            Vector3 Position(Vector2 p) => new Vector3(p.x, 8f, p.y);
            using (new Handles.DrawingScope(architecture ? Color.cyan : Color.yellow))
            {
                Handles.DrawAAPolyLine(3f,line.Select(Position).ToArray());
                for (int i=0;i<points.Length;i++)
                {
                    var position=Position(points[i]);
                    float size=HandleUtility.GetHandleSize(position)*.065f;
                    EditorGUI.BeginChangeCheck();
                    var moved=Handles.Slider2D(position,Vector3.up,Vector3.right,Vector3.forward,
                        size,Handles.DotHandleCap,Vector2.zero);
                    if (!EditorGUI.EndChangeCheck()) continue;
                    Undo.RecordObject(settings,"Move terrain control point");
                    points[i]=new Vector2(moved.x,moved.z);
                    EditorUtility.SetDirty(settings);
                    Repaint();
                }
            }
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var settings=(FinduckTerrainSettings)target;
            var layers=new[]{"Off","Terrace"}.Concat(settings.routes.Select(r=>r.name)).ToArray();
            EditorGUI.BeginChangeCheck();
            editLayer=EditorGUILayout.Popup("Scene handles",Mathf.Clamp(editLayer,0,layers.Length-1),layers);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            EditorGUILayout.HelpBox("Open Finduck Terrain Base. Apply updates the terrain mesh and collider. Undo restores the previous mesh.", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Apply Terrain")) FinduckTerrainBase.ApplySettings((FinduckTerrainSettings)target);
            }
        }
    }
}
