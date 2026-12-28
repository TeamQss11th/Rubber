using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rubber.UI
{
    // Animate the lettering, leaving the button's navigation and hit area fixed.
    public sealed class MenuRipple : MaskableGraphic
    {
        Button button;
        RectTransform label;
        Vector3 originalScale;
        float progress;

        public static void Attach(Button target)
        {
            if (!target || !target.TryGetComponent(out RectTransform parent)) return;
            var text = target.GetComponentInChildren<TMP_Text>(true);
            if (!text) return;
            var node = new GameObject("Waterline", typeof(RectTransform), typeof(MenuRipple));
            node.layer = target.gameObject.layer;
            var ripple = node.GetComponent<MenuRipple>();
            ripple.raycastTarget = false;
            ripple.button = target;
            ripple.label = text.rectTransform;
            ripple.originalScale = ripple.label.localScale;
            var rect = ripple.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(text.fontSize * 2.15f, 12);
            rect.anchoredPosition = Vector2.down * (text.fontSize * .8f);
        }

        void LateUpdate()
        {
            var events = EventSystem.current;
            bool focused = events && events.currentSelectedGameObject == button.gameObject && button.IsInteractable();
            float next = Mathf.MoveTowards(progress, focused ? 1 : 0, Time.unscaledDeltaTime / (focused ? .23f : .15f));
            if (next == progress) return;
            progress = next;
            label.localScale = originalScale * (1 + .07f * Mathf.SmoothStep(0, 1, progress));
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            if (label) label.localScale = originalScale;
            progress = 0;
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (progress <= 0) return;
            float t = Mathf.SmoothStep(0, 1, progress);
            float width = rectTransform.rect.width * t;
            const int segments = 32;
            for (int i = 0; i <= segments; ++i)
            {
                float u = (float)i / segments;
                float taper = Mathf.Sin(u * Mathf.PI);
                float y = 1.7f * Mathf.Sin((u * 2 - t) * Mathf.PI);
                var tint = new Color(1, .83f, .47f, Mathf.Clamp01(taper * 3) * t);
                float x = (u - .5f) * width;
                float r = .55f + .94f * taper;
                mesh.AddVert(new Vector3(x, y + r), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x, y - r), tint, Vector2.zero);
                if (i == 0) continue;
                int k = i * 2;
                mesh.AddTriangle(k - 2, k, k - 1);
                mesh.AddTriangle(k - 1, k, k + 1);
            }
        }
    }
}
