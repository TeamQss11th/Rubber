using UnityEngine;
using UnityEngine.Rendering;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class EmberVolume : MonoBehaviour
    {
        private static readonly int Drift = Shader.PropertyToID("_Drift");
        private Material material;
        private Rigidbody body;
        private Vector3 filteredVelocity;

        internal void Initialize(Rigidbody duck)
        {
            body = duck;
            material = new Material(Resources.Load<Shader>("EmberDuck"));
            material.SetTexture("_Flow", Resources.Load<Texture3D>("EmberFlow"));
            gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var mesh = gameObject.AddComponent<MeshRenderer>();
            mesh.sharedMaterial = material;
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            mesh.receiveShadows = false;
            mesh.lightProbeUsage = LightProbeUsage.Off;
            mesh.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mesh.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        private void LateUpdate()
        {
            Vector3 target = body.isKinematic ? Vector3.zero : body.linearVelocity;
            filteredVelocity = Vector3.Lerp(filteredVelocity, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            var local = transform.InverseTransformDirection(filteredVelocity);
            material.SetVector(Drift, Vector3.ClampMagnitude(local * .013f, .06f));
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
