using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rubber.World
{
    // One reusable mesh for wings and bodies, another for additive glows.
    // Vertex colours are linear; all poses are world space so no per-animal objects are needed.
    internal sealed class WildlifeBatch
    {
        readonly Mesh mesh;
        readonly Material material;
        readonly List<Vector3> vertices = new(1400);
        readonly List<Color> colors = new(1400);
        readonly List<Vector2> uv = new(1400);
        readonly List<int> indices = new(3600);
        Matrix4x4 pose;
        float alpha;

        public WildlifeBatch(Shader shader, bool glow)
        {
            mesh = new Mesh { name = glow ? "Island fireflies" : "Island wings", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            if (!glow) return;
            material.SetFloat("_Glow", 1);
            material.SetFloat("_WriteDepth", 0);
            material.SetFloat("_Dest", (int)BlendMode.One);
            material.renderQueue = (int)RenderQueue.Transparent + 1;
        }

        public void Release()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        public void Draw(Camera view)
        {
            if (indices.Count == 0) return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            var rp = new RenderParams(material)
            {
                camera = view, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off,
                worldBounds = mesh.bounds
            };
            Graphics.RenderMesh(rp, mesh, 0, Matrix4x4.identity);
            vertices.Clear();
            colors.Clear();
            uv.Clear();
            indices.Clear();
        }

        void Point(Vector3 local, Color tint, Vector2 tex = default)
        {
            vertices.Add(pose.MultiplyPoint3x4(local));
            tint.a = alpha;
            colors.Add(tint);
            uv.Add(tex);
        }

        void Tri(int a, int b, int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        void Quad(int a, int b, int c, int d)
        {
            Tri(a,b,c);
            Tri(a,c,d);
        }

        public void Firefly(Vector3 at, Quaternion view, float size, float brightness, Color tint)
        {
            pose = Matrix4x4.TRS(at, view, Vector3.one * size);
            alpha = brightness;
            int i = vertices.Count;
            Point(new(-1,-1,0), tint, new(-1,-1));
            Point(new( 1,-1,0), tint, new( 1,-1));
            Point(new( 1, 1,0), tint, new( 1, 1));
            Point(new(-1, 1,0), tint, new(-1, 1));
            Quad(i,i+1,i+2,i+3);
        }

        static readonly Color Ivory = new(.89f,.87f,.76f);
        static readonly Color Mist = new(.57f,.65f,.73f);
        static readonly Color Ink = new(.035f,.045f,.071f);

        // Four-sided cross sections through a tapered body, tail to beak.
        void Section(float z, float y, float radius, Color back, Color belly, bool first = false)
        {
            var i = vertices.Count;
            Point(new(-radius,y,z), belly);
            Point(new(0,y+radius,z), back);
            Point(new(radius,y,z), belly);
            Point(new(0,y-radius,z), belly);
            if (first) return;
            for (int j=0; j<4; j++)
            {
                int a = i+j, b = i+((j+1)%4);
                Quad(a-4,b-4,b,a);
            }
        }

        public void Gull(Vector3 at, Quaternion rotation, float scale, float stroke, float flex, float visibility)
        {
            pose = Matrix4x4.TRS(at, rotation, Vector3.one * scale);
            alpha = visibility;
            Section(-.31f, .028f, 0, Mist, Ivory, true);
            Section(-.16f, .004f,.068f, Mist, Ivory);
            Section( .04f, .0f,  .095f, Mist, Ivory);
            Section( .16f, .023f,.058f, Ivory, Ivory);
            Section( .23f, .047f,.074f, Ivory, Ivory);
            Section( .29f, .044f,.037f, Ivory, Ivory);
            var gold = new Color(.96f,.42f,.052f);
            Section( .30f, .045f,.021f, gold, gold);
            Section( .39f, .026f, 0, gold, gold);
            for (int s=-1; s<=1; s+=2)
            {
                int i = vertices.Count;
                Point(new(0,.03f,-.18f), Mist);
                Point(new(.123f*s,.045f,-.36f), Ivory);
                Point(new(0,.046f,-.39f), Ivory);
                Tri(i,i+1,i+2);

                // The wrist follows the shoulder and the dark primary feathers lag behind.
                var inner = new Vector3(s*Mathf.Cos(stroke), Mathf.Sin(stroke), 0);
                var outer = new Vector3(s*Mathf.Cos(flex), Mathf.Sin(flex), 0);
                var wrist = new Vector3(.05f*s,.04f,0) + inner*.38f;
                i = vertices.Count;
                Point(new(.035f*s,.04f,.122f), Ivory);
                Point(new(.035f*s,.04f,-.156f), Mist);
                Point(wrist+Vector3.forward*.145f, Mist);
                Point(wrist-Vector3.forward*.083f, Ivory);
                Point(wrist+outer*.27f+Vector3.forward*.039f, Mist);
                Point(wrist+outer*.23f-Vector3.forward*.122f, Mist);
                Quad(i,i+1,i+3,i+2);
                Quad(i+2,i+3,i+5,i+4);
                Point(wrist+outer*.505f-Vector3.forward*.161f, Ink);
                Point(wrist+outer*.43f-Vector3.forward*.18f, Ink);
                Point(wrist+outer*.32f-Vector3.forward*.184f, Ink);
                Tri(i+4,i+5,i+6);
                Tri(i+5,i+7,i+6);
                Tri(i+5,i+8,i+7);
            }
        }

        // Two rounded lobes per side with an ink border and brighter cells at the tips.
        static readonly Vector2[] Wing =
        {
            new(.05f,.13f), new(.43f,.56f), new(.88f,.68f), new(1,.55f),
            new(.91f,.18f), new(.64f,-.03f), new(.78f,-.29f), new(.63f,-.54f),
            new(.34f,-.57f), new(.04f,-.23f)
        };

        public void Butterfly(Vector3 at, Quaternion rotation, float scale, float angle, float visibility, Color tint)
        {
            pose = Matrix4x4.TRS(at,rotation,Vector3.one*scale);
            alpha = visibility;
            Section(-.43f,0,0,Ink,Ink,true);
            Section(.12f,0,.069f,Ink,Ink);
            Section(.28f,0,0,Ink,Ink);
            float width = Mathf.Cos(angle), lift = Mathf.Sin(angle);
            for (int s=-1; s<=1; s+=2)
            {
                var outward = new Vector3(s*width,lift,0);
                int center = vertices.Count;
                Point(outward*.18f, Color.Lerp(tint,Ink,.45f));
                for (int j=0; j<Wing.Length; j++)
                {
                    var edge = outward*Wing[j].x + Vector3.forward*Wing[j].y;
                    int i = vertices.Count;
                    Point(edge*.87f, j==2 || j==7 ? Ivory : tint);
                    Point(edge, Ink);
                    if (j==0) continue;
                    Tri(center,i-2,i);
                    Quad(i-2,i-1,i+1,i);
                }
                Tri(center, vertices.Count-2,center+1);
                int a = vertices.Count;
                Point(new(0,.02f,.18f),Ink);
                Point(new(s*.04f,.02f,.18f),Ink);
                Point(new(s*.19f,.14f,.42f),Ink);
                Tri(a,a+1,a+2);
            }
        }
    }
}
