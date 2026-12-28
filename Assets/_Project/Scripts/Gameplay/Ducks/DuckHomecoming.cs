using System.Collections;
using System.Linq;
using Rubber.World;
using UnityEngine;

namespace Rubber.Gameplay.Ducks
{
    internal static class DuckHomecoming
    {
        public static IEnumerator Sparkles(RubberDuckReturnRegistry registry)
        {
            var last = registry.LastReturned;
            if (!last) yield break;
            Vector3 origin = last.transform.position;
            var ducks = Object.FindObjectsByType<VillaDuckReturn>()
                .Where(d => d.registry == registry && d.GetComponent<RubberDuckInteractable>().IsReturned)
                .OrderBy(d => (d.transform.position - origin).sqrMagnitude).ToArray();
            yield return Wave(registry.transform, origin, ducks.Length, i =>
            {
                var duck = ducks[i];
                if (!duck || duck.GetComponent<RubberDuckInteractable>().IsHeld) return null;
                var center = duck.transform.position;
                var pool = VillaPoolWater.FindAt(center);
                if (!pool || center.y > pool.Height + 1f) return null;
                return center;
            });
        }

#if UNITY_EDITOR
        public static IEnumerator Preview(Transform parent, Transform camera, int count)
        {
            // A short fan in front of the camera, even when both pools are empty.
            var origin = camera.position + camera.forward * 2.5f - camera.up * .6f;
            var right = camera.right;
            var forward = camera.forward;
            return Wave(parent, origin, count, i =>
                origin + right * (Mathf.Sin(i * 2.4f) * i * .09f) + forward * (i * .08f));
        }
#endif

        private static IEnumerator Wave(Transform parent, Vector3 origin, int count, System.Func<int, Vector3?> sample)
        {
            if (count == 0) yield break;
            // A single world-space emitter for both pools. The last duck starts the wave.
            var emitter = new GameObject("Homecoming glints");
            emitter.transform.SetParent(parent, false);
            emitter.transform.position = origin;
            var ps = emitter.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = count * 8 + 12;
            main.gravityModifier = .055f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0, 0), new Keyframe(.21f, 1), new Keyframe(.64f, .58f), new Keyframe(1, 0)));
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Resources.Load<Material>("DuckParticles");
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_HomecomingGlint", 1f);
            renderer.SetPropertyBlock(properties);
            ps.Play();
            Object.Destroy(emitter, 4.5f);
            float start = Time.time;
            for (int i = 0; i < count; i++)
            {
                while (Time.time - start < .12f + 1.55f * i / count) yield return null;
                if (sample(i) is not Vector3 center) continue;
                for (int j = 0; j < (i == 0 ? 20 : 8); j++)
                {
                    float a = i + j * 2.4f;
                    var outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    ps.Emit(new ParticleSystem.EmitParams
                    {
                        position = center + outward * .18f + Vector3.up * .14f,
                        velocity = outward * (.12f + .085f * (j % 4)) + Vector3.up * (.48f + .125f * (j % 6)),
                        startLifetime = 1.15f + .16f * (j % 5),
                        startSize = .10f + .04f * (j % 3),
                        startColor = j % 3 == 0 ? new Color32(255, 254, 200, 255) : new Color32(255, 193, 65, 255)
                    }, 1);
                }
            }
        }
    }
}
