using Rubber.Gameplay.Interaction;
using UnityEngine;

namespace Rubber.World
{
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class IslandFixture : MonoBehaviour, IInteractable
    {
        // The pivot and its hitbox share a local frame. Keep imported prefab
        // hierarchies intact until play so all LOD meshes remain linked.
        public Transform[] parts;
        public Vector3 slide, rotation;
        public GatheredLinen linen;
        public float duration = .8f;
        [Tooltip("The pivot, collider and meshes are authored in the open pose.")]
        public bool authoredOpen;
        public bool TargetOpen { get; private set; }
        public float Progress { get; private set; }
        Vector3 origin;
        Quaternion facing;
        BoxCollider hitbox;
        Rigidbody body;
        readonly Collider[] nearby = new Collider[16];
        float velocity;

        void Awake()
        {
            origin = transform.position;
            facing = transform.rotation;
            if (authoredOpen)
            {
                facing *= Quaternion.Inverse(Quaternion.Euler(rotation));
                origin -= facing * slide;
                TargetOpen = true;
                Progress = 1f;
            }
            hitbox = GetComponent<BoxCollider>();
            body = GetComponent<Rigidbody>();
            foreach (var part in parts)
            {
                part.SetParent(transform, true);
                foreach (var renderer in part.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.lightmapIndex = -1;
                    renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                }
            }
            if (linen)
            {
                // Linen progress runs from gathered (0) to fully drawn (1).
                TargetOpen = linen.startDrawn;
                Progress = linen.startDrawn ? 1f : 0f;
                linen.Initialize(parts[0].GetComponent<MeshFilter>(), hitbox);
            }
            enabled = false;
        }

        public bool TryInteract(GameObject interactor)
        {
            if (!interactor || !gameObject.activeInHierarchy) return false;
            TargetOpen = !TargetOpen;
            enabled = true;
            return true;
        }

        void FixedUpdate()
        {
            float end = TargetOpen ? 1 : 0;
            float dt = Time.fixedDeltaTime / Mathf.Max(.1f,duration);
            // Brake before each stop, including when reversing halfway through.
            float speed = Mathf.Min(1.34f, Mathf.Sqrt(12 * Mathf.Abs(end-Progress)));
            velocity = Mathf.MoveTowards(velocity, TargetOpen ? speed : -speed, 6*dt);
            float next = Mathf.Clamp01(Progress + velocity*dt);
            var position = origin + facing*(slide*next);
            var turn = facing * Quaternion.Euler(rotation*next);
            var center = position + turn*hitbox.center;
            var half = hitbox.size*.5f;
            if (linen) linen.GetVolume(next, position, facing, out center, out half);
            int count = Physics.OverlapBoxNonAlloc(center,half,nearby,turn,~0,QueryTriggerInteraction.Ignore);
            for (int i=0; i<count; i++)
            {
                var other = nearby[i].attachedRigidbody;
                if (!other || other == body || other.isKinematic) continue;
                // A blocked panel backs off instead of waiting to push the player.
                if (!Physics.ComputePenetration(hitbox,body.position,body.rotation,nearby[i],
                        nearby[i].transform.position,nearby[i].transform.rotation,out _,out _))
                {
                    velocity = 0;
                    TargetOpen = !TargetOpen;
                    return;
                }
            }
            Progress = next;
            if (linen) linen.Draw(next,velocity);
            else
            {
                body.MovePosition(position);
                body.MoveRotation(turn);
            }
            if (next == end)
            {
                velocity = 0;
                enabled = false;
            }
        }
    }
}
