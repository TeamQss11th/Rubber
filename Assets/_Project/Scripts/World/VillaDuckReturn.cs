using Rubber.Gameplay.Ducks;
using Rubber.Gameplay.Ducks.Traits;
using UnityEngine;
namespace Rubber.World
{
    // Read this physics step's hull contact after the buoyancy and trait updates.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent, RequireComponent(typeof(VillaDuckBuoyancy),typeof(RubberDuckInteractable))]
    public sealed class VillaDuckReturn : MonoBehaviour
    {
        public RubberDuckReturnRegistry registry;
        VillaDuckBuoyancy buoyancy;
        RubberDuckInteractable duck;
        Rigidbody body;
        void Awake()
        {
            buoyancy = GetComponent<VillaDuckBuoyancy>();
            duck = GetComponent<RubberDuckInteractable>();
            body = GetComponent<Rigidbody>();
        }

        void FixedUpdate()
        {
            if (!registry || duck.IsReturned || duck.IsHeld || body.isKinematic) return;

            // A wave or a tilted body must not reset the player's score attempt.
            // Require the centre inside the pool so brushing the rim doesn't count.
            var center = body.worldCenterOfMass;
            if (duck.IsHovering)
            {
                var pool = VillaPoolWater.FindAt(center);
                if (!pool || body.position.y > pool.Height + HoverTrait.Height + .025f) return;
                // A throw passing overhead is not a return. Wait for altitude
                // control to resume unless the duck has already hit the water.
                if (body.position.y > pool.Height && Time.time < duck.HoverResumeTime) return;
            }
            else
            {
                var pool = buoyancy.water;
                if (!buoyancy.isActiveAndEnabled || !buoyancy.IsFloating || !pool ||
                    center.y < pool.bottom || !pool.Contains(center)) return;
            }

            registry.TryRegister(duck);
        }
    }
}
