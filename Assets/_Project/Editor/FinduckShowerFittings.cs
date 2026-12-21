using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class FinduckShowerFittings
{
    const int Pleats = 6;
    const string Folder = "Assets/_Project/Art/MapIsland/";

    public static void Fit(Transform pool, Transform beach, Material metal, Material canvas)
    {
        var cloth = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "Shower linen.asset");
        var ring = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "Shower loops.asset");
        var towel = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "Folded bath linen.asset");
        var linen = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Pearl linen.mat");
        if (!cloth || !ring || !towel || !linen)
            throw new System.InvalidOperationException("Missing shower fabrics or hardware");
        Transform parent=pool;
        Transform Add(string name, Vector3 at, Mesh mesh, Material mat)
        {
            var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            g.transform.SetParent(parent,false);
            g.transform.localPosition=at;
            g.GetComponent<MeshFilter>().sharedMesh=mesh;
            g.GetComponent<Renderer>().sharedMaterial=mat;
            Undo.RegisterCreatedObjectUndo(g,"Shower textiles");
            return g.transform;
        }
        void Rod(string name, Vector3 a, Vector3 b, float diameter)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name=name;
            g.transform.SetParent(parent,false);
            g.transform.localPosition=(a+b)*.5f;
            g.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
            g.transform.localScale=new Vector3(diameter,(b-a).magnitude*.5f,diameter);
            g.GetComponent<Renderer>().sharedMaterial=metal;
            Undo.RegisterCreatedObjectUndo(g,"Shower rail");
        }
        void Curtain(float x, float left, float right, float z, Material fabric)
        {
            var axis=new Vector3(0,2.26f,z);
            Rod("Shower curtain rail",axis+Vector3.right*left,axis+Vector3.right*right,.032f);
            foreach(float end in new[]{left,right})
                Rod("Rail socket",axis+Vector3.right*(end-.026f),axis+Vector3.right*(end+.026f),.092f);
            var center=axis+Vector3.right*x;
            Add("Gathered curtain",center,cloth,fabric);
            for(int i=0;i<=Pleats;i++)
                Add("Suspension ring",center+Vector3.right*(.77f*((float)i/Pleats-.5f)),ring,metal);
        }
        void RainArm(float x, float z)
        {
            Rod("Round rain arm",new Vector3(x,2.22f,z+.02f),new Vector3(x,2.22f,z-.60f),.041f);
            Rod("Mixer bracket",new Vector3(x,1.04f,z),new Vector3(x,1.04f,z+.13f),.066f);
        }
        foreach(float x in new[]{-3.12f,-1.04f,1.04f,3.12f})
        {
            if (x > 0) Curtain(x+.48f,x-.98f,x+.98f,-.12f,canvas);
            if (x < 0) RainArm(x,1.32f);
            Curtain(x-.48f,x-.98f,x+.98f,-1.35f,x<0?linen:canvas);
            float side=x+.85f;
            Rod("Towel bar",new Vector3(side,1.57f,.26f),new Vector3(side,1.57f,.82f),.03f);
            foreach(float z in new[]{.26f,.82f})
                Rod("Towel bracket",new Vector3(side,1.57f,z),new Vector3(x+.98f,1.57f,z),.038f);
            Add("Folded towel",new Vector3(side,1.57f,.54f),towel,canvas).localRotation=Quaternion.Euler(0,90,0);
        }
        parent=beach;
        RainArm(-.57f,.72f);
        Add("Folded beach towel",new Vector3(.79f,1.61f,.72f),towel,canvas);
        Curtain(-1.06f,-1.54f,.27f,-.92f,linen);
        Physics.SyncTransforms();
        if (pool.Cast<Transform>().Count(t=>t.name=="Suspension ring")!=42 ||
            beach.Cast<Transform>().Count(t=>t.name=="Suspension ring")!=7)
            throw new System.Exception("Incomplete curtain fittings");
    }
}
