using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class MagnetTrait : DuckTrait, System.IDisposable
    {
        // Keep even an overhead target within normal pickup reach.
        private const float Range = 4.5f;
        private const float Speed = 11f;
        private Collider target;
        private Vector3 localHit;
        private float flightDeadline;
        private FixedJoint joint;
        private RubberDuckInteractable attachedDuck;

        protected override RubberDuckTraitExecution Setup()
        {
            context.Duck.CollisionEntered += OnContact;
            context.Duck.BeforeCarry += Detach;
            return new(true, 0f);
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (!player.TryGetComponent(out PlayerDuckCarrier carrier) || carrier.HeldDuck != context.Duck)
                return TraitInteractionResult.Continue;
            if (!TryAim(carrier.AimRay, out var hit))
            {
                Sfx.Play("deny");
                return TraitInteractionResult.Consumed;
            }

            // Use normal throw clearance, pose and charge cancellation.
            if (carrier.TryLaunchDuck(context.Duck, Speed))
            {
                target = hit.collider;
                localHit = target.transform.InverseTransformPoint(hit.point);
                flightDeadline = Time.time + Range / Speed + .35f;
            }
            return TraitInteractionResult.Consumed;
        }

        private static bool TryAim(Ray ray, out RaycastHit hit)
        {
            const int mask = Physics.DefaultRaycastLayers;
            if (Physics.Raycast(ray, out hit, Range, mask, QueryTriggerInteraction.Ignore) &&
                MagneticSurface.Matches(hit.collider, hit.triangleIndex)) return true;

            // A little aim assistance for thin rails and the small steel duck.
            return Physics.SphereCast(ray, .1f, out hit, Range, mask, QueryTriggerInteraction.Ignore)
                && MagneticSurface.Matches(hit.collider, hit.triangleIndex);
        }

        public override void OnInterval()
        {
            if (!target || !target.enabled || !target.gameObject.activeInHierarchy)
            {
                if (joint) Detach();
                return;
            }
            if (joint) return;
            if (Time.time >= flightDeadline)
            {
                target = null;
                return;
            }

            // Steer the dynamic body so intervening obstacles can still stop it.
            Rigidbody body = context.Rigidbody;
            Vector3 direction = target.transform.TransformPoint(localHit) - body.worldCenterOfMass;
            body.linearVelocity = direction.normalized * Speed;
            body.AddForce(-Physics.gravity, ForceMode.Acceleration);
        }

        private void OnContact(Collision collision)
        {
            if (joint || context.Duck.IsHeld || collision.contactCount == 0) return;
            target = null;
            context.Duck.EndThrow();
            var contact = collision.GetContact(0);
            var other = contact.otherCollider;
            int triangle = -1;
            if (other is MeshCollider mesh && mesh.sharedMesh && mesh.sharedMesh.subMeshCount > 1 &&
                other.Raycast(new Ray(contact.point + .08f * contact.normal, -contact.normal), out var hit, .2f))
                triangle = hit.triangleIndex;
            if (!MagneticSurface.Matches(other, triangle)) return;

            // Pin at the actual contact point, including ordinary drops and throws.
            // A joint lets the magnet move and sink together with the steel duck.
            target = other;
            var connected = other.attachedRigidbody;
            joint = context.Duck.gameObject.AddComponent<FixedJoint>();
            joint.anchor = context.Transform.InverseTransformPoint(contact.point);
            joint.connectedBody = connected;
            if (connected && connected.TryGetComponent(out attachedDuck))
                attachedDuck.BeforeCarry += Detach;
            Sfx.Play("magnet_lock", contact.point, .7f, minDistance: 3f);
        }

        private void Detach()
        {
            target = null;
            if (attachedDuck) attachedDuck.BeforeCarry -= Detach;
            attachedDuck = null;
            if (joint) Object.Destroy(joint);
            joint = null;
        }

        public void Dispose()
        {
            context.Duck.CollisionEntered -= OnContact;
            context.Duck.BeforeCarry -= Detach;
            Detach();
        }
    }
}
