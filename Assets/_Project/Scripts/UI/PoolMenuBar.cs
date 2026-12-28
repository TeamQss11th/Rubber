using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rubber.UI
{
    public sealed class PoolMenuBar : MonoBehaviour
    {
        [SerializeField] Button[] choices;
        [UnityEngine.Serialization.FormerlySerializedAs("underline")]
        [SerializeField] RectTransform focusDot;
        [SerializeField] RectTransform quitDot;
        [SerializeField] Button confirmQuit;
        [SerializeField] GameObject settings, confirmation;
        [SerializeField] Button cancelQuit;
        [UnityEngine.Serialization.FormerlySerializedAs("closeSettings")]
        [SerializeField] Selectable firstSetting;
        [SerializeField] CanvasGroup intro;
        [SerializeField] RawImage credit;

        int current;
        GameObject popup;
        Vector2 lastPointer;
        static bool introShown;
        public bool IsIntroducing => intro && intro.gameObject.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetIntro() => introShown = false;

        void Awake()
        {
            var title = (RectTransform)transform.parent.Find("Title");
            var stack = (RectTransform)transform;
            title.anchorMin = title.anchorMax = new Vector2(.25f, .666f);
            title.anchoredPosition = Vector2.zero;
            stack.anchorMin = stack.anchorMax = new Vector2(.25f, .32f);
            stack.anchoredPosition = Vector2.zero;
            stack.sizeDelta = new Vector2(300, 320);
            for (int i = 0; i < choices.Length; i++)
            {
                var rect = (RectTransform)choices[i].transform;
                rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
                rect.sizeDelta = new Vector2(288, 96);
                var label = choices[i].GetComponentInChildren<TMPro.TMP_Text>(true);
                label.fontSize = 34;
                rect.anchoredPosition = new Vector2(0, (1 - i) * 110);
                var navigation = choices[i].navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = choices[(i+choices.Length-1)%choices.Length];
                navigation.selectOnDown = choices[(i+1)%choices.Length];
                navigation.selectOnLeft = navigation.selectOnRight = null;
                choices[i].navigation = navigation;
            }
            if (focusDot) focusDot.gameObject.SetActive(false);
            if (quitDot) quitDot.gameObject.SetActive(false);
            for (int i = 0; i < choices.Length; i++)
                MenuRipple.Attach(choices[i]);
            MenuRipple.Attach(cancelQuit);
            MenuRipple.Attach(confirmQuit);
        }

        IEnumerator Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (!introShown && intro && credit)
            {
                introShown = true;
                foreach (var option in choices) option.interactable = false;
                intro.gameObject.SetActive(true);
                const float blackHold = .3f;
                const float menuFadeStart = 2.1f + blackHold;
                const float menuFadeDuration = .9f;
                float time = 0;
                while (time < menuFadeStart + menuFadeDuration)
                {
                    float appear = Mathf.SmoothStep(0, 1, (time - .15f) / .55f);
                    float fade = Mathf.SmoothStep(0, 1, (time - 1.65f) / .45f);
                    credit.color = new Color(1, 1, 1, appear * (1 - fade));
                    intro.alpha = 1 - Mathf.SmoothStep(0, 1, (time - menuFadeStart) / menuFadeDuration);
                    yield return null;
                    time += Mathf.Min(Time.unscaledDeltaTime, .08f);
                }
                intro.gameObject.SetActive(false);
                foreach (var option in choices) option.interactable = true;
            }
            Select(0);
        }

        void Select(int index)
        {
            current = index;
            choices[index].Select();
        }

        void LateUpdate()
        {
            var events = EventSystem.current;
            if (!events || IsIntroducing || LoadingScreenUI.IsLoading) return;

            GameObject open = confirmation.activeInHierarchy ? confirmation :
                settings.activeInHierarchy ? settings : null;
            if (popup != open)
            {
                popup = open;
                foreach (Button option in choices) option.interactable = !open;
                if (open) (open == confirmation ? cancelQuit : firstSetting).Select();
                else Select(current);
            }
            if (open == confirmation)
            {
                if (!events.currentSelectedGameObject && cancelQuit.IsInteractable()) cancelQuit.Select();
            }
            if (open) return;

            Vector2 pointer = Mouse.current != null ? Mouse.current.position.ReadValue() : lastPointer;
            bool moved = pointer != lastPointer;
            lastPointer = pointer;
            for (int i = 0; i < choices.Length; ++i)
            {
                var option = choices[i];
                if (moved && RectTransformUtility.RectangleContainsScreenPoint(
                        (RectTransform)option.transform, pointer))
                {
                    Select(i);
                    break;
                }
                if (events.currentSelectedGameObject == option.gameObject && i != current)
                    Select(i);
            }
            if (!events.currentSelectedGameObject) choices[current].Select();
        }
    }
}
