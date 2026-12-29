using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One static mesh per patch of meadow, with wind and distance fading on the GPU.
internal sealed class WildflowerMeadow
{
    public readonly float Density;
    readonly List<Mesh> patches = new();
    readonly Material material;
    public int Count { get; private set; }

    public WildflowerMeadow(IslandLawn lawn, IReadOnlyList<Vector3> clearings, float density, float beachFade)
    {
        Density = density;
        var shader = Resources.Load<Shader>("MeadowWildflowers");
        if (!shader)
        {
            Debug.LogError("Missing MeadowWildflowers shader.");
            return;
        }
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        var groups = new Dictionary<Vector2Int, Builder>();
        var occupied = new Dictionary<Vector2Int,Vector3>();

        bool Reserve(Vector3 p)
        {
            const float spacing=.16f;
            var cell=new Vector2Int(Mathf.FloorToInt(p.x/spacing),Mathf.FloorToInt(p.z/spacing));
            if (occupied.ContainsKey(cell)) return false;
            for (int z=-1;z<=1;z++)
            for (int x=-1;x<=1;x++)
                if (occupied.TryGetValue(cell+new Vector2Int(x,z),out var other) &&
                    (p-other).sqrMagnitude<spacing*spacing) return false;
            occupied.Add(cell,p);
            return true;
        }

        void Sow(Vector3 center, bool butterflies)
        {
            // Keep each colony independent of other colonies and of the grass LOD sequence.
            int seed = Mathf.RoundToInt(center.x*100)*73856093 ^ Mathf.RoundToInt(center.z*100)*19349663;
            var random = new System.Random(seed);
            float Rand() => (float)random.NextDouble();
            float richness = Mathf.PerlinNoise(center.x*.071f+34,center.z*.071f+8);
            if (!butterflies && Rand() > Mathf.Lerp(.035f,.43f,Mathf.SmoothStep(0,1,(richness-.3f)*2))) return;

            float angle = Rand()*Mathf.PI*2;
            Vector3 axis = new(Mathf.Cos(angle),0,Mathf.Sin(angle));
            Vector3 side = Vector3.Cross(Vector3.up,axis);
            center += axis*(butterflies ? .45f : 1.4f)*Rand();
            float radius = Mathf.Lerp(.54f,1.35f,Rand());
            float color = Rand();
            int species = color<.45f ? 0 : color<.68f ? 1 : color<.87f ? 2 : 3;
            int count = random.Next(butterflies ? 8 : 4, butterflies ? 19 : 13);
            for (int j=0; j<count*2; j++)
            {
                // A loose oval with a dense core, a smaller satellite and a few outliers.
                float a = Rand()*Mathf.PI*2;
                float r = radius*Mathf.Pow(Rand(),.76f);
                float offset = j%4==0 ? radius*1.22f : 0;
                Vector3 p = center + axis*(offset+r*Mathf.Cos(a)) + side*(r*.68f*Mathf.Sin(a));
                float threshold = Rand()*2;
                int type = Rand()<.86f ? species : (species==0 ? 1 : 0);
                int shape = random.Next();
                if (threshold>density || !lawn.Place(ref p,.58f,beachFade,out float scale,true)) continue;
                if (!Reserve(p)) continue;
                var key = new Vector2Int(Mathf.FloorToInt(p.x/16),Mathf.FloorToInt(p.z/16));
                if (!groups.TryGetValue(key,out var builder)) groups.Add(key,builder=new Builder());
                builder.Bloom(p,type,shape,scale);
                Count++;
            }
        }

        foreach (var center in clearings) Sow(center,true);
        foreach (var center in lawn.centers) Sow(center,false);
        foreach (var group in groups.Values) patches.Add(group.Build());
    }

    public void Draw(Camera camera, Plane[] planes, MaterialPropertyBlock props, int layer, float distance)
    {
        if (!material) return;
        float end = Mathf.Min(55,distance);
        props.SetFloat("_FlowerEnd",end);
        var eye = camera.transform.position;
        var render = new RenderParams(material) {
            camera=camera, layer=layer, matProps=props, shadowCastingMode=ShadowCastingMode.Off,
            receiveShadows=true, lightProbeUsage=LightProbeUsage.Off
        };
        foreach (var mesh in patches)
        {
            var bounds=mesh.bounds;
            if (bounds.SqrDistance(eye)>=end*end || !GeometryUtility.TestPlanesAABB(planes,bounds)) continue;
            render.worldBounds=bounds;
            Graphics.RenderMesh(render,mesh,0,Matrix4x4.identity);
        }
    }

    public void Release()
    {
        foreach (var mesh in patches) Object.DestroyImmediate(mesh);
        if (material) Object.DestroyImmediate(material);
    }

    sealed class Builder
    {
        // Petal rim colours in sRGB. The centres and folds use darker tones.
        static readonly Color[] Rim = {
            new(1,.975f,.845f), new(1,.79f,.22f), new(1,.61f,.58f), new(.76f,.69f,1)
        };
        readonly List<Vector3> vertices = new();
        readonly List<Vector4> anchors = new();
        readonly List<Color32> colors = new();
        readonly List<int> indices = new();
        Vector3 root;

