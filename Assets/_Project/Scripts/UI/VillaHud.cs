using Rubber.Core;
using Rubber.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rubber.UI
{
    public sealed class VillaHud : MonoBehaviour
    {
        [SerializeField] VillaGameFlow flow;
        [SerializeField] TMP_FontAsset latin, hangul;
        [SerializeField] TMP_Text objective, controls;
        [SerializeField] Image duck;
        [SerializeField] IslandDayCycle dayCycle;
        [SerializeField] Texture2D clockArt, duckArt, slash;
        [SerializeField] Texture2D[] digits;
        [SerializeField] Image pauseCard;
        [SerializeField] TMP_Text pauseTitle;
        [SerializeField] Button[] actions;

        static readonly Color Ivory = new Color32(255, 248, 226, 255);
        static readonly Color Gold = new Color32(255, 202, 62, 255);
        TMP_Text pauseHint;
        TMP_Text keyringHint;
        int lastKeyringState = -1;
        RectTransform dial;
        CanvasGroup[] restFade;
        float visibility = 1f;
        readonly RawImage[] numbers = new RawImage[4];
        int lastCount = -1, lastTotal = -1;
        bool korean, wasPaused;

        void Awake()
        {
            var count = (RectTransform)flow.counter.transform.parent;
            Place(count, Vector2.zero, 228, 67, 372, 66);
            duck.enabled = false;
            Art(count, "Collection duck", duckArt, 32, 33, 64, 64);
            Art(count, "Slash", slash, 144, 32, 14, 32).color = new Color(1, 1, 1, .72f);
            for (int i = 0; i < numbers.Length; i++)
            {
                bool current = i < 2;
                float x = current ? 89 + 27 * i : 169 + 21 * (i - 2);
                numbers[i] = Art(count, "Digit " + i, digits[0], x, current ? 34 : 30,
                    current ? 25 : 19, current ? 35 : 27);
            }

            // The top edge of the screen clips the upper half of the rotating disc.
            var clock = Art(transform, "Day and night", clockArt, 0, 0, 158, 158);
            clock.color = new Color(1, 1, 1, .42f);
            dial = clock.rectTransform;
            dial.anchorMin = dial.anchorMax = new Vector2(.5f, 1);

            Format(flow.counter, 32, latin);
            Place(flow.counter.rectTransform, Vector2.zero, 149, 33, 152, 62);
            pauseHint = Instantiate(flow.counter, transform);
            flow.counter.enabled = false;
            pauseHint.name = "Pause shortcut";
            Place(pauseHint.rectTransform, Vector2.right, -174, 67, 240, 56);
            keyringHint = Instantiate(pauseHint, transform);
            keyringHint.name = "Keyring status";
            Place(keyringHint.rectTransform, Vector2.one, -220, -248, 360, 44);
            keyringHint.gameObject.SetActive(false);
            objective.rectTransform.anchoredPosition = new Vector2(0, -119);
            controls.gameObject.SetActive(false);
            // Keep pause, settings and the collection celebration independent.
            restFade = new[] { Group(count.gameObject), Group(clock.gameObject),
                Group(pauseHint.gameObject), Group(objective.gameObject), Group(flow.reticle) };
            RefreshLanguage();
        }

        static CanvasGroup Group(GameObject target) =>
            target.TryGetComponent<CanvasGroup>(out var group) ? group : target.AddComponent<CanvasGroup>();

        void FadeForRest()
        {
            var rest = flow.input.Rest;
            bool resting = rest && rest.IsResting && !rest.IsStandingUp;
            float next = Mathf.MoveTowards(visibility, resting ? 0 : 1, Time.deltaTime / (resting ? 1.05f : .55f));
            if (next == visibility) return;
            visibility = next;
            float opacity = Mathf.SmoothStep(0, 1, visibility);
            foreach (var group in restFade) group.alpha = opacity;
        }

        void RefreshLanguage()
        {
            korean = PoolMenuLanguage.Korean;
            Format(pauseHint, 24, korean ? hangul : latin);
            Format(keyringHint, 22, korean ? hangul : latin);
            keyringHint.alignment = TextAlignmentOptions.Right;
            lastKeyringState = -1;
            pauseHint.alignment = TextAlignmentOptions.Right;
            pauseHint.text = "<color=#FFCA3E>ESC</color>   " + (korean ? "일시정지" : "Pause");

            var face = korean ? hangul : latin;
            Format(objective, 26, face);
            objective.text = korean ? "섬 곳곳에 숨은 러버덕을 수영장에 모아 보세요!" :
                "Find the ducks and bring them back to either pool.";
            StylePause(face);
        }

        void UpdateKeyring(bool playing)
        {
            var ring = flow.input.Keyring;
            int state = 0;
            if (playing && ring && !(flow.input.Rest && flow.input.Rest.IsResting))
            {
                if (Time.time < ring.HintUntil) state = ring.IsOut ? -2 : -3;
                else if (ring.Remaining > 0) state = Mathf.CeilToInt(ring.Remaining);
            }
            if (state == lastKeyringState) return;
            lastKeyringState = state;
            keyringHint.gameObject.SetActive(state != 0);
            if (state == -2) keyringHint.text = korean ? "F  키링 넣기" : "F  Put keyring away";
            else if (state == -3) keyringHint.text = korean ? "G  오리 내려놓기" : "G  Put duck down";
            else if (state > 0) keyringHint.text = korean ? $"키링  ·  {state}초" : $"Keyring  ·  {state}s";
        }

        void LateUpdate()
        {
            if (korean != PoolMenuLanguage.Korean) RefreshLanguage();
            bool playing = flow.CurrentPhase == VillaGameFlow.Phase.Playing && !LoadingScreenUI.IsLoading;
            UpdateKeyring(playing && !flow.ShowingHomecoming);
            var count = flow.counter.transform.parent.gameObject;
            if (count.activeSelf != playing)
            {
                count.SetActive(playing);
                pauseHint.gameObject.SetActive(playing);
            }
            bool showClock = playing && !flow.ShowingHomecoming;
            if (dial.gameObject.activeSelf != showClock) dial.gameObject.SetActive(showClock);
            bool paused = flow.pausePanel.activeInHierarchy;
            if (paused && !wasPaused) actions[0].Select();
            wasPaused = paused;
            bool hints = showClock && !flow.registry.IsComplete && flow.ElapsedSeconds < 10;
            if (objective.gameObject.activeSelf != hints)
            {
                objective.gameObject.SetActive(hints);
            }
            if (!playing) return;
            FadeForRest();
            if (hints) objective.alpha = Mathf.Clamp01(10 - flow.ElapsedSeconds);
            dial.localRotation = Quaternion.Euler(0, 0, -15f * dayCycle.hour);
            int found = flow.DisplayedProgress.ReturnedCount, total = flow.DisplayedProgress.TotalCount;
            if (found == lastCount && total == lastTotal) return;
            lastCount = found;
            lastTotal = total;
            numbers[0].texture = digits[found / 10 % 10];
            numbers[1].texture = digits[found % 10];
            numbers[2].texture = digits[total / 10 % 10];
            numbers[3].texture = digits[total % 10];
        }

        static RawImage Art(Transform parent, string name, Texture2D art, float x, float y, float w, float h)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.gameObject.layer = parent.gameObject.layer;
            image.rectTransform.SetParent(parent, false);
            Place(image.rectTransform, Vector2.zero, x, y, w, h);
            image.texture = art;
            image.raycastTarget = false;
            Contrast(image);
            return image;
        }

        void StylePause(TMP_FontAsset face)
        {
            flow.pausePanel.GetComponent<Image>().color = new Color32(6, 18, 35, 184);
            pauseCard.enabled = false;
            Format(pauseTitle, 51, face);
            pauseTitle.text = korean ? "일시정지" : "Paused";
            string[] labels = korean ? new[] { "계속하기", "설정", "다시 시작", "메인 메뉴" } :
                new[] { "Resume", "Settings", "Restart", "Main menu" };
            for (int i = 0; i < actions.Length; i++)
            {
                var b = actions[i];
                b.GetComponent<Image>().color = Color.clear;
                var label = b.GetComponentInChildren<TMP_Text>(true);
                Format(label, 30, face);
                label.color = Color.white;
                label.text = labels[i];
                b.targetGraphic = label;
                b.transition = Selectable.Transition.ColorTint;
                var colors = ColorBlock.defaultColorBlock;
                colors.normalColor = Ivory;
                colors.highlightedColor = new Color32(255, 227, 149, 255);
                colors.selectedColor = Gold;
                colors.pressedColor = new Color32(234, 165, 48, 255);
                b.colors = colors;
                b.navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = actions[(i + actions.Length - 1) % actions.Length],
                    selectOnDown = actions[(i + 1) % actions.Length]
                };
            }
        }

        static void Place(RectTransform rect, Vector2 anchor, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
        }

        static void Contrast(Graphic graphic)
        {
            if (!graphic.TryGetComponent<Shadow>(out var shadow))
                shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(1, -2);
            shadow.effectColor = new Color32(4, 16, 28, 175);
        }

        static void Format(TMP_Text label, float size, TMP_FontAsset face)
        {
            label.font = face;
            label.fontSharedMaterial = face.material;
            label.enableAutoSizing = false;
            label.fontSize = size;
            label.fontStyle = FontStyles.Normal;
            label.color = Ivory;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.richText = true;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            Contrast(label);
        }
    }
}
