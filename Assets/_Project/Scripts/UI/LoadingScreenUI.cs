using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LoadingScreenUI : MonoBehaviour
{
    public static bool IsLoading { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLoading() => IsLoading = false;
    [SerializeField] private Image fadeImage;
    [SerializeField] private GameObject loadingContent;
    [SerializeField] private Slider loadingBar;
    [SerializeField] private TMP_Text tipText;

    public bool IsConfigured => transform is RectTransform && fadeImage != null &&
        loadingContent != null && loadingBar != null && tipText != null &&
        fadeImage.transform.IsChildOf(transform) && loadingContent.transform.IsChildOf(transform) &&
        loadingContent != gameObject && !fadeImage.transform.IsChildOf(loadingContent.transform) &&
        loadingBar.transform.IsChildOf(loadingContent.transform) &&
        tipText.transform.IsChildOf(loadingContent.transform);

    public void ShowMenuLoading(GameObject root, Rubber.UI.VillaMenuBackground background, LoadingTips tips)
    {
        IsLoading = true;
        fadeImage.color = new Color(fadeImage.color.r,fadeImage.color.g,fadeImage.color.b,1);
        fadeImage.raycastTarget = true;
        loadingContent.SetActive(true);
        loadingBar.minValue=0;loadingBar.maxValue=1;loadingBar.wholeNumbers=false;loadingBar.interactable=false;
        loadingBar.SetValueWithoutNotify(0);
        tipText.text=tips != null ? tips.GetTip(0) : "Preparing the villa...";
        StartCoroutine(FinishMenuLoading(root,background));
    }
    private IEnumerator FinishMenuLoading(GameObject root, Rubber.UI.VillaMenuBackground background)
    {
        while(background && !background.Ready){loadingBar.SetValueWithoutNotify(background.LoadProgress);yield return null;}
        loadingBar.SetValueWithoutNotify(1);
        yield return null;
        loadingContent.SetActive(false);
        yield return Fade(1,0,.6f);
        Sfx.UI("ui_ready");
        IsLoading=false;Destroy(root);
    }

    public void Play(GameObject transitionRoot, string sceneName, float fadeDuration,
        float minimumLoadingTime, float tipInterval, LoadingTips tips)
    {
        IsLoading = true;
        Sfx.UI("ui_load", .38f, .23f);
        Time.timeScale = 1f;
        StartCoroutine(LoadScene(transitionRoot, sceneName, fadeDuration,
            minimumLoadingTime, tipInterval, tips));
    }

    private RenderTexture snapshot;
    private Material focus;
    private TMP_Text percent;

    private IEnumerator LoadScene(GameObject transitionRoot, string sceneName, float fadeDuration,
        float minimumLoadingTime, float tipInterval, LoadingTips tips)
    {
        loadingContent.SetActive(false);
        fadeImage.enabled = false;
        var view = new GameObject("Focus", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        view.rectTransform.SetParent(transitionRoot.transform, false);
        view.rectTransform.anchorMin = Vector2.zero;
        view.rectTransform.anchorMax = Vector2.one;
        view.rectTransform.offsetMin = view.rectTransform.offsetMax = Vector2.zero;
        focus = new Material(Resources.Load<Shader>("FocusLoading"));
        view.material = focus;
        percent = Instantiate(tipText, view.transform, false);
        percent.gameObject.SetActive(true);
        percent.rectTransform.anchorMin = percent.rectTransform.anchorMax = percent.rectTransform.pivot = Vector2.one * .5f;
        percent.rectTransform.sizeDelta = new Vector2(260, 100);
        percent.rectTransform.anchoredPosition = Vector2.zero;
        percent.alignment = TextAlignmentOptions.Center;
        percent.enableAutoSizing = false;
        percent.fontSize = 46;
        percent.color = new Color32(255, 247, 222, 255);
        percent.raycastTarget = false;
        percent.text = "0%";
        SetFocus(0);
        Capture(view);
        float duration = Mathf.Clamp(fadeDuration, .25f, .55f);
        float reveal = Mathf.Min(duration, .32f);
        for (float elapsed = 0; elapsed < reveal; elapsed += Mathf.Min(Time.unscaledDeltaTime, .08f))
        {
            SetFocus(Mathf.SmoothStep(0, 1, elapsed / reveal));
            yield return null;
        }
        // Present the fully visible overlay before scene preparation can stall the main thread.
        SetFocus(1);
        yield return null;

        var menuBackground = FindAnyObjectByType<Rubber.UI.VillaMenuBackground>();
        if (menuBackground) yield return menuBackground.PrepareForGame();

        var loading = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneName);
        loading.allowSceneActivation = false;
        // Unity can report the entire loading phase in one frame. Limit the
        // visual step even after a stall, without getting ahead of the loader.
        float shown = 0;
        while (shown < 95f)
        {
            float target = 95f * Mathf.Clamp01(loading.progress / .9f);
            shown = Mathf.MoveTowards(shown, target, Mathf.Min(5f, 180f * Time.unscaledDeltaTime));
            SetProgress(shown);
            yield return null;
        }
        loading.allowSceneActivation = true;
        while (!loading.isDone) yield return null;
        yield return null;
        var destination = FindAnyObjectByType<Rubber.UI.VillaMenuBackground>();
        while (destination && !destination.Ready) yield return null;
        Capture(view);
        while (shown < 100f)
        {
            shown = Mathf.MoveTowards(shown, 100f, Mathf.Min(1f, 45f * Time.unscaledDeltaTime));
            SetProgress(shown);
            yield return null;
        }
        for (float left = duration; left > 0; left -= Mathf.Min(Time.unscaledDeltaTime, .08f))
        {
            SetFocus(Mathf.SmoothStep(0, 1, left / duration));
            yield return null;
        }
        Sfx.UI("ui_ready");
        IsLoading = false;
        Destroy(transitionRoot);
    }

    // Render only the scene camera, without baking menu buttons or the HUD into the blur.
    private void Capture(RawImage view)
    {
        var cam = Camera.main;
        if (!cam) return;
        if (!snapshot)
        {
            snapshot = RenderTexture.GetTemporary(Mathf.Max(1, Screen.width / 2), Mathf.Max(1, Screen.height / 2), 24);
            snapshot.wrapMode = TextureWrapMode.Clamp;
            view.texture = snapshot;
        }
        var target = cam.targetTexture;
        var active = RenderTexture.active;
        try
        {
            cam.targetTexture = snapshot;
            cam.Render();
        }
        finally
        {
            cam.targetTexture = target;
            RenderTexture.active = active;
        }
    }

    private void SetProgress(float value)
    {
        focus.SetFloat("_Progress", value / 100f);
        percent.SetText("{0}%", Mathf.FloorToInt(value));
    }

    private void SetFocus(float amount)
    {
        focus.SetFloat("_Amount", amount);
        percent.alpha = Mathf.SmoothStep(0, 1, (amount - .42f) / .58f);
    }

    private void OnDestroy()
    {
        if (snapshot) RenderTexture.ReleaseTemporary(snapshot);
        if (focus) Destroy(focus);
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float elapsed = 0f;
        Color color = fadeImage.color;
        color.a = from;
        fadeImage.color = color;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            color.a = Mathf.Lerp(from, to, elapsed / duration);
            fadeImage.color = color;
            yield return null;
        }
        color.a = to;
        fadeImage.color = color;
    }
}
