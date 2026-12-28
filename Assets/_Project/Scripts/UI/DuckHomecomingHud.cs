using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rubber.Core
{
    internal static class DuckHomecomingHud
    {
        public static IEnumerator Show(TMP_Text counter, GameObject results, int count)
        {
            var hud = counter.canvas.transform;
            var objective = hud.Find("Objective");
            if (objective) objective.gameObject.SetActive(false);
            var icon = counter.transform.parent.Find("Duck");
            var visibleIcon = counter.transform.parent.Find("Collection duck");
            if (icon && !icon.parent.Find("Homecoming badge")) Pin(visibleIcon ? visibleIcon : icon);

            var card = Rect("Duck homecoming", hud, new Vector2(604, 158), Vector2.zero);
            card.SetAsFirstSibling();
            card.anchorMin = card.anchorMax = new Vector2(.5f, 1);
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            var panel = card.gameObject.AddComponent<UnityEngine.UI.Image>();
            panel.raycastTarget = false;
            var source = results.transform.Find("Card");
            if (source && source.TryGetComponent(out UnityEngine.UI.Image frame))
                panel.sprite = frame.sprite;
            if (icon && icon.TryGetComponent(out UnityEngine.UI.Image duck))
            {
                var stamp = Rect("Duck", card, new Vector2(98, 98), new Vector2(-216, 0));
                var image = stamp.gameObject.AddComponent<UnityEngine.UI.Image>();
                image.sprite = duck.sprite;
                image.raycastTarget = false;
                Pin(stamp);
            }

            bool ko = Rubber.UI.PoolMenuLanguage.Korean;
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>(ko ?
                "Fonts & Materials/NotoSansKR-Bold SDF" : "Fonts & Materials/Manrope-Bold SDF");
            if (!font) { font = counter.font; ko = false; }
            void Line(string name, string text, float y, int size, Color32 color)
            {
                var rect = Rect(name, card, new Vector2(416, 48), new Vector2(69, y));
                var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
                label.raycastTarget = false;
                label.font = font;
                label.fontSize = size;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.color = color;
                label.text = text;
            }
            Line("Category", ko ? "업적 달성" : "ACHIEVEMENT UNLOCKED", 43, 18, new Color32(137, 79, 16, 255));
            Line("Title", ko ? "한 마리도 빠짐없이" : "No Duck Left Behind", 5, 36, new Color32(22, 68, 71, 255));
            Line("Goal", ko ? $"오리 {count}마리를 모두 수영장으로 데려오기" : $"Bring all {count} ducks back to the pools.",
                -39, 21, new Color32(73, 72, 62, 255));

            const float duration = 5.2f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float enter = Mathf.SmoothStep(0, 1, t / .42f);
                float exit = Mathf.SmoothStep(0, 1, (t - duration + .55f) / .55f);
                group.alpha = enter * (1 - exit);
                card.anchoredPosition = new Vector2(0, -67 - 38 * enter + 18 * exit);
                yield return null;
            }
            Object.Destroy(card.gameObject);
        }

        private static void Pin(Transform icon)
        {
            var target = (RectTransform)icon;
            var rect = Rect("Homecoming badge", icon.parent, target.sizeDelta * 1.08f, target.anchoredPosition);
            rect.anchorMin = target.anchorMin;
            rect.anchorMax = target.anchorMax;
            rect.SetSiblingIndex(icon.GetSiblingIndex());
            rect.gameObject.AddComponent<HomecomingBadge>().raycastTarget = false;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 offset)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = offset;
            return rect;
        }
    }
}
