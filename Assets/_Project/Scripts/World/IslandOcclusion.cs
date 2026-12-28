using UnityEngine;

namespace Rubber.World
{
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent, DefaultExecutionOrder(1000)]
    public sealed class IslandOcclusion : MonoBehaviour
    {
        public OcclusionArea[] areas;
        [Tooltip("World-space openings where baked visibility misses sightlines through gaps.")]
        public Bounds[] exclusions;
        Camera view;
        bool original;
        bool inside;

        void OnEnable()
        {
            view = GetComponent<Camera>();
            original = view.useOcclusionCulling;
            inside = false;
            LateUpdate();
        }

        void LateUpdate()
        {
            // View volumes are world-axis aligned. Enter slightly inside the edge
            // so a bobbing camera doesn't toggle culling on every step.
            bool next = false;
            if (areas != null)
                foreach (var area in areas)
                {
                    if (!area || !area.gameObject.activeInHierarchy) continue;
                    var bounds = new Bounds(area.transform.position + area.center, area.size);
                    if (!inside) bounds.Expand(-1f);
                    if (!bounds.Contains(transform.position)) continue;
                    next = true;
                    break;
                }
            if (next && exclusions != null)
                foreach (var exclusion in exclusions)
                {
                    var bounds = exclusion;
                    // Stay out of baked culling until the camera has cleared the landing.
                    if (!inside) bounds.Expand(1f);
                    if (!bounds.Contains(transform.position)) continue;
                    next = false;
                    break;
                }
            inside = next;
            if (view.useOcclusionCulling != next) view.useOcclusionCulling = next;
        }

        void OnDisable()
        {
            if (view) view.useOcclusionCulling = original;
        }
    }
}
