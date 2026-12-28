using UnityEngine;

namespace Rubber.World
{
    [DefaultExecutionOrder(110)]
    public sealed class IslandPathLights : MonoBehaviour
    {
        public Material lanternGlass;
        static readonly int Night = Shader.PropertyToID("_IslandNight");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        Material litGlass;
        IslandPeriodLighting periods;
        float lastGlow = -1;

        void Awake()
        {
            // The Night atlas and APV scenario light the surroundings.
            // Only the shared glass emission needs to animate at dusk.
            litGlass = new Material(lanternGlass);
            periods = FindAnyObjectByType<IslandPeriodLighting>();
            litGlass.EnableKeyword("_EMISSION");
            foreach (var mesh in GetComponentsInChildren<MeshRenderer>())
                if (mesh.sharedMaterial == lanternGlass)
                    mesh.sharedMaterial = litGlass;
        }

        void LateUpdate()
        {
            float glow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .85f, Shader.GetGlobalFloat(Night)));
            if(periods && periods.Ready) glow=periods.Outdoor;
            if (lastGlow == glow) return;
            litGlass.SetColor(Emission, new Color(4f, 2.25f, .86f) * glow);
            lastGlow = glow;
        }

        void OnDisable()
        {
            if (!litGlass) return;
            litGlass.SetColor(Emission, Color.black);
            lastGlow = -1;
        }

        void OnDestroy()
        {
            if (litGlass) Destroy(litGlass);
        }
    }
}

