using Rubber.Gameplay.Ducks;
using UnityEngine;

namespace Rubber.Gameplay.Player
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class PlayerMovement : MonoBehaviour
    {
        private const RigidbodyConstraints RestingConstraints = RigidbodyConstraints.FreezeRotation |
            RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;

        [SerializeField] private Transform view;
        [SerializeField] private PlayerStats stats;
        private Rigidbody body;
        private CapsuleCollider capsule;
        private PlayerCamera playerCamera;
        private PlayerDuckCarrier hands;
        private Vector2 moveInput;
        private bool jumpRequested;
        private float? jumpSpeedLimit;
        private float coyoteTimeRemaining;
        private float stepDownDelay;
        private Vector3 spawnPosition;
        public bool IsGrounded { get; private set; }
        internal float StepDelta { get; private set; }
        internal bool HasWalkingSupport => IsGrounded || coyoteTimeRemaining > 0f;

        public void Configure(Transform cameraTransform, PlayerStats playerStats)
        {
            view = cameraTransform;
            stats = playerStats;
        }
        public void Move(Vector2 input)
        {
            moveInput = Vector2.ClampMagnitude(input, 1f);
        }
        public void Jump() => jumpRequested = true;
        public void ClearInput()
        {
            moveInput = Vector2.zero;
            jumpRequested = false;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            playerCamera = GetComponent<PlayerCamera>();
            hands = GetComponent<PlayerDuckCarrier>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            spawnPosition = body.position;
            if (!stats)
            {
                Debug.LogError("Assign a PlayerStats asset to PlayerMovement.", this);
                enabled = false;
            }
        }

        private void FixedUpdate()
        {
            StepDelta = 0f;
            stepDownDelay = Mathf.Max(0f, stepDownDelay - Time.fixedDeltaTime);
            var held = hands ? hands.HeldDuck : null;
            bool backwardOnly = held && held.BackwardOnly;
            Vector3 forward = Vector3.ProjectOnPlane(view ? view.forward : transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 direction = backwardOnly
                ? forward * Mathf.Min(0f, moveInput.y)
                : forward * moveInput.y + right * moveInput.x;
            bool hasMoveInput = direction.sqrMagnitude > .001f;
            Vector3 bottom = body.position + capsule.center - Vector3.up * (capsule.height * 0.5f - capsule.radius);
            bool risingFromJump = jumpSpeedLimit.HasValue && body.linearVelocity.y > .1f;
            bool followEdge = body.linearVelocity.y <= .1f &&
                body.linearVelocity.y >= -.6f && HasEdgeSupport(bottom, direction.normalized);
            // Retain support across changes of slope while the foot probe still hits.
            // Jumping explicitly clears IsGrounded, so ascent cannot refresh coyote time.
            bool wasGrounded = IsGrounded;
            RaycastHit ground = default;
            IsGrounded = followEdge || (!risingFromJump && Physics.SphereCast(bottom + Vector3.up * .05f, capsule.radius * .95f,
                Vector3.down, out ground, .13f, stats.GroundMask, QueryTriggerInteraction.Ignore) &&
                Vector3.Angle(ground.normal, Vector3.up) <= stats.MaxSlopeAngle &&
                (wasGrounded || body.linearVelocity.y <= .1f || Vector3.Dot(body.linearVelocity, ground.normal) <= .1f));
            if (!followEdge && hasMoveInput && stepDownDelay <= 0f && !jumpRequested && body.linearVelocity.y <= .1f &&
                (IsGrounded || coyoteTimeRemaining > 0f))
                IsGrounded |= TryStepDown();
            if (IsGrounded)
                coyoteTimeRemaining = stats.CoyoteTime;
            else
                coyoteTimeRemaining = Mathf.Max(0f, coyoteTimeRemaining - Time.fixedDeltaTime);

            Vector3 currentHorizontal = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            // A turn or a mid-jump pickup must not carry sideways or forward momentum.
            if (backwardOnly)
                currentHorizontal = forward * Mathf.Min(0f, Vector3.Dot(currentHorizontal, forward));
            float speed = stats.MoveSpeed * (held ? held.CarrySpeedMultiplier : 1f);
            Vector3 targetHorizontal = direction * speed;
            float speedChange = hasMoveInput ? stats.Acceleration : stats.Deceleration;
            // Stop on a ledge as soon as input is released instead of coasting off it.
            Vector3 horizontalVelocity = !hasMoveInput &&
                (IsGrounded || coyoteTimeRemaining > 0f)
                ? Vector3.zero
                : Vector3.MoveTowards(currentHorizontal, targetHorizontal,
                    speedChange * Time.fixedDeltaTime);
            Vector3 velocity = horizontalVelocity;
            velocity.y = body.linearVelocity.y;
            // Keep downward collision responses, but don't carry lift from pushing into a trunk.
            if (IsGrounded)
                jumpSpeedLimit = null;
            else if (jumpSpeedLimit.HasValue)
                velocity.y = Mathf.Min(velocity.y, jumpSpeedLimit.Value);
            bool jumping = jumpRequested && (IsGrounded || coyoteTimeRemaining > 0f);
            // Contacts on the rounded foot can impart horizontal motion after velocity is set.
            var constraints = !hasMoveInput && !jumping && (IsGrounded || coyoteTimeRemaining > 0f)
                ? RestingConstraints
                : RigidbodyConstraints.FreezeRotation;
            if (body.constraints != constraints) body.constraints = constraints;
            if (jumping)
            {
                Sfx.Play("jump", gain: .15f);
                // Stronger upward gravity shortens the ascent. Increase the launch speed by the
                // same factor so Jump Height still represents the approximate peak height.
                velocity.y = Mathf.Sqrt(2f * Physics.gravity.magnitude *
                    stats.RisingGravityMultiplier * stats.JumpHeight);
                IsGrounded = false;
                coyoteTimeRemaining = 0f;
            }
            else if (followEdge)
            {
                // Keep gravity from rolling the rounded foot off the lip.
                velocity.y = 0f;
                if (body.useGravity) body.AddForce(-Physics.gravity, ForceMode.Acceleration);
            }
            else if (IsGrounded && velocity.y > .1f && ground.normal.y > 0f)
            {
                // Don't carry the previous ramp's lift over a crest or a direction change.
                float climb = -Vector3.Dot(horizontalVelocity, ground.normal) / ground.normal.y;
                velocity.y = Mathf.Clamp(climb, 0f, velocity.y);
            }
            else if (!IsGrounded)
            {
                float gravityMultiplier = velocity.y > 0f
                    ? stats.RisingGravityMultiplier
                    : stats.FallingGravityMultiplier;
                // Rigidbody already applies normal gravity, so only add the remaining multiplier.
                velocity.y += Physics.gravity.y * (gravityMultiplier - 1f) * Time.fixedDeltaTime;
            }
            jumpRequested = false;
            if (jumping || jumpSpeedLimit.HasValue)
                jumpSpeedLimit = Mathf.Max(0f, velocity.y + Physics.gravity.y * Time.fixedDeltaTime);
            body.linearVelocity = velocity;
            if ((IsGrounded || coyoteTimeRemaining > 0f) && !jumping && velocity.y <= .1f &&
                hasMoveInput && horizontalVelocity.sqrMagnitude > 0.001f)
                TryStep(horizontalVelocity * Time.fixedDeltaTime);

            if (stats.ShouldRespawn(body.position))
            {
                body.position = spawnPosition;
                jumpSpeedLimit = null;
                body.linearVelocity = Vector3.zero;
                stepDownDelay = 0f;
                ClearInput();
                if (playerCamera) playerCamera.ResetStepSmoothing();
            }
        }

        private void TryStep(Vector3 travel)
        {
            Vector3 center = body.position + capsule.center;
            Vector3 foot = center - Vector3.up * (capsule.height * .5f);
            Vector3 side = Vector3.Cross(Vector3.up, travel.normalized) * (capsule.radius * .7f);
            float sideReach = Mathf.Sqrt(capsule.radius * capsule.radius - side.sqrMagnitude);

            // When moving diagonally, a riser can catch the side of the capsule
            // before it crosses the center ray.
            if (TryStepFromProbe(foot, travel, capsule.radius)) return;
            if (TryStepFromProbe(foot + side, travel, sideReach)) return;
            TryStepFromProbe(foot - side, travel, sideReach);
        }

        private bool TryStepFromProbe(Vector3 foot, Vector3 travel, float footprintReach)
        {
            float distance = travel.magnitude;
            Vector3 direction = travel / distance;
            float reach = footprintReach + distance;
            const float riserProbeHeight = .01f;
            if (!Physics.Raycast(foot + Vector3.up * riserProbeHeight, direction, out RaycastHit riser, reach,
                    stats.GroundMask, QueryTriggerInteraction.Ignore) ||
                Vector3.Angle(riser.normal, Vector3.up) <= stats.MaxSlopeAngle)
                return false;
            Vector3 center = body.position + capsule.center;
            Vector3 lower = center - Vector3.up * (capsule.height * 0.5f - capsule.radius);
            Vector3 upper = center + Vector3.up * (capsule.height * 0.5f - capsule.radius);
            float radius = capsule.radius * .95f;
            const float probeClearance = .05f;
            float probeHeight = stats.StepHeight + probeClearance;
            // A short tread can end inside the capsule's path. Try the near edge first,
            // then check farther into the footprint if that lift does not clear the next riser.
            float near = riser.distance + .015f;
            float far = Mathf.Max(near, reach + .015f);
            for (int sample = 0; sample < 3; sample++)
            {
                Vector3 probe = foot + direction * Mathf.Lerp(near, far, sample * .5f) + Vector3.up * probeHeight;
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit top, probeHeight,
                        stats.GroundMask, QueryTriggerInteraction.Ignore) || top.rigidbody != null ||
                    Vector3.Angle(top.normal, Vector3.up) > stats.MaxSlopeAngle)
                    continue;

                float treadHeight = top.point.y - foot.y;
                if (treadHeight <= .005f || treadHeight > stats.StepHeight) continue;
                float rise = treadHeight + .015f;
                Vector3 lift = Vector3.up * rise;
                if (Physics.CapsuleCast(lower, upper, radius, Vector3.up, rise,
                        stats.GroundMask, QueryTriggerInteraction.Ignore) ||
                    Physics.CapsuleCast(lower + lift, upper + lift, radius, direction, distance,
                        stats.GroundMask, QueryTriggerInteraction.Ignore) ||
                    Physics.CheckCapsule(lower + lift + travel, upper + lift + travel, radius,
                        stats.GroundMask, QueryTriggerInteraction.Ignore))
                    continue;

                // The Rigidbody advances by travel during the physics tick.
                body.position += lift;
                var velocity = body.linearVelocity;
                velocity.y = 0f;
                body.linearVelocity = velocity;
                IsGrounded = true;
                coyoteTimeRemaining = stats.CoyoteTime;
                stepDownDelay = .06f;
                StepDelta = rise;
                if (playerCamera) playerCamera.SmoothStep(rise);
                return true;
            }
            return false;
        }

        private bool HasEdgeSupport(Vector3 bottom, Vector3 direction)
        {
            // The rounded foot can overlap a lip even after the short ground cast misses.
            float radius = capsule.radius;
            if (!Physics.SphereCast(bottom + Vector3.up * .05f, radius, Vector3.down,
                    out var hit, radius + .05f, stats.GroundMask, QueryTriggerInteraction.Ignore) ||
                hit.rigidbody) return false;

            Vector3 inward = Vector3.ProjectOnPlane(hit.point - bottom, Vector3.up);
            float reach = inward.magnitude;
            if (reach < .002f || reach > radius * .95f) return false;
            inward /= reach;
            // Allow a shallow approach while turning along the lip, but not a crossing.
            if (Mathf.Abs(Vector3.Dot(inward, direction)) > .5f) return false;

            // Check the flat top beside the foot, not the slanted contact normal at the lip.
            Vector3 foot = bottom - Vector3.up * radius;
            Vector3 probe = hit.point + inward * .015f;
            if (!Physics.Raycast(probe + Vector3.up * .04f, Vector3.down, out var top, .08f,
                    stats.GroundMask, QueryTriggerInteraction.Ignore) ||
                top.collider != hit.collider || top.normal.y < .999f) return false;

            float gap = foot.y - top.point.y;
            return gap >= -.02f && gap <= .02f;
        }

        private bool TryStepDown()
        {
            // Follow one stair tread, never magnetize the player to a large drop or a loose duck.
            Vector3 center = body.position + capsule.center;
            Vector3 offset = Vector3.up * (capsule.height * .5f - capsule.radius);
            const float lift = .05f;
            float radius = capsule.radius * .95f;
            if (!Physics.CapsuleCast(center-offset+Vector3.up*lift, center+offset+Vector3.up*lift,
                    radius, Vector3.down, out var hit, stats.StepHeight + .1f,
                    stats.GroundMask, QueryTriggerInteraction.Ignore) ||
                hit.rigidbody != null || Vector3.Angle(hit.normal, Vector3.up) > stats.MaxSlopeAngle)
                return false;
            float drop = hit.distance - lift - (capsule.radius-radius) - .015f;
            if (drop <= .01f || drop > stats.StepHeight) return false;
            body.position -= Vector3.up * drop;
            var velocity = body.linearVelocity; velocity.y = 0; body.linearVelocity = velocity;
            StepDelta = -drop;
            if (playerCamera) playerCamera.SmoothStep(-drop);
            return true;
        }

        private void OnDisable()
        {
            ClearInput();
            if (body && body.constraints == RestingConstraints)
                body.constraints = RigidbodyConstraints.FreezeRotation;
        }
    }
}
