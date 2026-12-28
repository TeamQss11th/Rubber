using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rubber.UI
{
    public sealed class PoolMenuLanguage : MonoBehaviour
    {
        const string Preference = "Settings.MenuLanguage";
        public static bool Korean { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadLanguage() => Korean = PlayerPrefs.GetString(Preference, "en") == "ko";

        public void AddCaption(TMP_Text label, string english, string korean)
        {
            int index = System.Array.FindIndex(captions, caption => caption.label == label);
            if (index < 0)
            {
                index = captions.Length;
                System.Array.Resize(ref captions, index + 1);
            }
            captions[index] = new Caption { label = label, english = english, korean = korean };
            Apply(Korean);
        }

        [System.Serializable]
        struct Caption
        {
            public TMP_Text label;
            public string english;
            public string korean;
            public float tracking;
        }

        [SerializeField] Button koreanButton, englishButton;
        [SerializeField] Graphic koreanMark, englishMark;
        [SerializeField] TMP_FontAsset koreanFont, englishFont;
        [SerializeField] Caption[] captions;

        void Awake()
        {
            koreanButton.onClick.AddListener(() => Choose(true));
            englishButton.onClick.AddListener(() => Choose(false));
            Apply(Korean);
        }

        void Choose(bool korean)
        {
            Korean = korean;
            Apply(korean);
            PlayerPrefs.SetString(Preference, korean ? "ko" : "en");
            PlayerPrefs.Save();
        }

        void Apply(bool korean)
        {
            var font = korean ? koreanFont : englishFont;
            foreach (var caption in captions)
            {
                var label = caption.label;
                label.font = font;
                label.fontSharedMaterial = font.material;
                label.characterSpacing = korean ? 0 : caption.tracking;
                label.text = korean ? caption.korean : caption.english;
            }

            Highlight(koreanButton, korean);
            Highlight(englishButton, !korean);
            if (koreanMark) koreanMark.enabled = korean;
            if (englishMark) englishMark.enabled = !korean;
        }

        static void Highlight(Button button, bool active)
        {
            var colors = button.colors;
            colors.normalColor = active ? new Color32(255, 202, 62, 255) : new Color32(168, 188, 203, 255);
            colors.selectedColor = Color.white;
            colors.highlightedColor = new Color32(255, 239, 184, 255);
            button.colors = colors;
        }
    }
}
