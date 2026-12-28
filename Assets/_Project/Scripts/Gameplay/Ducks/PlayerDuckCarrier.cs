using Rubber.Gameplay.Ducks.Traits;
using UnityEngine;

namespace Rubber.Gameplay.Ducks
{
    [DisallowMultipleComponent]
    public sealed class PlayerDuckCarrier : MonoBehaviour
    {
        [SerializeField] private Transform view;
        [SerializeField] private Vector3 heldLocalPosition = new(0.35f, -0.3f, 0.9f);
        [SerializeField] private Vector3 heldLocalEulerAngles = new(0f, 180f, 0f);
        [SerializeField, Min(0.5f)] private float dropDistance = 1.2f;
        [SerializeField, Range(0f, 75f)] private float fixedDropDistancePitch = 30f;
        [SerializeField] private LayerMask dropSurfaceLayers = Physics.DefaultRaycastLayers;

        [Header("Charged throw")]
        [SerializeField, Min(.05f)] private float chargeDelay = .25f;
        [SerializeField, Min(.05f)] private float chargeDuration = 1.25f;
        [SerializeField, Min(0)] private float minThrowSpeed = 4f;
        [SerializeField, Min(0)] private float maxThrowSpeed = 14f;
        private float heldTime;
        private bool preparingRelease;

        private Transform holdAnchor;
        private RubberDuckInteractable heldDuck;
        private RubberDuckTraitController heldTraitController;

        public RubberDuckInteractable HeldDuck => heldDuck;
        public bool IsHoldingDuck => heldDuck;

#if UNITY_EDITOR
        private readonly DuckLocationGuide guide = new();

        private void Update() => guide.Update(transform);

        private void OnGUI()
        {
            if (guide.Visible && Event.current.type == EventType.Repaint)
                guide.Draw(Camera.main, transform.position);
        }
#endif

        public void Configure(Transform cameraTransform) => view = cameraTransform;

        private void Awake()
        {
            if (!view)
            {
                Camera playerCamera = GetComponentInChildren<Camera>();
                if (playerCamera) view = playerCamera.transform;
            }
            if (!view)
            {
                Debug.LogError("PlayerDuckCarrier requires the player's camera transform.", this);
                enabled = false;
                return;
            }

            var anchorObject = new GameObject("Held Duck Anchor");
            holdAnchor = anchorObject.transform;
            holdAnchor.SetParent(view, false);
            holdAnchor.localPosition = heldLocalPosition;
            holdAnchor.localRotation = Quaternion.Euler(heldLocalEulerAngles);
        }

        public bool TryPickUp(RubberDuckInteractable duck)
        {
            if (!isActiveAndEnabled || !holdAnchor || !duck || !duck.Data || heldDuck)
                return false;

            RubberDuckData data = duck.Data;
            holdAnchor.localPosition = heldLocalPosition + data.HeldPositionOffset;
            holdAnchor.localRotation = Quaternion.Euler(heldLocalEulerAngles) *
                                       Quaternion.Euler(data.HeldEulerAngleOffset);
            if (!duck.BeginCarry(this, holdAnchor))
                return false;

            heldDuck = duck;
            heldTraitController = duck.GetComponent<RubberDuckTraitController>();
            return true;
        }

        public bool TryUseHeldDuckTrait()
        {
            return isActiveAndEnabled && heldDuck && heldTraitController &&
                   heldTraitController.TryInteract(gameObject);
        }

        public bool IsCharging => preparingRelease && heldDuck && heldTime >= chargeDelay;
        public float Charge => Mathf.Clamp01((heldTime - chargeDelay) / chargeDuration);

        public void BeginRelease()
        {
            if (!isActiveAndEnabled || !heldDuck || preparingRelease) return;
            preparingRelease = true;
            heldTime = 0f;
        }

        public void UpdateCharge(float deltaTime)
        {
            if (!preparingRelease || !heldDuck) return;
            heldTime += deltaTime;
        }

        public bool FinishRelease()
        {
            if (!preparingRelease) return false;
            float speed = heldTime < chargeDelay ? 0f :
                Mathf.Lerp(Mathf.Min(minThrowSpeed, maxThrowSpeed), maxThrowSpeed, Charge);
            CancelRelease();
            return TryRelease(speed);
        }

        public void CancelRelease()
        {
            if (!preparingRelease) return;
            preparingRelease = false;
            heldTime = 0f;
        }

        private void OnDisable() => CancelRelease();

        public bool TryDrop()
        {
            CancelRelease();
            return TryRelease(0f);
        }

        private bool TryRelease(float speed)
        {
            if (!isActiveAndEnabled || !heldDuck) return false;

            Vector3 forward = view.forward;

            float horizontalFraction = Vector3.ProjectOnPlane(forward, Vector3.up).magnitude;
            float minimumHorizontalFraction = Mathf.Cos(fixedDropDistancePitch * Mathf.Deg2Rad);
            // Keep the horizontal reach fixed until the maximum distance along the view ray is reached.
            float placementDistance = dropDistance / Mathf.Max(horizontalFraction, minimumHorizontalFraction);
            Vector3 castOrigin = view.position;
            if (Physics.SphereCast(castOrigin, 0.2f, forward, out RaycastHit obstruction,
                    placementDistance, dropSurfaceLayers, QueryTriggerInteraction.Ignore))
            {
                placementDistance = obstruction.distance - 0.1f;
                if (placementDistance < 0.6f) return false;
            }

            Vector3 dropPosition = castOrigin + forward * placementDistance;
            Vector3 towardPlayer = Vector3.ProjectOnPlane(transform.position - dropPosition, Vector3.up);
            if (towardPlayer.sqrMagnitude < 0.001f)
                towardPlayer = Vector3.Cross(Vector3.up, view.right);

            RubberDuckInteractable duck = heldDuck;
            heldDuck = null;
            heldTraitController = null;
            Quaternion rotation = speed > 0f ? view.rotation : Quaternion.LookRotation(towardPlayer, Vector3.up);
            duck.ReleaseAt(dropPosition, rotation, forward * speed);
            return true;
        }

        internal void Forget(RubberDuckInteractable duck)
        {
            if (heldDuck != duck) return;
            CancelRelease();
            heldDuck = null;
            heldTraitController = null;
        }
    }
}
