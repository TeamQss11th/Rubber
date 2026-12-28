using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Rubber.World
{
    [RequireComponent(typeof(BeachVillaDarkNight)), DefaultExecutionOrder(100)]
    public sealed class IslandDayCycle : MonoBehaviour
    {
        [Range(0,24)] public float hour = 16.13f;
        [Tooltip("Full cycle in seconds. Morning, daylight, sunset and night share it in an 8:15:10:7 ratio.")]
        [Min(30)] public float daySeconds = 2400;
        public bool running = true;
        [Range(.3f,2)] public float sunRadius = .85f;
        [Range(0,2)] public float halo = 1;
        public Shader skyShader;
        public Light sun;
        BeachVillaDarkNight night;
        IslandPeriodLighting periods;
        Material sky;
        float lastDay = 16.13f;
        double cycleMinute;
        float previousHour = float.NaN;
        Quaternion originalRotation;
        float originalStrength, originalFog;
        Light[] lamps;
        Material bulb;
        static readonly int Night = Shader.PropertyToID("_IslandNight");
        static readonly int Moon = Shader.PropertyToID("_IslandMoon");

        void Start()
        {
            night = GetComponent<BeachVillaDarkNight>();
            periods = GetComponent<IslandPeriodLighting>();
            originalRotation = sun.transform.rotation;
            originalStrength = sun.shadowStrength;
            originalFog = RenderSettings.fogDensity;
            sky = new Material(skyShader) { hideFlags = HideFlags.DontSave };
            // Positions below the pavilion, pool shades and the changing room soffit.
            Vector3[] mounts = {
                new(-26.65f,3.52f,1.56f), new(-15.44f,3.04f,21.26f),
                new(-19.44f,3.04f,21.26f), new(-22.93f,3.04f,21.2f),
                new(-30.32f,3.85f,20.9f)
            };
            lamps=new Light[mounts.Length];
            bulb=new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags=HideFlags.DontSave };
            for(int i=0;i<mounts.Length;i++)
            {
                var globe=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                globe.name="Pool pendant";
                globe.transform.SetParent(transform);
                globe.transform.position=mounts[i];
                globe.transform.localScale=Vector3.one*.19f;
                globe.GetComponent<Collider>().enabled=false;
                var renderer=globe.GetComponent<Renderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.sharedMaterial=bulb;
                if(periods && periods.Ready) continue;
                lamps[i]=globe.AddComponent<Light>();
                lamps[i].type=LightType.Point;
                lamps[i].color=new Color(1,.68f,.37f);
                lamps[i].range=6;
            }
            Apply();
        }

        void Update()
        {
            if (Time.timeScale == 0) return;
            if (running)
            {
                // Accumulate in double precision, even through midnight. The inspector
                // and time shortcuts can still seek directly to any solar hour.
                if (hour != previousHour) cycleMinute = MinuteAtHour(hour);
                cycleMinute = (cycleMinute + Time.deltaTime * 40.0 / Mathf.Max(30, daySeconds)) % 40;
                hour = (float)SolarHour(cycleMinute) % 24f;
                previousHour = hour;
            }
            var k = Keyboard.current;
            if (k != null && Application.isFocused)
            {
                if (k.digit1Key.wasPressedThisFrame) hour = 7.3f;
                if (k.digit2Key.wasPressedThisFrame) hour = 12;
                if (k.digit3Key.wasPressedThisFrame) hour = 17.35f;
                if (k.digit4Key.wasPressedThisFrame) hour = 22;
                if (k.nKey.wasPressedThisFrame)
                {
                    if (hour>=6 && hour<18) { lastDay=hour; hour=22; }
                    else hour=lastDay;
                }
                if (k.tKey.wasPressedThisFrame) running=!running;
            }
            Apply();
        }

        // One reference cycle is 40 minutes from 05:00 to the following 05:00.
        // Hermite segments share rates (solar hours/minute) at both ends so
        // neither sun nor shadow velocity jumps when the lighting period changes.
        static double SolarHour(double minute)
        {
            if (minute < 8)  return Segment(minute,      8,  5, 10, .8, .5);
            if (minute < 23) return Segment(minute - 8, 15, 10, 16, .5, .37);
            if (minute < 33) return Segment(minute - 23,10, 16, 19.5, .37, .52);
            return Segment(minute - 33, 7, 19.5, 29, .52, .8);
        }

        static double Segment(double elapsed, double length, double from, double to, double startRate, double endRate)
        {
            double t = elapsed / length;
            return from + (to - from) * t * t * (3 - 2 * t)
                + length * t * (1 - t) * ((1 - t) * startRate - t * endRate);
        }

        static double MinuteAtHour(float value)
        {
            double target = Mathf.Repeat(value, 24);
            if (target < 5) target += 24;
            double lo = 0, hi = 40;
            for (int i = 0; i < 32; ++i)
            {
                double mid = (lo + hi) * .5;
                if (SolarHour(mid) < target) lo = mid;
                else hi = mid;
            }
            return (lo + hi) * .5;
        }

        static float Ease(float a,float b,float v) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));

        void Apply()
        {
            // Tilt a circular orbit so 16:08 matches the original Apricot sun.
            float phase=(hour-12)*Mathf.PI/12;
            float tilt=69*Mathf.Deg2Rad;
            var dir=new Vector3(-Mathf.Sin(phase),Mathf.Cos(phase)*Mathf.Sin(tilt),Mathf.Cos(phase)*Mathf.Cos(tilt));
            float y=dir.y, day=Ease(-.23f,.12f,y), high=Ease(.44f,.93f,y);
            float warm=Ease(0,.43f,y);
            bool morning=hour<12;
            night.SetNight(y<-.12f);
            if(periods) periods.Apply(hour);
            sun.enabled=true;
            sun.transform.rotation=Quaternion.LookRotation(y>=0 ? -dir : dir);
            sun.intensity=y>=0 ? Ease(0,.23f,y)*Mathf.Lerp(2.35f,1.95f,high) : .22f*Ease(0,.32f,-y);
            sun.shadowStrength=Mathf.Lerp(.58f,.96f,Ease(0,.28f,y));
            sun.color=y<0 ? new Color(.58f,.72f,1) :
                Color.Lerp(Color.Lerp(new Color(1,.47f,.24f),morning ? new Color(1,.84f,.7f) : new Color(1,.766f,.675f),warm),
                           new Color(1,.945f,.865f),high);

            Color Tint(Color dark,Color dawn,Color afternoon,Color noon) =>
                Color.Lerp(dark,Color.Lerp(morning ? dawn : afternoon,noon,high),day);
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientIntensity=1;
            RenderSettings.ambientSkyColor=Tint(new(.14f,.18f,.31f),new(.58f,.53f,.6f),new(.51f,.411f,.47f),new(.57f,.65f,.75f));
            RenderSettings.ambientEquatorColor=Tint(new(.11f,.13f,.23f),new(.5f,.39f,.34f),new(.46f,.28f,.29f),new(.53f,.46f,.46f));
            RenderSettings.ambientGroundColor=Tint(new(.07f,.07f,.13f),new(.43f,.32f,.27f),new(.42f,.25f,.2f),new(.52f,.395f,.31f));
            RenderSettings.reflectionIntensity=Mathf.Lerp(.09f,1,day);
            RenderSettings.fogDensity=Mathf.Lerp(.008f,.006f,warm)-high*.003f;
            RenderSettings.fogColor=Tint(new(.08f,.12f,.23f),new(1,.85f,.72f),new(.93f,.79f,.71f),new(.72f,.87f,.95f));
            if (RenderSettings.skybox!=sky) RenderSettings.skybox=sky;
            sky.SetVector("_Solar",new Vector4(dir.x,dir.y,dir.z,morning?1:0));
            sky.SetVector("_Light",new Vector4(day,high,sunRadius*Mathf.Deg2Rad,halo));
            float amber=periods && periods.Ready ? periods.Outdoor : 1-Ease(-.09f,.22f,y);
            foreach(var lamp in lamps)
            {
                if(!lamp)continue;
                lamp.gameObject.SetActive(amber>.001f);
                lamp.intensity=amber*5.8f;
            }
            bulb.SetColor("_BaseColor",new Color(2.8f,1.5f,.72f)*amber);
            Shader.SetGlobalFloat(Night,1-day);
            Shader.SetGlobalVector(Moon,-dir);
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(Night,0);
            Shader.SetGlobalVector(Moon,Vector4.zero);
            if (bulb) Destroy(bulb);
            if (!sky) return;
            if (sun) { sun.transform.rotation=originalRotation; sun.shadowStrength=originalStrength; }
            RenderSettings.fogDensity=originalFog;
            Destroy(sky);
        }
    }
}
