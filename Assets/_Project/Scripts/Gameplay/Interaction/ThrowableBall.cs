using Rubber.Gameplay.Ducks;
using Rubber.World;
using UnityEngine;

namespace Rubber.Gameplay.Interaction
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class ThrowableBall : MonoBehaviour, IInteractable
    {
        private Rigidbody body;
        private SphereCollider shell;
        private PlayerDuckCarrier carrier;
        private Vector3 home;
        private Quaternion homeRotation;
        private bool wet;
        private float nextImpact;
        internal float Radius { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            shell = GetComponent<SphereCollider>();
            Radius = shell.radius * Mathf.Abs(transform.lossyScale.x);
            home = body.position;
            homeRotation = body.rotation;
            // An existing lighting bake can still reference the original static prop.
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
                renderer.lightmapIndex = -1;
        }

        public bool TryInteract(GameObject interactor) =>
            isActiveAndEnabled && !carrier && interactor &&
            interactor.TryGetComponent(out PlayerDuckCarrier hands) && hands.TryPickUpBall(this);

        internal bool BeginCarry(PlayerDuckCarrier hands, Transform anchor)
        {
            if (carrier) return false;
            carrier = hands;
            wet = false;
            shell.enabled = false;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            transform.SetParent(anchor, true);
            transform.localPosition = Vector3.zero;
            return true;
        }

        internal void ReleaseAt(Vector3 position, Vector3 velocity)
        {
            carrier = null;
            transform.SetParent(null, true);
            transform.position = body.position = position;
            body.rotation = transform.rotation;
            shell.enabled = true;
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.Cross(velocity, Vector3.up) * .55f;
        }

        private void FixedUpdate()
        {
            // Leave the original arrangement intact until the first throw.
            if (body.isKinematic || body.IsSleeping()) return;
            if (body.position.y < -50f)
            {
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
                body.position = home;
                body.rotation = homeRotation;
                wet = false;
                return;
            }

            var pool = VillaPoolWater.FindAt(body.position);
            float depth = pool ? pool.Height + Radius - body.position.y : 0f;
            if (depth <= 0f)
            {
                wet = false;
                return;
            }
            // Resist the initial plunge, then settle with the upper part above water.
            var velocity = body.linearVelocity;
            if (!wet && velocity.y < -1f)
                Sfx.Play(velocity.y < -5f ? "duck_in_high" : "duck_in_low", body.position, .42f, .35f);
            wet = true;
            float immersion = Mathf.Min(depth / (.48f * Radius), 4f);
            float drag = Mathf.Min(immersion, 2f);
            var resistance = new Vector3(velocity.x * 3f, velocity.y * 12f, velocity.z * 3f);
            body.AddForce(-Physics.gravity * immersion - resistance * drag, ForceMode.Acceleration);
        }

        private void OnCollisionEnter(Collision hit)
        {
            if (body.isKinematic || wet || Time.time < nextImpact || hit.contactCount == 0) return;
            var contact = hit.GetContact(0);
            float impact = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, contact.normal));
            if (impact < 1f) return;
            nextImpact = Time.time + .1f;
            Sfx.Play("rebound", contact.point, Mathf.Clamp(impact * .065f, .1f, .52f));
        }

        private void OnDestroy()
        {
            if (carrier) carrier.Forget(this);
        }
    }
}
