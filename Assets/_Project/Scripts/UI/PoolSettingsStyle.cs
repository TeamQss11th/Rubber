using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rubber.UI
{
    // The main menu and pause prefab share this drawer layout. Style the live rows
    // after GameSettingsUI has inserted walk motion, preserving their navigation.
    internal sealed class PoolSettingsStyle
    {
        static readonly Color Ink = new Color32(246, 247, 248, 255);
        static readonly Color Secondary = new Color32(213, 222, 228, 255);
        static readonly Color Rule = new Color32(255, 255, 255, 48);
        static readonly Color Focus = new Color32(255, 222, 173, 255);
        readonly Sprite round = Resources.Load<Sprite>("PoolSettings/Round");
        public static void Apply(Transform drawer)
        {
            var options = drawer.Find("Options/Content");
            var guide = drawer.Find("BackGround/Keys");
            if (!options || !guide) return; // Legacy menus have their own layout.
            var glass = new GameObject("Frosted glass", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)glass.transform;
            rect.SetParent(drawer, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(64, 4);
            rect.offsetMax = new Vector2(-6, -4);
            glass.AddComponent<SettingsGlass>();
            var style = new PoolSettingsStyle();
            style.Page(options, false);
            style.Page(guide, true);
            style.Controls(options);
        }

        static Image Decoration(Transform parent, string name, Vector2 centre, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.anchoredPosition = centre;
            rect.sizeDelta = size;
            rect.SetAsFirstSibling();
            return image;
        }

        void Pill(Image image, Color color, float radius = 24)
        {
            image.sprite = round;
            image.type = Image.Type.Sliced;
            // Keep the slice caps circular even on the thin slider rails.
            image.pixelsPerUnitMultiplier = round.border.x * 100f / (round.pixelsPerUnit * radius);
            image.color = color;
        }

        static void Tint(Selectable control, Color normal)
        {
            control.targetGraphic.color = Color.white;
            var colors = control.colors;
            colors.normalColor = normal;
            colors.highlightedColor = colors.selectedColor = Focus;
            colors.pressedColor = new Color32(232, 194, 153, 255);
            colors.fadeDuration = .13f;
            control.colors = colors;
        }

        public static void Language(Button button, bool active) =>
            Tint(button, active ? Ink : new Color32(194, 204, 211, 255));

        void Page(Transform page, bool guide)
        {
            page.parent.Find("Deep water").GetComponent<RawImage>().enabled = false;
            page.parent.Find("Edge").GetComponent<Image>().enabled = false;
            foreach (var text in page.GetComponentsInChildren<TMP_Text>(true))
                text.color = guide && text.horizontalAlignment == HorizontalAlignmentOptions.Right ? Focus : Ink;

            var title = page.Find(guide ? "Key guide" : "Settings").GetComponent<TMP_Text>();
            title.fontSize = 44;
            title.fontStyle |= FontStyles.Bold;
            page.Find("Rule").GetComponent<Image>().color = Rule;
            foreach (var section in guide ? new[] { "MOVEMENT", "ACTIONS" } : new[] { "AUDIO", "DISPLAY", "CONTROLS" })
            {
                var label = page.Find(section).GetComponent<TMP_Text>();
                label.color = Focus;
                label.fontSize = 20;
            }
            if (guide) page.Find("Press any key to go back").GetComponent<TMP_Text>().color = Secondary;
        }
        void Controls(Transform page)
        {
            var walk = page.Find("Walk motion label").GetComponent<TMP_Text>();
            foreach (var level in page.GetComponentsInChildren<PoolSliderReadout>(true))
                level.GetComponent<TMP_Text>().color = Secondary;

            foreach (var slider in page.GetComponentsInChildren<Slider>(true))
            {
                if (slider.name == "Walk Motion") slider.targetGraphic = walk;
                Tint(slider, Ink);
                var rect = (RectTransform)slider.transform;
                rect.anchoredPosition += Vector2.right * 15;
                rect.sizeDelta -= Vector2.right * 30;
                var track = (RectTransform)rect.Find("Track");
                var rail = (RectTransform)rect.Find("Rail");
                track.sizeDelta = new Vector2(248, 5);
                rail.sizeDelta = new Vector2(248, 54);
                rail.anchoredPosition = track.anchoredPosition = new Vector2(134, -27);
                Pill(track.GetComponent<Image>(), Rule, 2.5f);
                Pill(slider.fillRect.GetComponent<Image>(), Ink, 2.5f);
                var thumb = slider.handleRect.GetComponent<Image>();
                thumb.sprite = round;
                thumb.color = Color.white;
                thumb.rectTransform.sizeDelta = new Vector2(22, -32);
            }

            var toggle = page.Find("FullScreen").GetComponent<Toggle>();
            Tint(toggle, Ink);
            var trackOff = toggle.transform.Find("Outline").GetComponent<Image>();
            var trackOn = toggle.transform.Find("On").GetComponent<Image>();
            var dot = toggle.transform.Find("Centre").GetComponent<Image>();
            Pill(trackOff, new Color32(255, 255, 255, 64), 18);
            Pill(trackOn, new Color32(93, 161, 155, 255), 18);
            trackOn.rectTransform.sizeDelta = trackOff.rectTransform.sizeDelta = new Vector2(68, 36);
            trackOn.rectTransform.anchoredPosition = trackOff.rectTransform.anchoredPosition = new Vector2(514, -30);
            Pill(dot, Color.white);
            dot.transform.SetAsLastSibling();
            void MoveDot(bool on) => dot.rectTransform.anchoredPosition = new Vector2(on ? 530 : 498, -30);
            MoveDot(toggle.isOn);
            toggle.onValueChanged.AddListener(MoveDot);

            var resolution = page.Find("Resolution").GetComponent<TMP_Dropdown>();
            Tint(resolution, Ink);
            resolution.captionText.color = Secondary;
            Pill(resolution.template.GetComponent<Image>(), new Color32(42, 53, 64, 255), 14);
            var selector = Decoration(page, "Resolution field", new Vector2(484, -635),
                new Vector2(282, 48), Rule);
            Pill(selector, new Color32(255, 255, 255, 20), 14);
            Tint(resolution.itemText.GetComponentInParent<Toggle>(true), Ink);
            resolution.template.Find("Viewport/Content/Item/Selected").GetComponent<Image>().color = Ink;
            foreach (string part in new[] { "Resolution/Left", "Resolution/Right", "ControlKey/Upper",
                         "ControlKey/Lower", "Korean/Active", "English/Active" })
                page.Find(part).GetComponent<Image>().color = Secondary;
            page.Find("Divider").GetComponent<Image>().color = Rule;
            foreach (string name in new[] { "Korean", "English" })
                Language(page.Find(name).GetComponent<Button>(), PoolMenuLanguage.Korean == (name == "Korean"));

            Tint(page.Find("ControlKey").GetComponent<Button>(), Ink);
            Tint(page.Find("Back button").GetComponent<Button>(), Ink);
            var esc = page.Find("ESC").GetComponent<TMP_Text>();
            esc.color = Secondary;
            esc.alignment = TextAlignmentOptions.Center;
            var key = Decoration(page, "Esc key", new Vector2(103, -1010), new Vector2(76, 42), Rule);
            Pill(key, Rule, 11);
            page.Find("Back").GetComponent<TMP_Text>().rectTransform.anchoredPosition += Vector2.right * 10;
            esc.rectTransform.anchoredPosition = key.rectTransform.anchoredPosition;
            var close = page.Find("QuitSetting").GetComponent<Button>();
            close.transform.Find("Pool").GetComponent<RawImage>().enabled = false;
            close.GetComponent<Image>().color = Color.clear;
            var button = (RectTransform)close.transform;
            button.anchorMin = button.anchorMax = Vector2.up;
            button.anchoredPosition = new Vector2(590, -91);
            button.sizeDelta = Vector2.one * 54;
            Pill(close.GetComponent<Image>(), new Color32(255, 255, 255, 26));
            close.targetGraphic.enabled = false;
            foreach (float angle in new[] { -45f, 45f })
            {
                var line = Decoration(button, "Close stroke", new Vector2(27, -27), new Vector2(24, 2.5f), Ink);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
            }
            close.targetGraphic = close.GetComponent<Image>();
            var tint = close.colors;
            tint.normalColor = new Color(1, 1, 1, .1f);
            tint.highlightedColor = tint.selectedColor = new Color(1, 1, 1, .24f);
            tint.pressedColor = new Color(1, 1, 1, .35f);
            close.targetGraphic.color = Color.white;
            close.colors = tint;
        }
    }
}
