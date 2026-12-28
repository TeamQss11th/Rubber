using UnityEngine;
using UnityEngine.UI;

namespace Rubber.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class PoolKeyGuide : MonoBehaviour
    {
        [SerializeField] CanvasGroup settingsPage;
        [SerializeField] Button guideButton;
        [SerializeField, Min(.01f)] float switchSeconds = .43f;

        CanvasGroup guide;
        float progress;
        bool returning;

        void Awake() => guide = GetComponent<CanvasGroup>();

        void OnEnable()
        {
            returning = false;
            progress = 0;
            settingsPage.interactable = false;
            Draw();
        }

        public void Hide() => returning = true;

        void Update()
        {
            if (!returning && progress >= 1) return;
            float step = Mathf.Min(Time.unscaledDeltaTime, .05f) / switchSeconds;
            progress = Mathf.MoveTowards(progress, returning ? 0 : 1, step);
            Draw();
            if (!returning || progress > 0) return;

            gameObject.SetActive(false);
            guideButton.Select();
        }

        void OnDisable()
        {
            Position(settingsPage, 0);
            settingsPage.interactable = true;
        }

        void Draw()
        {
            // At the crossover only the blank margins overlap, keeping the text legible.
            const float slideFraction = .6f;
            Position(settingsPage, Mathf.SmoothStep(0, 1, progress / slideFraction));
            Position(guide, Mathf.SmoothStep(0, 1, (1 - progress) / slideFraction));
        }

        static void Position(CanvasGroup page, float hidden)
        {
            var rect = (RectTransform)page.transform;
            rect.anchoredPosition = new Vector2(hidden * rect.rect.width, 0);
        }
    }
}
