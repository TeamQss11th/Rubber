using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace Rubber.UI
{
    // Coordinates follow the 1672 x 941 illustration, with the origin at the top left.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PoolMenuWater : MaskableGraphic
    {
        [SerializeField] RectTransform leftCloud, rightCloud, palm, waterline, duck;
        [SerializeField, Range(0f, 2f)] float speed = 1f;

        const float Width = 1672, Height = 941, Cycle = 2 * PI / 96;
        static readonly Color32 Foam = new Color32(208, 170, 157, 255);
        static readonly Color32 Teal = new Color32(77, 119, 136, 255);
        static readonly Color32 Deep = new Color32(49, 83, 105, 255);

        readonly struct Swell
        {
            public readonly float amplitude, frequency, kx, kz, phase;
            public Swell(float amplitude, float cycles, float direction, float phase)
            {
                this.amplitude = amplitude;
                this.phase = phase;
                frequency = Cycle * cycles;
                float k = frequency * frequency / 224;
                kx = k * direction;
                kz = k * Sqrt(1 - direction * direction);
            }
        }

        static readonly Swell[] Waves =
        {
            new Swell(2.12f, 18, .69f, .4f), new Swell(1.32f, 23, -.44f, 2.25f),
            new Swell(.81f, 28, .9f, 4.43f), new Swell(.45f, 34, -.87f, .25f),
            new Swell(.32f, 41, .39f, 5.2f), new Swell(.18f, 53, .75f, 1.6f)
        };

        float time, phase, centre = 835, level = 343, tilt, aspect = 1;
        Rect bounds;

        protected override void Awake()
        {
            base.Awake();
            useLegacyMeshGeneration = false;
        }

        static float Surface(float x, float depth, float seconds)
        {
            float h = 0;
            foreach (var w in Waves)
                h += w.amplitude * Sin((x - 835) * w.kx + depth * w.kz - w.frequency * seconds + w.phase);
            return h;
        }

        static float Drift(float t)
        {
            float x = 835 + 6.5f * Sin(5 * Cycle * t + .24f) + 2.7f * Sin(8 * Cycle * t - .8f);
            foreach (var w in Waves)
                x += .68f * w.amplitude * Cos(w.phase - w.frequency * t) * Sign(w.kx);
            return x;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            time = (time + Time.unscaledDeltaTime * speed) % 96;
            phase = Cycle * time;
            Rect rect = rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            aspect = rect.height / Height * Width / rect.width;
            leftCloud.anchoredPosition = new Vector2(58 * Sin(phase * 2) * rect.width / Width, 0);
            rightCloud.anchoredPosition = new Vector2(78 * Sin(phase * 2 + .41f) * rect.width / Width, 0);
            float sway = .026f * Sin(phase * 15 + .3f) + .012f * Sin(phase * 24) + .008f * Sin(phase * 31);
            palm.localRotation = Quaternion.Euler(0, 0, -sway * Rad2Deg);
            FloatDuck(rect.height / Height);
            SetVerticesDirty();
        }

        void FloatDuck(float scale)
        {
            centre = Drift(time);
            level = 343 + Surface(centre, 0, time);
            // Average support at the bow, middle and stern. Short waves have less influence.
            float lift = 0;
            tilt = 0;
            foreach (var w in Waves)
            {
                float p = (centre - 835) * w.kx - w.frequency * time + w.phase;
                float mean = (.28f + .48f * Cos(w.kx * 35) + .24f * Cos(w.kx * 63)) *
                             (.78f + .22f * Cos(w.kz * 29));
                float h = w.frequency / 7.8f, r = w.frequency / 5.6f;
                float a = w.amplitude * mean;
                lift += a * Sin(p + Atan2(1.42f * h, 1 - h * h)) / Sqrt(1 + h * h * h * h);
                tilt += .82f * a * Sin(w.kx * 58) / 58 * Cos(p + Atan2(1.65f * r, 1 - r * r))
                        / Sqrt(1 + .7225f * r * r + r * r * r * r);
            }
            // Move the clip edge with the surface independently of the buoyant body.
            waterline.anchoredPosition = new Vector2((centre - Width / 2) * scale, -level * scale);
            waterline.sizeDelta = new Vector2(250, 182) * scale;
            duck.sizeDelta = new Vector2(195, 161) * scale;
            duck.anchoredPosition = new Vector2(0, level - 343 - lift) * scale;
            duck.localRotation = Quaternion.Euler(0, 0, -tilt * Rad2Deg);
        }

        // Fade the outer pixel of each strip. Overlay canvases do not use camera MSAA.
        void Pair(VertexHelper mesh, float x1, float y1, float x2, float y2, Color32 tint, bool start)
        {
            int i = mesh.currentVertCount;
            var a = new Vector3(bounds.xMin + x1 * bounds.width / Width, bounds.yMax - y1 * bounds.height / Height);
            var b = new Vector3(bounds.xMin + x2 * bounds.width / Width, bounds.yMax - y2 * bounds.height / Height);
            float length = (b - a).magnitude;
            Vector3 normal = (b - a) / Max(.001f, length);
            Vector3 inset = normal * Min(feather * .5f, length * .5f);
            var clear = new Color32(tint.r, tint.g, tint.b, 0);
            tint.a = (byte)(tint.a * Clamp01(length / feather));
            mesh.AddVert(a + inset - normal * feather, clear, Vector2.zero);
            mesh.AddVert(a + inset, tint, Vector2.zero);
            mesh.AddVert(b - inset, tint, Vector2.zero);
            mesh.AddVert(b - inset + normal * feather, clear, Vector2.zero);
            if (start) return;
            for (int j = i; j < i + 3; j++)
            {
                mesh.AddTriangle(j - 4, j, j - 3);
                mesh.AddTriangle(j - 3, j, j + 1);
            }
        }

        void Ribbon(VertexHelper mesh, Color32 tint, float from, float to, float y, float width, float seed)
        {
            float offset = 19 * (Sin(10 * phase + seed) + .35f * Sin(7 * phase + seed));
            int count = CeilToInt((to - from) / 9);
            for (int i = 0; i <= count; i++)
            {
                float u = (float)i / count;
                float x = Lerp(from, to, u) + offset;
                float depth = (y - 343) * 5.7f;
                float slope = Surface(x + 26, depth, time) - Surface(x - 26, depth, time);
                float mid = y + Surface(x, depth, time) * .81f + 5.6f * Sin(.012f * x + seed + 4 * phase)
                    + 2.35f * Sin(.021f * x + seed - 7 * phase) + 1.4f * Sin(.006f * x + 10 * phase + seed);
                float extent = width * Pow(Max(0, Sin(PI * u)), .64f) *
                    (.98f + .18f * Sin(x * .013f + seed * 1.4f + phase * 6) + .058f * slope);
                Pair(mesh, x, mid - extent, x, mid + extent, tint, i == 0);
            }
        }

        void Reflection(VertexHelper mesh)
        {
            float length = 61 + .75f * (Surface(centre, 370, time) - Surface(centre, 0, time));
            for (int i = 0; i <= 100; i++)
            {
                float f = i / 100f, d = length * f, z = 6.3f * d;
                float slope = Surface(centre + 28, z, time) - Surface(centre - 28, z, time);
                float q = .257f * d - 24 * phase + .2f * Surface(centre, z, time) + .33f * Sin(.091f * d - 13 * phase);
                float r = .419f * d - 31 * phase + .53f;
                float shift = -10 * f + d * tilt + f * slope * 3.2f + (5 + 13 * f) * Sin(q) + 4 * Sin(r);
                float width = (62 - 42 * f) * (.78f + .2f * Cos(q + .7f) + .105f * Cos(r + 2.2f)) *
                    (1 - .83f * Pow(.5f + .5f * Sin(2 * q + .8f * Cos(r)), 3)) * Sqrt(Clamp01((1 - f) * 12));
                float x = Width / 2 + (centre - Width / 2 + shift) * aspect;
                var tint = Color32.Lerp(new Color32(255, 193, 20, 244), new Color32(243, 156, 6, 221), f);
                Pair(mesh, x - width * aspect, level + d + 1, x + width * aspect, level + d + 1, tint, i == 0);
            }
        }

        void Ripples(VertexHelper mesh)
        {
            // A ripple keeps its original centre as the duck drifts away.
            int last = FloorToInt(time / 2);
            for (int j = last - 4; j <= last + 1; j++)
            {
                float birth = 2 * j + .32f * Sin(26 * Cycle * j) + .13f * Cos(14 * Cycle * j);
                float age = time - birth;
                if (age <= 0 || age >= 6.3f) continue;
                float a = age / 6.3f, radius = 77 + 31 * age - 1.25f * age * age;
                float x0 = Drift(birth), thickness = 1.15f - a * .78f;
                float opacity = Clamp01(age * 2.2f) * Pow(1 - a, 1.65f);
                var tint = new Color32(255, 241, 193, (byte)(224 * opacity));
                for (int side = -1; side <= 1; side += 2)
                {
                    float start = -.94f + .23f * Sin(j * Cycle * 14 + side);
                    float arc = 1.97f + .38f * Cos(j * Cycle * 26 + side);
                    for (int i = 0; i <= 36; i++)
                    {
                        float angle = start + arc * i / 36;
                        float x = x0 + side * radius * Cos(angle) + age * .63f;
                        float z = radius * Sin(angle);
                        float y = 343 + z * .07f + Surface(x, z, time) * .65f + .44f * Sin(angle * 3 + side + phase * 12);
                        float dx = side * Cos(angle) * thickness * 2, dy = thickness * Sin(angle);
                        x = Width / 2 + (x - Width / 2) * aspect;
                        Pair(mesh, x - dx, y - dy, x + dx, y + dy, tint, i == 0);
                    }
                }
            }
        }

        float feather;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            bounds = rectTransform.rect;
            feather = 1.25f / Max(.1f, canvas ? canvas.scaleFactor : 1);
            for (int i = 0; i <= 208; ++i)
            {
                float x = i * Width / 208;
                float y = 378 + 5.1f * Sin(.013f * x + .35f * Sin(7 * phase)) + Surface(x, 190, time);
                Pair(mesh, x, 330, x, y, Teal, i == 0);
            }
            Ribbon(mesh, Foam, -232, 755, 354, 19, .5f);
            Ribbon(mesh, Foam, 932, 1920, 354, 20, 1.1f);
            Ribbon(mesh, Foam, -238, 361, 383, 11, 2.2f);
            Ribbon(mesh, Foam, 207, 836, 386, 6.5f, 4.1f);
            Ribbon(mesh, Foam, 871, 1606, 388, 7.4f, 2.1f);
            Ribbon(mesh, Foam, 1363, 1860, 379, 13, 5.2f);
            Ribbon(mesh, Teal, -100, 319, 350, 16, 3.1f);
            Ribbon(mesh, Deep, 211, 623, 369, 13.2f, 5.3f);
            Ribbon(mesh, Deep, 1082, 1417, 367, 17.5f, 1.4f);
            Ribbon(mesh, Teal, 1330, 1832, 348, 16, 4.9f);
            Ribbon(mesh, Foam, 329, 743, 355, 6, 3.9f);
            Ribbon(mesh, Foam, 945, 1289, 348, 5, 1.7f);
            for (int i = 0; i <= 208; ++i)
            {
                float x = i * Width / 208;
                Pair(mesh, x, 330, x, 334 + 1.5f * Sin(x * .01f + 7 * phase)
                     + .42f * Surface(x, -100, time), Foam, i == 0);
            }
            Reflection(mesh);
            Ripples(mesh);
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j <= 160; j++)
                {
                    float x = j * Width / 160;
                    float y = 899 + 26 * Sin(x * .0074f + phase * 4 + i * 2)
                        + 13 * Cos(x * .0112f - phase * 8 + i) + i * 23;
                    float thickness = 12 * Sin(x * .009f - phase * 9 + .4f * i) + 6 * Sin(.022f * x + phase * 6);
                    Pair(mesh, x, y, x, y + thickness, new Color32(36, 165, 170, 14), j == 0);
                }
            }
        }
    }
}
