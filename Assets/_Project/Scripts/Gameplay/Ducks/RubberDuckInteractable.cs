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
        public RubberDuckData Data => data;

        public void Configure(RubberDuckData duckData) => data = duckData;

        private void Awake() => body = GetComponent<Rigidbody>();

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
        internal event System.Action<Collision> ThrowCollision;

        internal void EndThrow() => IsThrown = false;

        private void OnCollisionEnter(Collision collision)
        {
            if (IsThrown) ThrowCollision?.Invoke(collision);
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
            body.linearVelocity = launchVelocity;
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
