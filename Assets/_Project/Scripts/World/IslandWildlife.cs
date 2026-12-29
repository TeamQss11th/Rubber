using System.Collections.Generic;
using UnityEngine;

namespace Rubber.World
{
    [DisallowMultipleComponent, RequireComponent(typeof(IslandDayCycle))]
    public sealed class IslandWildlife : MonoBehaviour
    {
        IslandDayCycle cycle;
        WildlifeBatch wings, lights;
        Camera view;
        readonly Plane[] planes = new Plane[6];
        IReadOnlyList<Vector3> clearings = System.Array.Empty<Vector3>();
        public int ClearingCount => clearings.Count;
        public int VisibleGulls { get; private set; }
        public int VisibleButterflies { get; private set; }
        public int VisibleFireflies { get; private set; }

        void Start()
        {
            cycle = GetComponent<IslandDayCycle>();
            var shader = Resources.Load<Shader>("IslandWildlife");
            if (!shader)
            {
                Debug.LogError("Missing IslandWildlife shader.", this);
                enabled = false;
                return;
            }
            wings = new WildlifeBatch(shader, false);
            lights = new WildlifeBatch(shader, true);
            foreach (var grass in FindObjectsByType<GrassMeadow>())
            {
                if (grass.gameObject.scene != gameObject.scene || !grass.gameplay || !grass.islandSurface) continue;
                clearings = grass.ButterflyClearings;
                break;
            }
        }

        void OnDestroy()
        {
            wings?.Release();
            lights?.Release();
        }

