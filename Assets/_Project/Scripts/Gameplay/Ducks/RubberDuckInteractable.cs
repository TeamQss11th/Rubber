using Rubber.Gameplay.Interaction;
using UnityEngine;

namespace Rubber.Gameplay.Ducks
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RubberDuckInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private RubberDuckData data;

        private Rigidbody body;
        private Collider[] duckColliders;
        private bool[] colliderWasEnabled;
        private PlayerDuckCarrier carrier;
        private RigidbodyInterpolation releasedInterpolation;
        private bool isReturned;

        public bool IsHeld => carrier;
        public bool IsReturned => isReturned;
        internal float FloatDepth { get; set; } = .045f;
        internal bool IsHovering { get; set; }
        internal float HoverThrust { get; set; }
        internal bool IsSteel { get; set; }
        internal bool IsSlippery { get; set; }
        internal bool JetPowered { get; set; }
        internal float CarrySpeedMultiplier { get; set; } = 1f;
        internal bool BackwardOnly { get; set; }
        public RubberDuckData Data => data;

        // Lift is expressed as a multiple of weight. Even fully submerged, steel
        // displaces only about 1/8 of its weight in water.
        internal float LimitBuoyancy(float lift) => IsSteel ? Mathf.Min(.125f, lift) : lift;

        public void Configure(RubberDuckData duckData) => data = duckData;

        private void Awake() => body = GetComponent<Rigidbody>();

        internal void StabilizeUpright()
        {
            if (IsHeld || body.isKinematic) return;
            if (data && !data.UseUprightStabilization) return;

            Vector3 up = body.rotation * Vector3.up;
            Vector3 axis = Vector3.Cross(up, Vector3.up);
            float sin = axis.magnitude;
            float angle = Mathf.Atan2(sin, up.y);
            // At exactly 180 degrees either horizontal axis can start the recovery.
            axis = sin > .0001f ? axis / sin : Vector3.right;
            if (sin <= .0001f && up.y > 0f) angle = 0f;

            // Keep yaw free, damping only pitch and roll.
            Vector3 tiltVelocity = Vector3.ProjectOnPlane(body.angularVelocity, Vector3.up);
            float spring = IsHovering ? 100f : 49f;
            float damping = IsHovering ? 19f : 11f;
            float maxAcceleration = IsHovering ? 60f : 32f;
            Vector3 correction = axis * Mathf.Min(angle * spring, maxAcceleration);
            body.AddTorque(correction - tiltVelocity * damping, ForceMode.Acceleration);
        }

        private void Start()
        {
            if (!data)
                Debug.LogError("RubberDuckInteractable requires RubberDuckData.", this);
        }

        public bool TryInteract(GameObject interactor)
        {
            if (!interactor || !data || carrier) return false;
            PlayerDuckCarrier playerCarrier = interactor.GetComponent<PlayerDuckCarrier>();
            return playerCarrier && playerCarrier.TryPickUp(this);
        }

        internal bool BeginCarry(PlayerDuckCarrier newCarrier, Transform anchor)
        {
            if (carrier || !newCarrier || !anchor) return false;
            if (!body) body = GetComponent<Rigidbody>();

            BeforeCarry?.Invoke();
            duckColliders = GetComponentsInChildren<Collider>(true);
            colliderWasEnabled = new bool[duckColliders.Length];
            for (int i = 0; i < duckColliders.Length; i++)
            {
                Collider duckCollider = duckColliders[i];
                colliderWasEnabled[i] = duckCollider.enabled;
                duckCollider.enabled = false;
            }

            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            // While carried, the camera anchor owns the pose every render frame.
            // Rigidbody interpolation would overwrite it with a previous physics pose.
            releasedInterpolation = body.interpolation;
            body.interpolation = RigidbodyInterpolation.None;
            body.isKinematic = true;
            body.useGravity = false;
            transform.SetParent(anchor, true);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            EndThrow();
            carrier = newCarrier;
            return true;
        }

        internal float HoverResumeTime { get; private set; }
        internal bool IsThrown { get; private set; }
        internal event System.Action BeforeCarry;
        internal event System.Action<Collision> CollisionEntered;

        internal void EndThrow() => IsThrown = false;

        private void OnCollisionEnter(Collision collision)
        {
            if (IsSteel || JetPowered) EndThrow();
            CollisionEntered?.Invoke(collision);
        }

        internal void ReleaseAt(Vector3 position, Quaternion rotation, Vector3 launchVelocity = default)
        {
            if (!carrier) return;

            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.isKinematic = false;
            body.useGravity = true;
            // Check clearance before re-enabling this duck's colliders.
            if (IsSteel) launchVelocity = Traits.SteelTrait.LaunchVelocity(launchVelocity);
            if (JetPowered) launchVelocity *= Traits.JetTrait.ThrowSpeedScale;
            body.linearVelocity = IsHovering
                ? Traits.HoverTrait.LimitDive(position, launchVelocity)
                : launchVelocity;
            IsThrown = launchVelocity.sqrMagnitude > 0f;
            HoverResumeTime = IsThrown ? Time.time + .25f : 0f;
            body.angularVelocity = Vector3.zero;
            body.interpolation = releasedInterpolation;
            for (int i = 0; i < duckColliders.Length; i++)
                if (duckColliders[i]) duckColliders[i].enabled = colliderWasEnabled[i];

            carrier = null;
        }

        internal bool MarkReturned()
        {
            if (isReturned) return false;
            isReturned = true;
            return true;
        }

        private void OnDestroy()
        {
            if (carrier) carrier.Forget(this);
        }
    }
}
