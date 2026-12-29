using Rubber.Gameplay.Ducks;
using UnityEngine;

namespace Rubber.Gameplay.Player
{
    public sealed class PlayerCamera : MonoBehaviour
    {
        [SerializeField] private Transform cameraPivot;
        [SerializeField, Min(0.01f)] private float sensitivity = 0.12f;
        [SerializeField, Range(1f, 89f)] private float pitchLimit = 85f;
        [SerializeField, Min(0.01f)] private float stepSmoothTime = 0.1f;
        private float yaw;
        private float pitch;
        private Vector3 cameraLocalPosition;
        private float stepOffset;
        private float stepOffsetVelocity;
        private float activeStepSmoothTime;
        private PlayerAudio gait;
        private PlayerRest rest;
        private PlayerDuckCarrier hands;
        private SteelCarryBlur steelBlur;
        private bool steelGrip;
        private float gripYaw, loadBlend, fatigue;
        private Vector2 loadOffset;
        private Vector3 walkOffset, walkVelocity;
        internal Transform Pivot => cameraPivot;
        internal Vector2 Angles => new(yaw, pitch);
        public void Configure(Transform pivot) => cameraPivot = pivot;

        private void Awake()
        {
            if (cameraPivot) cameraLocalPosition = cameraPivot.localPosition;
        }

        private void Start()
        {
            gait = GetComponent<PlayerAudio>();
            rest = GetComponent<PlayerRest>();
            hands = GetComponent<PlayerDuckCarrier>();
            steelBlur = new SteelCarryBlur(GetComponentInChildren<Camera>());
        }

        public void Look(Vector2 mouseDelta)
        {
            if (!cameraPivot) return;
            // Mouse delta already measures movement per frame; do not multiply by deltaTime.
            float effectiveSensitivity = sensitivity * Mathf.Max(0.01f, GameSettingsUI.Sensitivity);
            Vector2 turn = new Vector2(mouseDelta.x, -mouseDelta.y) * effectiveSensitivity;
            if (hands && hands.HeldDuck && hands.HeldDuck.JetPowered)
                turn = Vector2.ClampMagnitude(turn * .72f, 195f * Time.deltaTime);
            if (hands && hands.HoldingSteel)
            {
                BeginSteelGrip();
                turn = Vector2.ClampMagnitude(turn * .55f, 95f * Time.deltaTime);
                turn.x = Mathf.Clamp(yaw + turn.x, gripYaw - 70f, gripYaw + 70f) - yaw;
                // Allow a steep pickup angle to settle instead of snapping on the first frame.
                turn.y = Mathf.Clamp(pitch + turn.y, Mathf.Min(-28f, pitch), Mathf.Max(46f, pitch)) - pitch;
            }
            SetAngles(Angles + turn);
        }

        internal void SetAngles(Vector2 angles)
        {
            yaw = angles.x;
            pitch = Mathf.Clamp(angles.y, -pitchLimit, pitchLimit);
            ApplyRotation();
        }

        private void ApplyRotation() => cameraPivot.localRotation = Quaternion.Euler(
            Mathf.Clamp(pitch + loadOffset.y, -pitchLimit, pitchLimit), yaw + loadOffset.x, 0f);

        private void BeginSteelGrip()
        {
            if (steelGrip) return;
            steelGrip = true;
            gripYaw = yaw;
        }

        private void UpdateSteelGrip()
        {
            if (hands && hands.HoldingSteel)
            {
                BeginSteelGrip();
                fatigue = hands.SteelStrain;
                pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(pitch, -28f, 46f), 95f * Time.deltaTime);
            }
            else
            {
                steelGrip = false;
                if (loadBlend <= 0f) return;
            }
            loadBlend = Mathf.MoveTowards(loadBlend, steelGrip ? 1f : 0f, Time.deltaTime / .38f);
            float weight = Mathf.SmoothStep(0f, 1f, loadBlend);
            float tremor = GameSettingsUI.WalkMotion * (.24f + .94f * fatigue * fatigue);
            float t = Time.time;
            loadOffset = weight * new Vector2(
                tremor * (.62f * Mathf.Sin(11f * t) + .24f * Mathf.Sin(21f * t)),
                7f + 5f * fatigue + tremor * (.75f * Mathf.Sin(16f * t) + .35f * Mathf.Sin(27f * t)));
            ApplyRotation();
            steelBlur?.SetWeight(weight, fatigue);
        }

        public void SmoothStep(float height)
        {
            if (!cameraPivot || Mathf.Abs(height) < .001f) return;
            stepOffset = Mathf.Clamp(stepOffset - height, -.4f, .4f);
            // Small changes settle quickly. Taller treads ease in over a longer interval.
            activeStepSmoothTime = stepSmoothTime * Mathf.Lerp(.6f, 1.4f,
                Mathf.InverseLerp(.02f, .30f, Mathf.Abs(height)));
            cameraPivot.localPosition = cameraLocalPosition + Vector3.up * stepOffset + walkOffset;
        }

        public void ResetStepSmoothing()
        {
            stepOffset = 0f;
            stepOffsetVelocity = 0f;
            walkOffset = walkVelocity = Vector3.zero;
            if (cameraPivot) cameraPivot.localPosition = cameraLocalPosition;
        }

        private Vector3 WalkTarget()
        {
            if (!gait || !gait.isActiveAndEnabled || gait.WalkSpeed < .4f) return Vector3.zero;
            float amount = GameSettingsUI.WalkMotion * Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(.4f, 4f, gait.WalkSpeed));
            if (gait.OnStairs || Mathf.Abs(stepOffset) > .01f) amount *= .2f;
            if (gait.IsWet) amount *= .45f;
            if (hands && hands.IsCharging) amount *= .12f;

            // Two footfalls per weight transfer cycle. Lead the vertical low point
            // slightly to account for the spring's settling time at walking speed.
            float phase = gait.StepPhase * Mathf.PI;
            float lift = -.020f * Mathf.Cos(2f * phase + .55f);
            float sway = .011f * Mathf.Sin(phase);
            Vector3 right = cameraPivot.localRotation * Vector3.right;
            return (Vector3.up * lift + right * sway) * amount;
        }

        private void LateUpdate()
        {
            if (!cameraPivot || Time.deltaTime <= 0) return;
            UpdateSteelGrip();
            if (rest && rest.IsResting) return;
            if (stepOffset != 0f)
            {
                stepOffset = Mathf.SmoothDamp(stepOffset, 0f, ref stepOffsetVelocity,
                    activeStepSmoothTime, Mathf.Infinity, Time.deltaTime);
                if (Mathf.Abs(stepOffset) < .001f)
                    stepOffset = stepOffsetVelocity = 0f;
            }
            Vector3 target = WalkTarget();
            walkOffset = Vector3.SmoothDamp(walkOffset, target, ref walkVelocity,
                target == Vector3.zero ? .075f : .055f, Mathf.Infinity, Time.deltaTime);
            if (target == Vector3.zero && walkOffset.sqrMagnitude < 1e-9f)
                walkOffset = walkVelocity = Vector3.zero;
            cameraPivot.localPosition = cameraLocalPosition + Vector3.up * stepOffset + walkOffset;
        }

        private void OnDisable()
        {
            ResetStepSmoothing();
            steelBlur?.SetWeight(0f, 0f);
            steelGrip = false;
            loadBlend = 0f;
            loadOffset = Vector2.zero;
            if (cameraPivot) ApplyRotation();
        }

        private void OnDestroy() => steelBlur?.Dispose();
    }
}
