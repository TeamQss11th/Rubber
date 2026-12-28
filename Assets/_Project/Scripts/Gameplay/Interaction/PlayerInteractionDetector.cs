using Rubber.Gameplay.Player;
using UnityEngine;

namespace Rubber.Gameplay.Interaction
{
    [DisallowMultipleComponent]
    public sealed class PlayerInteractionDetector : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private PlayerStats stats;
        [SerializeField] private LayerMask interactionLayers = ~0;

        private Component currentTarget;

        public IInteractable CurrentInteractable => currentTarget as IInteractable;
        internal bool Suspended { get; set; }

        public void Configure(Camera camera, PlayerStats playerStats)
        {
            playerCamera = camera;
            stats = playerStats;
        }

        private void Awake()
        {
            if (!playerCamera) playerCamera = Camera.main;
            if (!playerCamera || !stats)
            {
                Debug.LogError("PlayerInteractionDetector requires Camera and PlayerStats.", this);
                enabled = false;
            }
        }

        public bool TryInteract() => TryInteract(out _);

        public bool TryInteract(out bool hasTarget)
        {
            hasTarget = false;
            if (!isActiveAndEnabled || !playerCamera || !stats) return false;
            RefreshTarget();
            IInteractable interactable = CurrentInteractable;
            hasTarget = currentTarget && interactable != null;
            return hasTarget && interactable.TryInteract(gameObject);
        }

        private void Update() => RefreshTarget();

        private void RefreshTarget()
        {
            if (Suspended)
            {
                if (currentTarget) ClearOutline();
                return;
            }
            Component detectedTarget = null;
            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            if (Physics.Raycast(ray, out RaycastHit hit, stats.InteractionDistance,
                    interactionLayers, QueryTriggerInteraction.Ignore))
            {
                IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
                if (interactable is Component component)
                    detectedTarget = component;
            }

            if (detectedTarget != currentTarget)
                SetTarget(detectedTarget);
        }

        private void SetTarget(Component target)
        {
            if (target) Sfx.Play("focus", gain: .22f, gap: .65f);
            currentTarget = target;
            InteractionOutlineSelection.SetTarget(currentTarget);
        }

        private void ClearOutline()
        {
            currentTarget = null;
            InteractionOutlineSelection.Clear();
        }

        private void OnDisable() => ClearOutline();

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!playerCamera || !stats) return;
            Gizmos.color = Color.yellow;
            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            Gizmos.DrawLine(ray.origin, ray.origin + ray.direction * stats.InteractionDistance);
        }
#endif
    }
}
