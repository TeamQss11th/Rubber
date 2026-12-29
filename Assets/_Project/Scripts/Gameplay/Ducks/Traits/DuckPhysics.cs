using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class BalloonTrait : DuckTrait
    {
        private Rubber.World.VillaDuckBuoyancy buoyancy;

        protected override RubberDuckTraitExecution Setup()
        {
            context.Rigidbody.mass = .01125f;
            buoyancy = context.Duck.GetComponent<Rubber.World.VillaDuckBuoyancy>();
            return new(false, 0f);
        }

        public override void OnInterval()
        {
            var body = context.Rigidbody;
            if (context.Duck.IsHeld || body.isKinematic || body.IsSleeping()) return;

            // Keep the balloon light. Once afloat, the pool supplies its own drag.
            Vector3 acceleration = -Physics.gravity * .72f;
            if (!buoyancy || !buoyancy.IsFloating)
            {
                Vector3 velocity = body.linearVelocity;
                acceleration -= velocity * (1.25f + .045f * velocity.magnitude);
            }
            body.AddForce(acceleration, ForceMode.Acceleration);
        }
    }

    internal sealed class DiverTrait : DuckTrait
    {
        protected override RubberDuckTraitExecution Setup()
        {
            context.Duck.FloatDepth = .13f;
            if (context.Duck.TryGetComponent(out Rubber.World.VillaDuckBuoyancy buoyancy))
                buoyancy.equilibriumDepth = context.Duck.FloatDepth;
            return new(false, -1f);
        }
    }

    internal sealed class SteelTrait : DuckTrait
    {
        internal static Vector3 LaunchVelocity(Vector3 requested)
        {
            if (requested.sqrMagnitude == 0f) return Vector3.zero;
            Vector3 velocity = Vector3.ClampMagnitude(requested * .09f, 1.25f);
            velocity.y = Mathf.Min(velocity.y, -.55f);
            return velocity;
        }
        private Rubber.World.VillaDuckBuoyancy buoyancy;

        protected override RubberDuckTraitExecution Setup()
        {
            context.Duck.IsSteel = true;
            context.Duck.CarrySpeedMultiplier = .4f;
            buoyancy = context.Duck.GetComponent<Rubber.World.VillaDuckBuoyancy>();
            return new(false, 0f);
        }

        public override void OnInterval()
        {
            var body = context.Rigidbody;
            if (body.isKinematic || body.IsSleeping() || !body.useGravity ||
                (buoyancy && buoyancy.IsFloating)) return;

            // Blend through the apex. Leave resting contacts and underwater drag alone.
            float down = -body.linearVelocity.y;
            if (!context.Duck.IsThrown && down < .2f) return;
            float fall = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-1f, 4f, down));
            body.AddForce(Physics.gravity * Mathf.Lerp(.52f, 1.02f, fall), ForceMode.Acceleration);
        }
    }

    internal sealed class IceTrait : DuckTrait, System.IDisposable
    {
        private PhysicsMaterial ice;
        protected override RubberDuckTraitExecution Setup()
        {
            context.Duck.IsSlippery = true;
            ice = new PhysicsMaterial("Duck ice")
            {
                staticFriction = .01f, dynamicFriction = .005f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            foreach (var collider in context.Colliders) collider.sharedMaterial = ice;
            return new(false, -1f);
        }

        public void Dispose() => Object.Destroy(ice);
    }

    internal sealed class WallTrait : DuckTrait, System.IDisposable
    {
        private ContactPoint? pendingWall;
        private Rubber.World.VillaDuckBuoyancy buoyancy;
        private const float AttachDuration = .16f;
        private float attachTime;
        private Vector3 startPosition, endPosition;
        private Quaternion startRotation, endRotation;

        protected override RubberDuckTraitExecution Setup()
        {
            context.Duck.CollisionEntered += CheckWall;
            buoyancy = context.Duck.GetComponent<Rubber.World.VillaDuckBuoyancy>();
            if (!context.Duck.IsReturned && !context.Duck.IsHeld)
                context.Rigidbody.isKinematic = true;
            return new(false, 0f);
        }

        private void CheckWall(Collision collision)
        {
            if (!context.Duck.IsThrown) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                // Landing ends the throw even if the duck is pushed into a wall later.
                if (contact.normal.y >= .5f)
                {
                    pendingWall = null;
                    context.Duck.EndThrow();
                    return;
                }
                if (!pendingWall.HasValue && !collision.rigidbody && Mathf.Abs(contact.normal.y) <= .2f)
                    pendingWall = contact;
            }
        }

        public override void OnInterval()
        {
            var body = context.Rigidbody;
            if (context.Duck.IsHeld || !body.isKinematic) attachTime = 0f;
            if (attachTime > 0f)
            {
                MoveToWall(body);
                return;
            }

            // Let water triggers from the same physics step cancel attachment first.
            var wall = pendingWall;
            pendingWall = null;
            if (!context.Duck.IsThrown) return;
            if (buoyancy && buoyancy.IsFloating)
            {
                context.Duck.EndThrow();
                return;
            }
            if (!wall.HasValue || !wall.Value.otherCollider) return;

            Vector3 normal = wall.Value.normal;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            startPosition = body.position;
            startRotation = body.rotation;
            endRotation = Quaternion.LookRotation(up, normal);
            // Project the body centre onto the wall instead of snapping to a collider corner.
            Vector3 center = body.worldCenterOfMass;
            endPosition = center + normal * (.003f - Vector3.Dot(center - wall.Value.point, normal));
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            context.Duck.EndThrow();
            attachTime = AttachDuration;
            MoveToWall(body);
        }

        private void MoveToWall(Rigidbody body)
        {
            attachTime = Mathf.Max(0f, attachTime - Time.fixedDeltaTime);
            float t = Mathf.SmoothStep(0f, 1f, 1f - attachTime / AttachDuration);
            body.MoveRotation(Quaternion.Slerp(startRotation, endRotation, t));
            body.MovePosition(Vector3.Lerp(startPosition, endPosition, t));
        }

        public void Dispose() => context.Duck.CollisionEntered -= CheckWall;
    }

    internal sealed class HoverTrait : DuckTrait
    {
        internal const float Height = .35f;
        private const float AirDrag = 1.25f;
        private const float MaxVerticalAcceleration = 23f;
        private const float BrakingAcceleration = 16f;
        private ParticleSystem core, flare, sparks;
        private readonly RaycastHit[] hits = new RaycastHit[16];

        internal static Vector3 LimitDive(Vector3 origin, Vector3 launch)
        {
            if (launch.y >= 0f) return launch;
            float clearance = float.PositiveInfinity;
            if (Physics.Raycast(origin, Vector3.down, out var hit, 100f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                clearance = hit.distance;
            var pool = Rubber.World.VillaPoolWater.FindAt(origin);
            if (pool) clearance = Mathf.Min(clearance, origin.y - pool.Height);

            // Scale the whole launch vector to keep the aim angle when a short
            // drop doesn't leave enough room to brake at full throw speed.
            float safeSpeed = Mathf.Sqrt(2f * BrakingAcceleration * Mathf.Max(.04f, clearance - Height));
            return launch * Mathf.Min(1f, safeSpeed / -launch.y);
        }

        protected override RubberDuckTraitExecution Setup()
        {
            flare = DuckEffects.HoverPlume(context.Transform, false);
            core = DuckEffects.HoverPlume(context.Transform, true);
            sparks = DuckEffects.HoverSparks(context.Transform);
            context.Duck.IsHovering = true;
            return new(true, 0f);
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (!context.Duck.IsHeld) return TraitInteractionResult.Continue;
            context.Duck.IsHovering = !context.Duck.IsHovering;
            UpdateExhaust(0f);
            return TraitInteractionResult.Consumed;
        }

        private void UpdateExhaust(float thrust)
        {
            var duck = context.Duck;
            duck.HoverThrust = thrust;
            if (thrust > .45f)
            {
                var emission = sparks.emission;
                emission.rateOverTime = Mathf.Lerp(8f, 62f, Mathf.InverseLerp(.45f, 1f, thrust));
                if (!sparks.isEmitting) sparks.Play(false);
            }
            else if (sparks.isEmitting) sparks.Stop(false);
            // A short pilot flame shows the selected mode while the duck is in hand.
            float power = duck.IsHeld && duck.IsHovering ? .15f : thrust;
            if (power <= 0f)
            {
                if (core.isEmitting) core.Stop(false);
                if (flare.isEmitting) flare.Stop(false);
                return;
            }
            float pulse = 1f + .055f * Mathf.Sin(37f * Time.time) + .035f * Mathf.Sin(59f * Time.time);
            float speed = (.42f + 1.95f * power) * pulse;
            var inner = core.main;
            inner.startSpeed = speed;
            var outer = flare.main;
            outer.startSpeed = speed * .84f;
            if (!core.isEmitting) core.Play(false);
            if (!flare.isEmitting) flare.Play(false);
        }

        public override void OnInterval()
        {
            Rigidbody body = context.Rigidbody;
            if (!context.Duck.IsHovering || context.Duck.IsHeld || body.isKinematic)
            {
                UpdateExhaust(0f);
                return;
            }
            context.Duck.StabilizeUpright();
            Vector3 start = body.position + Vector3.up * .12f;
            int count = Physics.RaycastNonAlloc(start, Vector3.down, hits, 100f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float surface = float.NegativeInfinity;
            RubberDuckReturnZone pool = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.rigidbody == body || hit.point.y <= surface) continue;
                var zone = hit.collider.GetComponent<RubberDuckReturnZone>();
                if (hit.collider.isTrigger && !zone) continue;
                surface = hit.point.y;
                pool = zone;
            }
            var water = Rubber.World.VillaPoolWater.FindAt(body.position);
            if (water) surface = Mathf.Max(surface, water.Height);
            float error = surface + Height - body.position.y;
            // Drag acts along the entire throw, including steep upward/downward shots.
            // Blend into bounded thrust instead of replacing Y velocity on a single tick.
            Vector3 velocity = body.linearVelocity;
            Vector3 acceleration = -AirDrag * velocity;
            float resume = context.Duck.HoverResumeTime;
            float authority = resume <= 0f ? 1f :
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.15f, .25f, Time.time - resume));
            if (velocity.y < 0f && authority < 1f)
            {
                float stoppingDistance = velocity.y * velocity.y / (2f * BrakingAcceleration);
                float margin = -error - stoppingDistance;
                authority = Mathf.Max(authority, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.2f, 1.7f, margin)));
            }
            float targetSpeed = Mathf.Clamp(error * 4f, -2.8f, 1.4f);
            float vertical = Mathf.Clamp((targetSpeed - velocity.y) * 12f,
                -MaxVerticalAcceleration, MaxVerticalAcceleration);
            acceleration.y = Mathf.Lerp(acceleration.y, vertical - Physics.gravity.y, authority);
            // Keep the engine lit during descent. Only positive corrective lift adds boost.
            float boost = Mathf.Clamp01(vertical / MaxVerticalAcceleration);
            UpdateExhaust(authority * Mathf.Lerp(.58f, 1f, boost));
            body.AddForce(acceleration, ForceMode.Acceleration);
            if (pool && pool.Registry && !context.Duck.IsReturned && Mathf.Abs(error) < .025f)
                pool.Registry.TryRegister(context.Duck);
        }
    }
}
