using System.Collections.Generic;
using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class AuraTrait : DuckTrait, System.IDisposable
    {
        private Mesh mantle;

        protected override RubberDuckTraitExecution Setup()
        {
            mantle = BuildMantle();
            var go = new GameObject("Hero Aura");
            go.transform.SetParent(context.Transform, false);
            // Align with the body mesh, excluding the weapon from the model bounds.
            go.transform.localPosition = new Vector3(.0178f, 0f, -.0155f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = float.MaxValue;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.maxParticles = 1;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var shape = ps.shape;
            shape.enabled = false;
            var emission = ps.emission;
            emission.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.mesh = mantle;
            renderer.sharedMaterial = Resources.Load<Material>("HeroMantle");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            ps.Emit(1);
            return new(false, -1f);
        }

        private static Mesh BuildMantle()
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            // UVs stay attached to the duck. X is height or distance along a bolt.
            void Point(Vector3 p, float progress, float phase)
            {
                vertices.Add(p);
                uv.Add(new Vector2(progress, phase));
            }

            const int count = 38;
            for (int i = 0; i < count; i++)
            {
                float a = i * (2f * Mathf.PI / count);
                var outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = Vector3.Cross(Vector3.up, outward);
                float front = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, 1f, outward.z));
                float height = Mathf.Lerp(.32f, .096f, front)
                    * (1f + .18f * Mathf.Sin(i * 2.4f) + .1f * Mathf.Cos(i * 4.1f));
                float phase = 2f * Mathf.Sin(3f * a) + Mathf.Cos(7f * a);
                int k = vertices.Count;
                void Row(float y, float radius, float width)
                {
                    Vector3 center = outward * radius + Vector3.up * (.004f + height * y);
                    Point(center - side * width, y, phase);
                    Point(center + side * width, y, phase);
                }
                Row(0, .119f, .017f);
                Row(.25f, .151f, .021f);
                Row(.56f, .172f, .013f);
                Point(outward * (.19f + .014f * Mathf.Sin(i)) + side * .012f +
                      Vector3.up * height, 1f, phase);
                indices.AddRange(new[]{ k,k+1,k+2, k+2,k+1,k+3, k+2,k+3,k+4,
                    k+4,k+3,k+5, k+4,k+5,k+6 });
            }

            // A branch inherits the trunk's travel time at its fork.
            void Bolt(float phase, float start, float end, params Vector3[] path)
            {
                float length = 0f;
                for (int j = 1; j < path.Length; j++)
                    length += Vector3.Distance(path[j-1], path[j]);
                float distance = 0f;
                for (int j = 0; j < path.Length; j++)
                {
                    if (j > 0) distance += Vector3.Distance(path[j-1], path[j]);
                    float progress = Mathf.Lerp(start, end, distance / length);
                    float width = Mathf.Lerp(.0055f, .0026f, progress);
                    Vector3 tangent = (path[Mathf.Min(j+1, path.Length-1)] - path[Mathf.Max(j-1, 0)]).normalized;
                    Vector3 right = Vector3.Cross(tangent, Vector3.forward).normalized;
                    Vector3 up = Vector3.Cross(right, tangent);
                    const int sides = 6;
                    int k = vertices.Count;
                    for (int n = 0; n < sides; n++)
                    {
                        float angle = n * 2f * Mathf.PI / sides;
                        var offset = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * width;
                        Point(path[j] + offset, 2f + progress, phase);
                        if (j == 0) continue;
                        int u = k + n, v = k + (n + 1) % sides;
                        indices.AddRange(new[]{ u-sides,v-sides,u, u,v-sides,v });
                    }
                }
            }
            foreach (int sign in new[] { -1, 1 })
            {
                Vector3 P(float x, float y, float z) => new Vector3(sign*x, y, sign*z);
                float phase = sign < 0 ? 0f : .48f;
                var fork = P(.174f,.294f,.012f);
                Bolt(phase, 0, .56f, P(.125f,.055f,.065f), P(.192f,.163f,.035f),
                    P(.15f,.182f,.03f), P(.191f,.258f,.05f), fork);
                Bolt(phase, .56f, 1, fork, P(.21f,.365f,-.03f), P(.183f,.38f,-.06f),
                    P(.206f,.438f,-.08f), P(.192f,.47f,-.095f));
                Bolt(phase, .56f, .88f, fork, P(.219f,.324f,.05f),
                    P(.238f,.32f,.063f), P(.276f,.37f,.076f));
            }
            var mesh = new Mesh { name = "Hero Aura" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.up * .17f, Vector3.one * .6f);
            return mesh;
        }
        public void Dispose() => Object.Destroy(mantle);
    }
}
