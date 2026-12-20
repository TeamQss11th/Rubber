using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Rubber.EditorTools
{
    // The villa basins are star-shaped. Slice the visible tiles at water height,
    // then take the first wall in each direction. Physics keeps its original grid.
    internal static class VillaPoolWaterline
    {
        const int Samples = 1024;
        // A narrow overlap hides sub-pixel seams at tile joints behind the coping.
        const float Overlap = .025f;

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);

        static List<(Vector2 a, Vector2 b)> Slice(Bounds bounds, float height)
        {
            var result = new List<(Vector2, Vector2)>();
            bounds.Expand(new Vector3(1, .01f, 1));
            foreach (var filter in Object.FindObjectsByType<MeshFilter>())
            {
                string name = filter.name.ToLowerInvariant();
                if (!name.StartsWith("pool straight top") && !name.StartsWith("pool corner top") &&
                    name != "swimming pool steps floor") continue;
                if (filter.gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) continue;
                if (!filter.TryGetComponent<Renderer>(out var renderer) || !renderer.bounds.Intersects(bounds)) continue;

                var mesh = filter.sharedMesh;
                var points = mesh.vertices.Select(filter.transform.TransformPoint).ToArray();
                var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector2? start = null;
                    for (int j = 0; j < 3; j++)
                    {
                        Vector3 a = points[indices[i+j]], b = points[indices[i+(j+1)%3]];
                        if ((a.y > height) == (b.y > height)) continue;
                        var hit = XZ(Vector3.Lerp(a, b, (height - a.y) / (b.y - a.y)));
                        if (start.HasValue) result.Add((start.Value, hit));
                        else start = hit;
                    }
                }
            }
            return result;
        }

        public static void BuildBackPool(Mesh mesh, Transform surface)
        {
            // Fixed centre of the back pool in the Modern Villa layout.
            float height = surface.position.y;
            var bounds = new Bounds(new Vector3(-6.6f, height, 26.5f), new Vector3(14, 0, 7.2f));
            var center = XZ(bounds.center);
            var edges = Slice(bounds, height);
            var vertices = new Vector3[Samples + 1];
            Vector3 Local(Vector2 xz) => surface.InverseTransformPoint(new Vector3(xz.x, height, xz.y));
            vertices[0] = Local(center);
            for (int i = 0; i < Samples; i++)
            {
                float angle = i * 2 * Mathf.PI / Samples;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float distance = float.PositiveInfinity;
                foreach (var (a,b) in edges)
                {
                    var edge = b - a;
                    float denom = Cross(dir, edge);
                    if (Mathf.Abs(denom) < 1e-7f) continue;
                    float u = Cross(a - center, dir) / denom;
                    if (u < -.0001f || u > 1.0001f) continue;
                    float d = Cross(a - center, edge) / denom;
                    if (d > 0) distance = Mathf.Min(distance, d);
                }
                if (float.IsInfinity(distance)) throw new InvalidOperationException("Back pool wall missing at sample " + i);
                vertices[i+1] = Local(center + dir * (distance + Overlap));
            }
            var indices = new int[Samples * 3];
            for (int i = 0; i < Samples; i++)
            {
                int next = (i + 1) % Samples + 1;
                if (Vector3.Distance(vertices[i+1], vertices[next]) > .18f)
                    throw new InvalidOperationException("Discontinuous pool boundary at sample " + i);
                indices[3*i + 1] = next;
                indices[3*i + 2] = i + 1;
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
