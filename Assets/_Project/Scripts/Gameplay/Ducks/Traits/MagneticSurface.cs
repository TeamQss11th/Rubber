using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    /// <summary>Marks a metal prop and its child colliders, including props with no renderer.</summary>
    [DisallowMultipleComponent]
    public sealed class MagneticSurface : MonoBehaviour
    {
        private static readonly int Metallic = Shader.PropertyToID("_Metallic");

        internal static bool Matches(Collider collider, int triangle)
        {
            var body = collider.attachedRigidbody;
            if (body && body.TryGetComponent(out RubberDuckInteractable duck)) return duck.IsSteel;
            var marker = collider.GetComponentInParent<MagneticSurface>();
            if (marker) return marker.isActiveAndEnabled;

            // Reuse the villa's submesh-aware impact surface labels. In particular,
            // GlasRailing and the coastal Trail should not count as metal rails.
            string label = SurfaceAudio.Material(collider, triangle);
            if (label.Contains("glass") || label.Contains("glasrailing")) return false;
            if (label.Contains("metal") || label.Contains("steel") || label.Contains("chrome") ||
                label.Contains("grill") || label.Contains("railing") || label.Contains("handrail") ||
                label.StartsWith("iron") || label.Contains(" iron")) return true;

            if (collider is MeshCollider mesh && mesh.sharedMesh && mesh.sharedMesh.subMeshCount > 1)
                return false;
            if (!collider.TryGetComponent(out Renderer renderer)) return false;
            var material = renderer.sharedMaterial;
            return material && material.HasProperty(Metallic) && material.GetFloat(Metallic) >= .5f;
        }
    }
}
