using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class BalloonTrait : DuckTrait
    {
        protected override RubberDuckTraitExecution Setup()
        {
            context.Rigidbody.mass = .01125f;
            return new(false, 0f);
        }

        public override void OnInterval()
        {
            if (!context.Duck.IsHeld && !context.Rigidbody.isKinematic)
                context.Rigidbody.AddForce(-Physics.gravity * .72f, ForceMode.Acceleration);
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

    internal sealed class IceTrait : DuckTrait, System.IDisposable
    {
        private PhysicsMaterial ice;
        protected override RubberDuckTraitExecution Setup()
        {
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
            context.Duck.ThrowCollision += CheckWall;
            buoyancy = context.Duck.GetComponent<Rubber.World.VillaDuckBuoyancy>();
            if (!context.Duck.IsReturned && !context.Duck.IsHeld)
                context.Rigidbody.isKinematic = true;
            return new(false, 0f);
        }

        private void CheckWall(Collision collision)
        {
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

        public void Dispose() => context.Duck.ThrowCollision -= CheckWall;
    }

    internal sealed class HoverTrait : DuckTrait
    {
        internal const float Height = .35f;
        private ParticleSystem flame;
        private readonly RaycastHit[] hits = new RaycastHit[16];

        protected override RubberDuckTraitExecution Setup()
        {
            flame = DuckEffects.Create(context.Transform, DuckEffect.Flame);
            context.Duck.IsHovering = true;
            return new(true, 0f);
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (!context.Duck.IsHeld) return TraitInteractionResult.Continue;
            context.Duck.IsHovering = !context.Duck.IsHovering;
            flame.gameObject.SetActive(context.Duck.IsHovering);
            return TraitInteractionResult.Consumed;
        }

        public override void OnInterval()
        {
            if (!context.Duck.IsHovering || context.Duck.IsHeld) return;

            Rigidbody body = context.Rigidbody;
            context.Duck.StabilizeUpright();
            // Let the initial throw follow the aim before altitude control takes over.
            if (Time.time < context.Duck.HoverResumeTime) return;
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
            var velocity = body.linearVelocity;
            velocity.y = Mathf.Clamp(error * 5f, -.55f, 1f) - Physics.gravity.y * Time.fixedDeltaTime;
            body.linearVelocity = velocity;
            if (pool && pool.Registry && !context.Duck.IsReturned && Mathf.Abs(error) < .025f)
                pool.Registry.TryRegister(context.Duck);
        }
    }
}
