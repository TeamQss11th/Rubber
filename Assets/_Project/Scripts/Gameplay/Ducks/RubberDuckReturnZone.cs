using UnityEngine;

namespace Rubber.Gameplay.Ducks
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class RubberDuckReturnZone : MonoBehaviour
    {
        [SerializeField] private RubberDuckReturnRegistry registry;

        [SerializeField] private bool experimentalBuoyancy;
        [Header("Experimental pool waves")]
        [SerializeField, Range(0f, .1f)] private float maxWaveSlope = .0195f;
        [SerializeField, Min(0f)] private float waveAmplitude = .014f;
        [SerializeField, Min(.1f)] private float wavePeriod = 2.6f;
        [SerializeField, Min(.1f)] private float waveSpawnInterval = .9f;
        [SerializeField, Min(.1f)] private float wavelength = 3.4f;
        [SerializeField, Range(0f, 1f)] private float farAmplitudeRatio = .35f;
        [SerializeField] private Vector2 waveStrengthRange = new(.7f, 1.3f);

        private readonly PoolWaves fieldWaves = new();
        private Collider zoneCollider;

        public RubberDuckReturnRegistry Registry => registry;

        public void Configure(RubberDuckReturnRegistry returnRegistry) => registry = returnRegistry;

        private void Reset()
        {
            Collider zoneCollider = GetComponent<Collider>();
            zoneCollider.isTrigger = true;
        }

        private void Awake()
        {
            zoneCollider = GetComponent<Collider>();
            if (!zoneCollider.isTrigger)
                Debug.LogError("RubberDuckReturnZone requires a trigger collider.", this);
            if (!registry)
                Debug.LogError("RubberDuckReturnZone requires RubberDuckReturnRegistry.", this);
        }

        private readonly System.Collections.Generic.HashSet<Rigidbody> floated = new();

        private void FixedUpdate()
        {
            floated.Clear();
            if (!experimentalBuoyancy) return;

            fieldWaves.Advance(zoneCollider.bounds.extents, wavelength, wavePeriod, waveSpawnInterval, waveStrengthRange);
        }

        internal void SampleWaves(Vector3 center, Bounds water, out float height, out Vector3 slope)
        {
            fieldWaves.SampleWaves(center, water, wavelength, waveAmplitude, farAmplitudeRatio, maxWaveSlope, out height, out slope);
        }
        // The top of the test pool trigger acts as its water surface.
        private void OnTriggerStay(Collider other)
        {
            var body = other.attachedRigidbody;
            if (!body || body.isKinematic || !floated.Add(body) ||
                !body.TryGetComponent(out RubberDuckInteractable duck) || duck.IsHeld ||
                body.GetComponent<Rubber.World.VillaDuckBuoyancy>()) return;

            duck.EndThrow();
            Bounds water = zoneCollider.bounds;
            if (experimentalBuoyancy)
            {
                if (!duck.IsHovering && body.TryGetComponent(out BoxCollider hull))
                    TestPoolBuoyancy.Apply(body, duck, hull, water, this);
                return;
            }

            float depth = water.max.y - body.position.y;
            if (depth <= 0f) return;
            if (!duck.IsHovering) duck.StabilizeUpright();
            float acceleration = Mathf.Max(0f, duck.LimitBuoyancy(depth / duck.FloatDepth) * Physics.gravity.magnitude
                - body.linearVelocity.y * 12f);
            body.AddForce(Vector3.up * acceleration, ForceMode.Acceleration);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!registry || !other) return;

            RubberDuckInteractable duck = other.GetComponentInParent<RubberDuckInteractable>();
            if (!duck || duck.IsHeld) return;

            duck.EndThrow();
            registry.TryRegister(duck);
        }
    }

    internal sealed class PoolWaves
    {
        private struct Wave
        {
            public Vector2 origin;
            public float radius, strength;
        }

        private const float PulseLength = 1.5f;
        private readonly System.Collections.Generic.List<Wave> waves = new(24);
        private readonly System.Random random = new();
        private float untilNextWave;
        internal void Advance(Vector3 bounds, float wavelength, float wavePeriod,
            float waveSpawnInterval, Vector2 waveStrengthRange)
        {
            Vector2 extents = new Vector2(bounds.x, bounds.z);
            float speed = wavelength / wavePeriod;
            float limit = 2f * extents.magnitude + PulseLength * wavelength;
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                Wave wave = waves[i];
                wave.radius += Time.fixedDeltaTime * speed;
                if (wave.radius > limit) waves.RemoveAt(i);
                else waves[i] = wave;
            }

            untilNextWave -= Time.fixedDeltaTime;
            if (untilNextWave > 0f) return;
            untilNextWave += waveSpawnInterval;
            // Uniform distance along the perimeter, including rectangular pools.
            float edge = (float)random.NextDouble() * (extents.x + extents.y);
            float side = random.Next(2) == 0 ? -1f : 1f;
            Vector2 origin = edge < extents.x
                ? new Vector2(2f * edge - extents.x, side * extents.y)
                : new Vector2(side * extents.x, 2f * (edge - extents.x) - extents.y);
            waves.Add(new Wave
            {
                origin = origin,
                strength = Mathf.Max(0f, Mathf.Lerp(waveStrengthRange.x, waveStrengthRange.y, (float)random.NextDouble()))
            });
        }

        // Sample the surface and its slope once per hull.
        internal void SampleWaves(Vector3 center, Bounds water, float wavelength, float waveAmplitude,
            float farAmplitudeRatio, float maxWaveSlope, out float height, out Vector3 slope)
        {
            height = 0f;
            slope = Vector3.zero;
            if (waveAmplitude <= 0f) return;
            Vector3 local = center - water.center;
            Vector2 extents = new Vector2(water.extents.x, water.extents.z);
            float falloff = (1f - farAmplitudeRatio) / Mathf.Max(.01f, 2f * extents.magnitude);
            foreach (var wave in waves)
            {
                Vector2 delta = new Vector2(local.x, local.z) - wave.origin;
                float distance = delta.magnitude;
                float phase = (wave.radius - distance) / wavelength;
                if (phase <= 0f || phase >= PulseLength) continue;

                // Smooth both ends of each pulse so its height and slope start and end at zero.
                float angle = 2f * Mathf.PI * phase;
                float envelope = .5f * (1f - Mathf.Cos(angle / PulseLength));
                float envelopeRate = .5f * Mathf.Sin(angle / PulseLength) / PulseLength;
                float sin = Mathf.Sin(angle);
                float value = envelope * sin;
                float derivative = (envelope * Mathf.Cos(angle) + envelopeRate * sin) * (2f * Mathf.PI / wavelength);
                float amplitude = waveAmplitude * .85f * wave.strength;
                float strength = amplitude * (1f - distance * falloff);
                height += strength * value * .55f;
                float gradient = -strength * derivative - amplitude * falloff * value;
                slope += new Vector3(delta.x, 0, delta.y) * (gradient / Mathf.Max(.05f, distance));
            }
            slope = Vector3.ClampMagnitude(slope, maxWaveSlope);
        }
    }
}
