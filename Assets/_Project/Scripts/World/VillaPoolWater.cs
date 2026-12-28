using UnityEngine;
using System.Collections.Generic;

namespace Rubber.World
{
    // The footprint is sampled from the actual pool interior, not its rectangular bounds.
    public sealed class VillaPoolWater : MonoBehaviour
    {
        static readonly List<VillaPoolWater> pools=new List<VillaPoolWater>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearRegistry(){pools.Clear();}
        void OnEnable(){if(!pools.Contains(this))pools.Add(this);}
        void OnDisable(){pools.Remove(this);}
        public static VillaPoolWater FindAt(Vector3 point)
        {
            foreach(var pool in pools)if(pool&&pool.isActiveAndEnabled&&point.y>=pool.bottom&&pool.Contains(point))return pool;
            return null;
        }
        public Vector2 origin;
        public float cellSize=.1f;
        public int columns,rows;
        public bool[] wetCells;
        public float bottom=-1.9f;
        public Renderer surface;
        [Header("Duck waves")]
        [SerializeField, Min(0f)] float waveAmplitude = .014f;
        [SerializeField, Min(.1f)] float wavePeriod = 2.6f;
        [SerializeField, Min(.1f)] float wavelength = 3.4f;
        [SerializeField, Min(.1f)] float waveSpawnInterval = .9f;
        readonly Rubber.Gameplay.Ducks.PoolWaves waves = new();

        void FixedUpdate()
        {
            if (surface && waveAmplitude > 0)
                waves.Advance(surface.bounds.extents, wavelength, wavePeriod, waveSpawnInterval, new Vector2(.7f, 1.3f));
        }

        internal void SampleWaves(Vector3 center, Bounds bounds, out float height, out Vector3 slope)
        {
            waves.SampleWaves(center, bounds, wavelength, waveAmplitude, .35f, .0195f, out height, out slope);
        }
        static readonly int SceneReflectionId = Shader.PropertyToID("_PoolReflectionIntensity");
        static readonly int LegacyReflectionId = Shader.PropertyToID("_ReflectionStrength");
        MaterialPropertyBlock properties;
        public float Height=>transform.position.y;
        public bool Contains(Vector3 point)
        {
            int x=Mathf.FloorToInt((point.x-origin.x)/cellSize),z=Mathf.FloorToInt((point.z-origin.y)/cellSize);
            return x>=0&&z>=0&&x<columns&&z<rows&&wetCells!=null&&z*columns+x<wetCells.Length&&wetCells[z*columns+x];
        }
        void LateUpdate()
        {
            if (!surface)
                return;

            var material = surface.sharedMaterial;
            if (!material)
                return;

            int reflectionId = material.HasProperty(SceneReflectionId) ? SceneReflectionId : LegacyReflectionId;
            if (!material.HasProperty(reflectionId))
                return;

            properties ??= new MaterialPropertyBlock();
            surface.GetPropertyBlock(properties);
            properties.SetFloat(reflectionId, Mathf.Clamp01(RenderSettings.reflectionIntensity));
            surface.SetPropertyBlock(properties);
        }
    }
}