        // Same first submesh as IslandLawn. Sample once, never a ray per insect per frame.
        internal static List<Vector3> FindClearings(MeshCollider lawn)
        {
            var clearings = new List<Vector3>();
            var bounds = lawn.bounds;
            int end = (int)lawn.sharedMesh.GetIndexCount(0)/3;
            var random = new System.Random(2251);
            float Offset() => ((float)random.NextDouble()-.5f)*4.8f;
            for (float x=bounds.min.x+3; x<bounds.max.x; x+=7)
            for (float z=bounds.min.z+3; z<bounds.max.z; z+=7)
            {
                Vector3 origin = new(x+Offset(),bounds.max.y+20,z+Offset());
                if (!Physics.Raycast(origin,Vector3.down,out var hit,bounds.size.y+21,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider!=lawn || hit.triangleIndex<0 || hit.triangleIndex>=end || hit.normal.y<.985f) continue;
                // Reserve the whole flight pocket, including room beside trunks and walls.
                if (Physics.CheckBox(hit.point+Vector3.up*1.15f,new Vector3(1.36f,.8f,1.36f),
                    Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                clearings.Add(hit.point);
            }
            return clearings;
        }

        static float Ease(float from, float to, float x) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,x));

        void LateUpdate()
        {
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            if (!view || !cycle) return;
            GeometryUtility.CalculateFrustumPlanes(view,planes);
            VisibleGulls = VisibleButterflies = VisibleFireflies = 0;
            float sun = 12-Mathf.Abs(12-cycle.hour);
            float gulls = Ease(4.95f,6.2f,sun);
            float butterflies = Ease(5.9f,7.4f,sun);
            float fireflies = Ease(6.45f,5.2f,sun);

            if (gulls>0)
            {
                // Offshore circuits along the west cliffs, east beach and south and north headlands.
                Flock(new(-94,12,3), 19,67, 0, .122f, 3, gulls);
                Flock(new(102,9,23), 12,39, 2.3f,-.175f, 2, gulls);
                Flock(new(0,11,-125), 55,14, 1.3f,.14f, 3, gulls);
                Flock(new(-3,14,127), 52,14, 4.6f,-.135f, 2, gulls);
                Flock(new(63,8,-57), 10,23, .6f,-.213f, 2, gulls);
            }

            var eye = view.transform.position;
            for (int i=0; i<clearings.Count; i++)
            {
                var at = clearings[i];
                float d2 = (eye-at).sqrMagnitude;
                if (d2>28*28 || !GeometryUtility.TestPlanesAABB(planes,
                    new Bounds(at+Vector3.up,new Vector3(3.4f,2.5f,3.4f)))) continue;
                float fade = Ease(28,15,Mathf.Sqrt(d2));
                if (butterflies>0) Flutter(at,i,fade*butterflies);
                if (fireflies>0) Glow(at,i,fade*fireflies);
            }

            wings.Draw(view);
            lights.Draw(view);
        }

        void Flock(Vector3 center, float width, float depth, float start, float rate, int count, float opacity)
        {
            float phase = start + Time.time*rate;
            float turn = Mathf.Sign(rate);
            for (int i=0; i<count; i++)
            {
                float seed = center.x*.621f + i*7.14f;
                float a = phase + i*.135f + .032f*Mathf.Sin(Time.time*.38f+seed);
                float x = Mathf.Cos(a), z = Mathf.Sin(a);
                float wave = Time.time*.4f + seed;
                float height = i*1.53f + 1.65f*Mathf.Sin(wave) + .65f*Mathf.Cos(3*a);
                Vector3 p = center + new Vector3(x*(width+1.9f*i),height,z*(depth+1.9f*i));
                if (!GeometryUtility.TestPlanesAABB(planes,new Bounds(p,Vector3.one*2.6f))) continue;
                float fade = opacity * Ease(155,105,Vector3.Distance(view.transform.position,p));
                if (fade<.01f) continue;

                var tangent = new Vector3(-width*z,0,depth*x);
                float bank = turn * Mathf.Lerp(32,6,Mathf.InverseLerp(10,50,tangent.magnitude));
                var heading = turn*tangent.normalized + Vector3.up*(.11f*Mathf.Cos(wave));
                var rotation = Quaternion.LookRotation(heading)*Quaternion.Euler(0,0,bank);
                // Alternate a few strokes with a long glide; wrists trail the downstroke.
                float effort = Ease(.37f,.89f,Mathf.Sin(Time.time*.85f+seed));
                float beat = Time.time*(16.3f+i*.35f)+seed;
                float shoulder = .21f+.043f*Mathf.Sin(wave)+effort*.63f*Mathf.Sin(beat);
                float tip = -.18f+.055f*Mathf.Sin(wave+.6f)+effort*.93f*Mathf.Sin(beat-.65f);
                wings.Gull(p,rotation,1.04f+.12f*Mathf.Cos(seed),shoulder,tip,fade);
                VisibleGulls++;
            }
        }

        static readonly Color[] Petals =
        {
            new(.98f,.52f,.073f), new(.26f,.69f,.81f), new(.99f,.89f,.47f), new(.98f,.34f,.19f)
        };

        void Flutter(Vector3 at, int index, float opacity)
        {
            float seed = index*2.389f;
            float t = Time.time;
            var a = seed + t*(.65f+.23f*Mathf.Sin(seed))+.22f*Mathf.Sin(t*1.31f+seed);
            float beat = t*(33+5*Mathf.Sin(seed)) + seed;
            float h = 1.03f+.34f*Mathf.Sin(1.93f*a)+.09f*Mathf.Sin(t*3.1f+seed)+.017f*Mathf.Sin(beat);
            var p = at + new Vector3(1.19f*Mathf.Cos(a),h,.75f*Mathf.Sin(a)+.33f*Mathf.Cos(a*2+seed));
            float near = Ease(.33f,1.02f,Vector3.Distance(p,view.transform.position));
            if (near*opacity<.01f) return;
            var heading = new Vector3(-1.19f*Mathf.Sin(a),.32f*Mathf.Cos(1.93f*a),
                .75f*Mathf.Cos(a)-.66f*Mathf.Sin(a*2+seed));
            var pose = Quaternion.LookRotation(heading)*Quaternion.Euler(-12,0,18*Mathf.Sin(2*a));
            float angle = .51f+(.47f+.22f*Mathf.Cos(a*4))*Mathf.Sin(beat);
            wings.Butterfly(p,pose,.097f+.017f*Mathf.Cos(seed),angle,opacity*near,Petals[index%Petals.Length]);
            VisibleButterflies++;
        }

        void Glow(Vector3 at, int index, float opacity)
        {
            for (int j=0; j<3; j++)
            {
                float seed = index*2.62f+j*2.09f;
                float t = Time.time*(.62f+.16f*Mathf.Sin(seed));
                var p = at + new Vector3(1.21f*Mathf.Sin(t+seed),1+.45f*Mathf.Cos(t*1.24f+seed),
                    1.12f*Mathf.Cos(t*.76f+seed));
                float pulse = Ease(-.31f,.97f,Mathf.Sin(t*2.3f+seed*4));
                float brightness = opacity * (.072f+.91f*pulse)
                    * Ease(.28f,1.1f,Vector3.Distance(p,view.transform.position));
                if (brightness<.01f) continue;
                lights.Firefly(p,view.transform.rotation,.145f+.055f*pulse,brightness,
                    new Color(.81f+.16f*Mathf.Cos(seed),.95f,.19f));
                VisibleFireflies++;
            }
        }
    }
}
