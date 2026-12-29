using UnityEngine;

namespace Rubber.Gameplay.Ducks
{
    // Sample only the main body box. Secondary boxes are accessories or heads.
    internal static class TestPoolBuoyancy
    {
        private const int Across = 3, Layers = 5;
        private const float Share = 1f / (Across * Across * Layers);
        private const float WaveTiltScale = 1.2f;

        internal static bool Apply(Rigidbody body, RubberDuckInteractable duck, BoxCollider hull,
            Bounds water, RubberDuckReturnZone pool, Rubber.World.VillaPoolWater villa = null)
        {
            Transform t = hull.transform;
            // Keep the hull's sampling height but balance lift around the local mass center.
            Vector3 localCenter = t.InverseTransformPoint(body.worldCenterOfMass);
            localCenter.y = hull.center.y;
            Vector3 center = t.TransformPoint(localCenter);
            Vector3 dx = t.TransformVector(Vector3.right * (hull.size.x / Across));
            Vector3 dy = t.TransformVector(Vector3.up * (hull.size.y / Layers));
            Vector3 dz = t.TransformVector(Vector3.forward * (hull.size.z / Across));
            float thickness = Mathf.Max(.001f, Mathf.Abs(dx.y) + Mathf.Abs(dy.y) + Mathf.Abs(dz.y));
            float height = dy.magnitude * Layers;
            float liftRatio = duck.LimitBuoyancy(Mathf.Clamp(height / Mathf.Max(.005f, duck.FloatDepth), 1.1f, 4f));
            Vector3 min = water.min, max = water.max;
            float centerWave = 0f;
            Vector3 slope = Vector3.zero;
            if (pool) pool.SampleWaves(center, water, out centerWave, out slope);
            else if (villa) villa.SampleWaves(center, water, out centerWave, out slope);
            bool wet = false;

            for (int x = 0; x < Across; x++)
            for (int y = 0; y < Layers; y++)
            for (int z = 0; z < Across; z++)
            {
                Vector3 point = center + dx * (x - 1) + dy * (y - 2) + dz * (z - 1);
                if (villa)
                {
                    if (!villa.Contains(point)) continue;
                }
                else if (point.x < min.x || point.x > max.x || point.z < min.z || point.z > max.z) continue;
                // Amplify the slope across the hull while preserving the wave height at its center.
                float surface = max.y + centerWave + Vector3.Dot(slope, point - center) * WaveTiltScale;
                float fraction = Mathf.Clamp01(.5f + (surface - point.y) / thickness);
                if (fraction <= 0f) continue;
                wet = true;

                Vector3 velocity = body.GetPointVelocity(point);
                Vector3 drag = new Vector3(5f * velocity.x, 12f * velocity.y, 5f * velocity.z);
                Vector3 acceleration = -Physics.gravity * liftRatio - drag;
                body.AddForceAtPosition(acceleration * (body.mass * Share * fraction), point);
            }

            if (wet && Vector3.Dot(body.rotation * Vector3.up, Vector3.up) < .7f)
                duck.StabilizeUpright();
            return wet;
        }
    }
}
