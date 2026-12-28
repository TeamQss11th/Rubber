using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rubber.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class PoolMenuDrawer : MonoBehaviour, IPointerMoveHandler
    {
        [SerializeField] CanvasGroup title, menu, shade;
        [SerializeField] Color shadeColor = new Color(0, 0, 0, .42f);
        [SerializeField] CanvasGroup settingsLogo;
        [SerializeField] bool centered;
        [SerializeField, Min(.01f)] float openSeconds = .32f;
        [SerializeField, Min(.01f)] float closeSeconds = .23f;

        RectTransform panel;
        CanvasGroup controls;
        GameObject lastFocus;
        float progress;
        Action onClosed;

        void Awake()
        {
            panel = (RectTransform)transform;
            controls = GetComponent<CanvasGroup>();
            if (settingsLogo) settingsLogo.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            onClosed = null;
            controls.interactable = true;
            shade.GetComponent<Image>().color = shadeColor;
            progress = 0;
            Draw();
        }

        public void Close(Action finish)
        {
            if (onClosed != null) return;
            controls.interactable = false;
            onClosed = finish;
        }

        public void OnPointerMove(PointerEventData data)
        {
            var hit = data.pointerCurrentRaycast.gameObject;
            if (centered && progress == 1 && hit && hit.TryGetComponent(out Button button) && button.IsInteractable())
                button.Select();
        }

        void LateUpdate()
        {
            if (centered || !EventSystem.current) return;
            var focus = EventSystem.current.currentSelectedGameObject;
            if (focus == lastFocus) return;
            lastFocus = focus;
            if (!focus || !focus.transform.IsChildOf(panel)) return;

            // TMP positions the dropdown rows after selecting the current resolution.
            var list = focus.GetComponentInParent<ScrollRect>();
            if (!list || !list.viewport || !list.content) return;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(list.viewport, focus.transform);
            var view = list.viewport.rect;
            float shift = Mathf.Max(0, view.yMin - bounds.min.y) - Mathf.Max(0, bounds.max.y - view.yMax);
            if (Mathf.Approximately(shift, 0)) return;
            list.StopMovement();
            list.content.anchoredPosition += Vector2.up * shift;
        }

        void Update()
        {
            bool closing = onClosed != null;
            if (!closing && progress >= 1) return;

            float duration = closing ? closeSeconds : openSeconds;
            // A slow first frame after opening the menu shouldn't skip the slide.
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            progress = Mathf.MoveTowards(progress, closing ? 0 : 1, dt / duration);
            Draw();
            if (closing && progress <= 0)
            {
                var finish = onClosed;
                onClosed = null;
                finish();
            }
        }

        void Draw()
        {
            float amount = Mathf.SmoothStep(0, 1, progress);
            if (centered)
            {
                controls.alpha = amount;
                panel.localScale = Vector3.one * Mathf.Lerp(.96f, 1, amount);
            }
            else
            {
                panel.anchoredPosition = new Vector2((1 - amount) * panel.rect.width, 0);
            }

            if (title) title.alpha = centered ? Mathf.Clamp01(1 - amount * 3f) : 1;
            shade.alpha = amount;
            if (menu) menu.alpha = Mathf.Clamp01(1 - amount * (centered ? 3f : 1.5f));
        }
    }
}
