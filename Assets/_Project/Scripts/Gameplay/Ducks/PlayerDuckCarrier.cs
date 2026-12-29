using Rubber.Gameplay.Ducks.Traits;
using Rubber.Gameplay.Interaction;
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

        [Header("Grip")]
        [SerializeField, Min(1f)] private float steelHoldSeconds = 22f;
        [SerializeField, Min(0f)] private float iceSafeMeters = 3f;
        [SerializeField, Range(0f, 1f)] private float iceSlipChancePerMeter = .05f;
        private float steelLiftStart;
        private float iceGripMeters;
        private float nextDropAttempt;
        private Vector3 lastGripPosition;
        private Rigidbody playerBody;
        private Player.PlayerMovement movement;
        private RubberDuckInteractable heldDuck;
        private ThrowableBall heldBall;
        private RubberDuckTraitController heldTraitController;

        public RubberDuckInteractable HeldDuck => heldDuck;
        public bool IsHoldingDuck => heldDuck;
        public bool HandsFull => heldDuck || heldBall;
        internal bool HoldingSteel => heldDuck && heldDuck.IsSteel;
        internal float SteelStrain => HoldingSteel ? Mathf.Clamp01((Time.time - steelLiftStart) / steelHoldSeconds) : 0f;
        internal Ray AimRay => new(view.position, view.forward);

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
            playerBody = GetComponent<Rigidbody>();
            movement = GetComponent<Player.PlayerMovement>();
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
            if (!isActiveAndEnabled || !holdAnchor || !duck || !duck.Data || HandsFull)
                return false;
            if (TryGetComponent(out Player.DuckKeyring keyring) && keyring.IsOut)
            {
                keyring.NotifyBlocked();
                return false;
            }

            RubberDuckData data = duck.Data;
            holdAnchor.localPosition = heldLocalPosition + data.HeldPositionOffset;
            holdAnchor.localRotation = Quaternion.Euler(heldLocalEulerAngles) *
                                       Quaternion.Euler(data.HeldEulerAngleOffset);
            bool floating = duck.TryGetComponent(out Rubber.World.VillaDuckBuoyancy water) && water.IsFloating;
            bool stuck = data.Id == 2019 && duck.GetComponent<Rigidbody>().isKinematic;
            if (!duck.BeginCarry(this, holdAnchor))
                return false;

            heldDuck = duck;
            nextDropAttempt = 0f;
            if (duck.IsSlippery)
            {
                lastGripPosition = playerBody.position;
                // Sample the distance once. Survival over d meters is (1 - chance)^d.
                iceGripMeters = iceSafeMeters + (iceSlipChancePerMeter <= 0f ? float.PositiveInfinity :
                    Mathf.Log(Mathf.Max(Random.value, 1e-7f)) / Mathf.Log(1f - iceSlipChancePerMeter));
            }
            Sfx.Play("reach", gain: .28f);
            if (floating) Sfx.Play("duck_lift");
            if (stuck) Sfx.Play("wall_peel");
            if (duck.IsSteel)
            {
                steelLiftStart = Time.time;
                Sfx.Play("duck_2030", gain: .72f, delay: .035f);
            }
            else
            {
                Sfx.Play("grab", gain: .54f, delay: .045f);
                if (data.Id < 2024) Sfx.Play("compress", gain: .3f, delay: .1f);
                Sfx.PlayDuck(data.Id);
            }
            heldTraitController = duck.GetComponent<RubberDuckTraitController>();
            return true;
        }

        private void FixedUpdate()
        {
            if (!heldDuck) return;
            if (heldDuck.IsSlippery)
            {
                Vector3 delta = playerBody.position - lastGripPosition;
                lastGripPosition = playerBody.position;
                delta.y = 0f;
                // Ignore idle drift and respawn teleports.
                float distance = delta.magnitude;
                if (movement && movement.HasWalkingSupport && distance > .001f && distance < 12f * Time.fixedDeltaTime)
                    iceGripMeters -= distance;
                if (iceGripMeters > 0f) return;
            }
            else if (SteelStrain < 1f) return;

            CancelRelease();
            if (Time.time < nextDropAttempt) return;
            nextDropAttempt = Time.time + .1f;
            TryCloseDrop(0f, true);
        }

        private void LateUpdate()
        {
            if (!heldDuck || !heldDuck.IsSteel) return;
            // Lift into the grip, then settle under load. Keep the aiming ray steady.
            float t = Mathf.Clamp01((Time.time - steelLiftStart) / .39f);
            float lift = Mathf.SmoothStep(0, 1, t / .68f);
            float settle = Mathf.SmoothStep(0, 1, (t - .68f) / .32f);
            float sag = .119f - .101f * lift + .019f * settle + .036f * Charge + .065f * SteelStrain;
            holdAnchor.localPosition = heldLocalPosition + heldDuck.Data.HeldPositionOffset
                + new Vector3(0, -sag, -.045f * Charge);
        }

        internal bool TryPickUpBall(ThrowableBall ball)
        {
            if (!isActiveAndEnabled || !holdAnchor || !ball || HandsFull) return false;
            holdAnchor.localPosition = heldLocalPosition;
            holdAnchor.localRotation = Quaternion.identity;
            if (!ball.BeginCarry(this, holdAnchor)) return false;
            heldBall = ball;
            Sfx.Play("reach", gain: .28f);
            Sfx.Play("grab", gain: .45f, delay: .045f);
            return true;
        }

        public bool TryUseHeldDuckTrait()
        {
            return isActiveAndEnabled && heldDuck && heldTraitController &&
                   heldTraitController.TryInteract(gameObject);
        }

        public bool IsCharging => preparingRelease && HandsFull && heldTime >= chargeDelay;
        public float Charge => Mathf.Clamp01((heldTime - chargeDelay) / chargeDuration);

        public void BeginRelease()
        {
            if (!isActiveAndEnabled || !HandsFull || preparingRelease) return;
            preparingRelease = true;
            heldTime = 0f;
        }

        public void UpdateCharge(float deltaTime)
        {
            if (!preparingRelease || !HandsFull) return;
            bool charging = IsCharging;
            float before = Charge;
            heldTime += deltaTime;
            if (IsCharging && !charging && Charge < 1) Sfx.Play("charge", gain: .48f);
            if (Charge >= 1)
            {
                if (before < 1) { Sfx.Stop("charge"); Sfx.Play("charge_full"); }
                Sfx.Loop("charge_hold", transform, .27f, true);
            }
        }

        public bool FinishRelease()
        {
            if (!preparingRelease) return false;
            float speed = heldTime < chargeDelay ? 0f :
                Mathf.Lerp(Mathf.Min(minThrowSpeed, maxThrowSpeed), maxThrowSpeed, Charge);
            CancelRelease();
            bool released = TryRelease(speed);
            if (!released && speed > 0) Sfx.Play("charge_cancel");
            return released;
        }

        public void CancelRelease()
        {
            if (!preparingRelease) return;
            Sfx.Stop("charge");
            Sfx.Stop("charge_hold", transform);
            preparingRelease = false;
            heldTime = 0f;
        }

        private void OnDisable() => CancelRelease();

        public bool TryDrop()
        {
            CancelRelease();
            return TryRelease(0f);
        }

        internal bool TryLaunchDuck(RubberDuckInteractable duck, float speed)
        {
            if (!duck || heldDuck != duck) return false;
            CancelRelease();
            return TryRelease(speed);
        }

        private bool TryRelease(float speed)
        {
            if (!isActiveAndEnabled || !HandsFull) return false;
            if (HoldingSteel) return TryCloseDrop(speed, false);

            Vector3 forward = view.forward;

            float horizontalFraction = Vector3.ProjectOnPlane(forward, Vector3.up).magnitude;
            float minimumHorizontalFraction = Mathf.Cos(fixedDropDistancePitch * Mathf.Deg2Rad);
            // Keep the horizontal reach fixed until the maximum distance along the view ray is reached.
            float placementDistance = dropDistance / Mathf.Max(horizontalFraction, minimumHorizontalFraction);
            Vector3 castOrigin = view.position;
            float radius = heldBall ? heldBall.Radius + .01f : .2f;
            if (Physics.SphereCast(castOrigin, radius, forward, out RaycastHit obstruction,
                    placementDistance, dropSurfaceLayers, QueryTriggerInteraction.Ignore))
            {
                placementDistance = obstruction.distance - 0.1f;
                if (placementDistance < 0.6f)
                {
                    Sfx.Play("deny");
                    return false;
                }
            }

            Vector3 dropPosition = castOrigin + forward * placementDistance;
            if (heldBall)
            {
                if (Physics.CheckSphere(dropPosition, radius, dropSurfaceLayers, QueryTriggerInteraction.Ignore))
                {
                    Sfx.Play("deny");
                    return false;
                }
                heldBall.ReleaseAt(dropPosition, forward * speed);
                heldBall = null;
            }
            else ReleaseDuck(dropPosition, forward, speed);
            Sfx.Play(speed <= 0 ? "drop" : speed >= maxThrowSpeed * .95f ? "throw_full" :
                speed >= maxThrowSpeed * .55f ? "throw_mid" : "throw_short");
            return true;
        }

        private bool TryCloseDrop(float speed, bool automatic)
        {
            // Search to either side if the grip fails against a wall. Never push through it.
            Vector3 flat = Vector3.Cross(view.right, Vector3.up).normalized;
            for (int i = 0; i < (automatic ? 12 : 1); i++)
            {
                int step = (i % 2 == 0 ? -i : i + 1) / 2;
                Vector3 offset = Quaternion.AngleAxis(step * 30f, Vector3.up) * flat * .72f - Vector3.up * .35f;
                Vector3 position = view.position + offset;
                const float radius = .23f;
                if (Physics.SphereCast(view.position, radius, offset.normalized, out _, offset.magnitude,
                        dropSurfaceLayers, QueryTriggerInteraction.Ignore) ||
                    Physics.CheckSphere(position, radius, dropSurfaceLayers, QueryTriggerInteraction.Ignore))
                    continue;

                bool steel = HoldingSteel;
                bool slipped = automatic && heldDuck.IsSlippery;
                ReleaseDuck(position, view.forward, speed);
                if (steel) Sfx.Play("steel_release", gain: Mathf.Lerp(.28f, .64f, speed / Mathf.Max(.01f, maxThrowSpeed)));
                else if (slipped) Sfx.Play("ice_slip", gain: .57f);
                else Sfx.Play("drop");
                return true;
            }
            if (!automatic) Sfx.Play("deny");
            return false;
        }

        private void ReleaseDuck(Vector3 dropPosition, Vector3 forward, float speed)
        {
            Vector3 towardPlayer = Vector3.ProjectOnPlane(transform.position - dropPosition, Vector3.up);
            if (towardPlayer.sqrMagnitude < 0.001f)
                towardPlayer = Vector3.Cross(Vector3.up, view.right);

            RubberDuckInteractable duck = heldDuck;
            heldDuck = null;
            heldTraitController = null;
            Quaternion rotation = speed > 0f && !duck.IsSteel ? view.rotation : Quaternion.LookRotation(towardPlayer, Vector3.up);
            duck.ReleaseAt(dropPosition, rotation, forward * speed);
        }

        internal void Forget(ThrowableBall ball)
        {
            if (heldBall != ball) return;
            CancelRelease();
            heldBall = null;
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
