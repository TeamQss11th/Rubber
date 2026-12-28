using System.Collections.Generic;
using UnityEngine;

// The island paths and pool deck share collision with the ground below them.
// Index their visible top faces once, without adding colliders to the scene.
internal sealed class WalkwayFinishes
{
    const float Joint = .014f;
    readonly Dictionary<Vector2Int, List<int>> cells = new();
    readonly List<Face> faces = new();

    readonly struct Face
    {
        public readonly Vector3 a, b, c;
        public readonly string surface;

        public Face(Vector3 a, Vector3 b, Vector3 c, string surface)
        {
            this.a = a;
            this.b = b;
            this.c = c;
            this.surface = surface;
        }

        // Signed XZ edge distances double as weights for the surface height.
        static float Edge(Vector3 a, Vector3 b, Vector3 point)
        {
            return (b.z - a.z) * (point.x - a.x) - (b.x - a.x) * (point.z - a.z);
        }

        // Limit seam tolerance to the segment. Extending the edge line past a
        // plank's narrow corner would bleed wood across the adjacent stone trim.
        static bool Outside(float weight, Vector3 from, Vector3 to, Vector3 point)
        {
            if (weight >= 0) return false;
            var edge = new Vector2(to.x - from.x, to.z - from.z);
            var offset = new Vector2(point.x - from.x, point.z - from.z);
            if (weight * weight > Joint * Joint * edge.sqrMagnitude) return true;
            float t = Mathf.Clamp01(Vector2.Dot(offset, edge) / edge.sqrMagnitude);
            return (offset - edge * t).sqrMagnitude > Joint * Joint;
        }

        public bool TryHeight(Vector3 point, out float y)
        {
            y = 0;
            float u = Edge(b, c, point), v = Edge(c, a, point), w = Edge(a, b, point);
            if (Outside(u, b, c, point) || Outside(v, c, a, point) || Outside(w, a, b, point))
                return false;
            y = (u*a.y + v*b.y + w*c.y) / (u+v+w);
            return true;
        }
    }

    public WalkwayFinishes()
    {
        var terrace = GameObject.Find("Villa terraces - limestone and timber");
        if (!terrace) return;
        foreach (var filter in terrace.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = filter.sharedMesh;
            if (!mesh || !mesh.isReadable || !filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled)
                continue;
            var materials = renderer.sharedMaterials;
            var vertices = mesh.vertices;
            var world = filter.transform.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = world.MultiplyPoint3x4(vertices[i]);
            for (int part = 0; part < Mathf.Min(materials.Length, mesh.subMeshCount); part++)
            {
                if (!materials[part]) continue;
                string surface = materials[part].name switch
                {
                    "SunwashedTeak" => "deck",
                    "Warm limestone" => "lime",
                    "TrailSlate" => "shale",
                    _ => null // Skip the solid underlay between boards.
                };
                if (surface == null) continue;
                var indices = mesh.GetTriangles(part);
                for (int i = 0; i < indices.Length; i += 3)
                    Add(vertices[indices[i]], vertices[indices[i+1]], vertices[indices[i+2]], surface);
            }
        }
    }

    static Vector2Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));

    void Add(Vector3 a, Vector3 b, Vector3 c, string surface)
    {
        var normal = Vector3.Cross(b-a, c-a);
        if (normal.y <= 1e-7f || normal.y * normal.y < .4f * normal.sqrMagnitude) return;
        var min = Cell(Vector3.Min(a, Vector3.Min(b,c)) - Vector3.one * Joint);
        var max = Cell(Vector3.Max(a, Vector3.Max(b,c)) + Vector3.one * Joint);
        int index = faces.Count;
        faces.Add(new Face(a,b,c,surface));
        for (int x = min.x; x <= max.x; x++)
        for (int z = min.y; z <= max.y; z++)
        {
            var cell = new Vector2Int(x,z);
            if (!cells.TryGetValue(cell, out var bucket)) cells[cell] = bucket = new List<int>();
            bucket.Add(index);
        }
    }

    public string At(Vector3 contact, float maxRise)
    {
        if (!cells.TryGetValue(Cell(contact), out var bucket)) return null;
        string result = null;
        float top = contact.y - Joint;
        foreach (int index in bucket)
        {
            var face = faces[index];
            if (!face.TryHeight(contact, out var y) || y < top || y > contact.y + maxRise) continue;
            top = y;
            result = face.surface;
        }
        return result;
    }
}
