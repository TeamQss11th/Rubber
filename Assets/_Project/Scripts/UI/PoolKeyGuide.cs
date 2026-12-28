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

        void Awake()
        {
            guide = GetComponent<CanvasGroup>();
            var language = transform.root.GetComponentInChildren<PoolMenuLanguage>(true);
            if (language && transform.Find("Keys/Flashlight") is Transform lightLabel)
                language.AddCaption(lightLabel.GetComponent<TMPro.TMP_Text>(), "Duck keyring", "오리 키링");
            var drop = transform.Find("Keys/Drop duck");
            var key = transform.Find("Keys/G");
            if (!language || !drop || !key) return;

            // Use the same action rows in the menu and the pause drawer.
            var action = drop.GetComponent<TMPro.TMP_Text>();
            var binding = key.GetComponent<TMPro.TMP_Text>();
            var rest = Instantiate(action, drop.parent);
            var restKey = Instantiate(binding, key.parent);
            rest.name = "Rest";
            restKey.name = "R";
            rest.rectTransform.anchoredPosition += Vector2.down * 216f;
            restKey.rectTransform.anchoredPosition += Vector2.down * 216f;
            restKey.text = "R";
            language.AddCaption(action, "Drop / throw", "내려놓기 / 던지기");
            language.AddCaption(binding, "Tap / hold G", "G 짧게 / 길게");
            language.AddCaption(rest, "Rest / stand up", "휴식 / 일어나기");
        }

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