        int Vertex(Vector3 p, float t, Color color)
        {
            vertices.Add(p);
            anchors.Add(new Vector4(root.x,root.y,root.z,t));
            colors.Add(color.linear);
            return vertices.Count-1;
        }

        void Triangle(int a, int b, int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        public void Bloom(Vector3 p, int type, int seed, float scale)
        {
            root=p;
            var random=new System.Random(seed);
            float Rand() => (float)random.NextDouble();
            float height=(.44f+.25f*Rand())*Mathf.Lerp(.8f,1,scale);
            float radius=(.049f+.027f*Rand())*(type==1 ? .82f : 1);
            var heading=Quaternion.Euler(0,360*Rand(),0);
            var lean=heading*Vector3.forward*(.028f+.095f*Rand());
            Vector3 Stem(float t) => p+Vector3.up*(t*height)+lean*(t*t);

            // Three-sided tapered stem with two folded, pointed leaves.
            for (int ring=0;ring<=2;ring++)
            {
                float t=ring*.5f;
                int first=vertices.Count;
                for (int j=0;j<3;j++)
                {
                    var dir=heading*Quaternion.Euler(0,120*j,0)*Vector3.right;
                    Vertex(Stem(t)+dir*(.0065f-.0025f*t),t,new Color(.22f,.43f+.18f*t,.14f));
                    if (ring==0) continue;
                    int a=first+j, b=first+(j+1)%3;
                    Triangle(a-3,b-3,b); Triangle(a-3,b,a);
                }
            }
            for (int j=0;j<2;j++)
            {
                float t=.5f+.17f*j;
                Vector3 dir=heading*Quaternion.Euler(0,165*j+35*Rand(),0)*Vector3.right;
                Vector3 edge=Vector3.Cross(dir,Vector3.up)*.023f;
                // Anchor to the straight segment between the two upper rings.
                Vector3 start=Vector3.Lerp(Stem(.5f),Stem(1),2*t-1);
                Vector3 mid=start+.064f*dir+.052f*Vector3.up;
                var green=new Color(.38f,.66f,.2f);
                int a=Vertex(start,t,green*.73f);
                Vertex(mid-edge,t+.08f,green*.91f);
                Vertex(mid+Vector3.up*.012f,t+.08f,green);
                Vertex(mid+edge,t+.08f,green*.82f);
                Vertex(mid+dir*.065f+Vector3.up*.019f,t+.13f,green*1.14f);
                Triangle(a,a+1,a+2); Triangle(a,a+2,a+3);
                Triangle(a+1,a+4,a+2); Triangle(a+2,a+4,a+3);
            }

            var pose=heading*Quaternion.Euler(10+38*Rand(),0,0);
            var up=pose*Vector3.up;
            var center=Stem(1);
            int petals=type==0 ? 10 : type==1 ? 5 : type==2 ? 8 : 6;
            var rim=Color.Lerp(Rim[type],Color.white,Rand()*.15f);
            var heart=Color.Lerp(rim,new Color(.94f,.39f,.08f),type==3 ? .12f : .35f)*.86f;
            float cup=type==1 ? .46f : .12f+.2f*Rand();
            for (int j=0;j<petals;j++)
            {
                var dir=pose*Quaternion.Euler(0,360f*j/petals+4*Rand(),0)*Vector3.forward;
                var edge=Vector3.Cross(up,dir)*(radius*2.1f/petals);
                var tip=center+radius*((.88f+.17f*Rand())*dir+(cup+.11f*Rand())*up);
                var mid=center+radius*(dir*.59f+up*(cup*.28f));
                int a=Vertex(center+dir*(radius*.09f),1,heart);
                Vertex(mid-edge,1,rim*.91f);
                Vertex(tip-edge*.72f,1,rim);
                Vertex(tip+dir*(radius*.09f)-up*(radius*.05f),1,rim);
                Vertex(tip+edge*.72f,1,rim*.98f);
                Vertex(mid+edge,1,rim*.88f);
                Vertex(mid-up*(radius*.055f),1,Color.Lerp(heart,rim,.72f));
                for (int k=0;k<6;k++) Triangle(a+6,a+k,a+(k+1)%6);
            }
            int top=Vertex(center+up*(radius*.31f),1,new Color(1,.89f,.31f));
            int baseIndex=Vertex(center-up*(radius*.07f),1,new Color(.72f,.34f,.04f));
            for (int j=0;j<8;j++)
            {
                var dir=pose*Quaternion.Euler(0,j*45,0)*Vector3.forward;
                Vertex(center+radius*(.30f*dir+.10f*up),1,new Color(.97f,.53f,.07f));
                int a=baseIndex+1+j, b=baseIndex+1+(j+1)%8;
                Triangle(top,a,b);
                Triangle(baseIndex,b,a);
            }
        }

        public Mesh Build()
        {
            var mesh=new Mesh { name="Meadow wildflowers", hideFlags=HideFlags.HideAndDontSave };
            if (vertices.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,anchors);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            var bounds=mesh.bounds;
            bounds.Expand(1.2f);
            mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
