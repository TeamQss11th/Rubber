using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class MoonwalkTrait : DuckTrait
    {
        protected override RubberDuckTraitExecution Setup()
        {
            context.Duck.BackwardOnly = true;
            return new(false, -1f);
        }
    }

    internal sealed class JetTrait : DuckTrait
    {
        private const float Boost = 1.7f;
        internal const float ThrowSpeedScale = 1.7f;
        private const float BurnTime = .55f;
        private GameObject exhaust;
        private float burnLeft;

        private void SetEngine(bool on)
        {
            context.Duck.JetPowered = on;
            context.Duck.CarrySpeedMultiplier = on ? Boost : 1f;
        }

        protected override RubberDuckTraitExecution Setup()
        {
            SetEngine(true);
            context.Rigidbody.maxAngularVelocity = 3.5f;
            context.Rigidbody.angularDamping = 1.25f;
            exhaust = new GameObject("Jet Exhaust");
            exhaust.transform.SetParent(context.Transform, false);
            AddFlame(-.11f);
            AddFlame(.11f);
            exhaust.SetActive(false);
            return new(true, 0f);
        }

        private void AddFlame(float x)
        {
            var flame = DuckEffects.Create(exhaust.transform, DuckEffect.Flame);
            flame.transform.localPosition = new Vector3(x, .11f, -.145f);
            flame.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var shape = flame.shape;
            shape.radius = .012f;
            var main = flame.main;
            main.startSize = .055f;
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (!context.Duck.IsHeld) return TraitInteractionResult.Continue;
            SetEngine(!context.Duck.JetPowered);
            OnInterval();
            return TraitInteractionResult.Consumed;
        }

        public override void OnInterval()
        {
            var duck = context.Duck;
            if (duck.IsHeld) burnLeft = BurnTime;
            bool flying = duck.JetPowered && duck.IsThrown && burnLeft > 0;
            if (flying)
            {
                // Support level shots briefly. A steep shot keeps its original aim.
                var body = context.Rigidbody;
                float horizontal = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude;
                float lift = Mathf.SmoothStep(0, .6f, burnLeft / BurnTime) * Mathf.Clamp01(horizontal / 16f);
                body.AddForce(-Physics.gravity * lift, ForceMode.Acceleration);
                burnLeft -= Time.fixedDeltaTime;
            }
            bool running = duck.JetPowered && (duck.IsHeld || flying);
            if (running != exhaust.activeSelf)
            {
                exhaust.SetActive(running);
                Sfx.Stop(running ? "jet_off" : "jet_start", context.Transform);
                Sfx.Play(running ? "jet_start" : "jet_off", context.Transform.position,
                    running ? .6f : .48f, owner: context.Transform);
            }
            if (running) Sfx.Loop("jet_loop", context.Transform, flying ? .56f : .38f);
        }
    }
}
