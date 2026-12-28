using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class GameSettingsUI : MonoBehaviour
{
    public bool managedByGameFlow;
    public bool IsSettingsOpen => settingsPanel && settingsPanel.activeSelf;
    public event System.Action SettingsClosed;
    private const string MasterMixerParameter = "MasterVolume";
    private const string BgmMixerParameter = "BgmVolume";
    private const string SfxMixerParameter = "SfxVolume";
    private const string AmbienceMixerParameter = "AmbienceVolume";

    private const string MasterVolumeKey = "Settings.MasterVolume";
    private const string BgmVolumeKey = "Settings.BgmVolume";
    private const string SfxVolumeKey = "Settings.SfxVolume";
    private const string AmbienceVolumeKey = "Settings.AmbienceVolume";
    private const string SensitivityKey = "Settings.Sensitivity";
    private const string WalkMotionKey = "Settings.WalkMotion";
    private const string FullScreenKey = "Settings.FullScreen";
    private const string ResolutionWidthKey = "Settings.ResolutionWidth";
    private const string ResolutionHeightKey = "Settings.ResolutionHeight";

    public static float BgmVolume { get; private set; } = 1f;
    public static float SfxVolume { get; private set; } = 1f;
    public static float AmbienceVolume { get; private set; } = 1f;
    public static float Sensitivity { get; private set; } = 1f;
    public static float WalkMotion { get; private set; } = .6f;

    [Header("Panel")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject uiBackground;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private GameObject quitConfirmPanel;
    [SerializeField] private Button confirmQuitButton;
    [SerializeField] private Button cancelQuitButton;
    [SerializeField] private Button controlKeyButton;
    [SerializeField] private GameObject controlKeyBackground;

    [Header("Audio")]
    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Slider bgmVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private Slider ambienceVolumeSlider;
    [SerializeField] private Slider sensitivitySlider;

    [Header("Display")]
    [SerializeField] private Toggle fullScreenToggle;
    [SerializeField] private TMP_Dropdown resolutionDropdown;
    [SerializeField] private Button applyButton;

    private readonly List<Resolution> resolutions = new List<Resolution>();
    private int controlKeyOpenedFrame = -1;

    private void Start()
    {
        LoadSettings();
        AddWalkMotionSetting();
        BuildResolutionOptions();
        ConnectEvents();
        settingsPanel.SetActive(false);
        Rubber.UI.PoolSettingsStyle.Apply(settingsPanel.transform);
        if (quitConfirmPanel) quitConfirmPanel.SetActive(false);
        controlKeyBackground.SetActive(false);
        uiBackground.SetActive(false);
    }

    // The pool menu uses sibling captions and readouts. Legacy scenes nest the label.
    private void AddWalkMotionSetting()
    {
        var parent = sensitivitySlider.transform.parent;
        var slider = Instantiate(sensitivitySlider, parent);
        slider.name = "Walk Motion";
        slider.wholeNumbers = false;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(WalkMotion);
        var label = slider.GetComponentInChildren<TMP_Text>(true);
        if (label)
        {
            label.text = "Walk Motion";
            foreach (string row in new[] { "Sound", "SoundText" })
                if (parent.Find(row) is RectTransform panel)
                    panel.anchoredPosition += Vector2.up * 46;
            ((RectTransform)sensitivitySlider.transform).anchoredPosition += Vector2.up * 46;
            ((RectTransform)slider.transform).anchoredPosition += Vector2.down * 46;
        }
        else
        {
            var source = parent.GetComponentsInChildren<TMP_Text>(true);
            var caption = System.Array.Find(source, t => t.name == "Sensitivity" && t.transform.parent == parent);
            var level = parent.Find("Sensitivity level");
            if (!caption || !level) { Destroy(slider.gameObject); return; }
            label = Instantiate(caption, parent);
            label.name = "Walk motion label";
            var readout = Instantiate(level.GetComponent<Rubber.UI.PoolSliderReadout>(), parent);
            readout.Bind(slider);
            readout.name = "Walk motion level";
            // Fit three control rows between the language row and the footer rule.
            if (parent.Find("CONTROLS") is RectTransform heading)
                heading.anchoredPosition += Vector2.up * 14;
            foreach (var item in new[] { sensitivitySlider.transform, caption.transform, level })
                ((RectTransform)item).anchoredPosition += Vector2.up * 21;
            foreach (var item in new[] { slider.transform, label.transform, readout.transform })
                ((RectTransform)item).anchoredPosition += Vector2.down * 33;
            ((RectTransform)controlKeyButton.transform).anchoredPosition += Vector2.down * 24;
            var language = parent.root.GetComponentInChildren<Rubber.UI.PoolMenuLanguage>(true);
            if (language) language.AddCaption(label, "Walk motion", "걷기 시점 흔들림");
            else label.text = "Walk motion";
        }
        label.enableAutoSizing = true;
        label.fontSizeMin = 19f;
        label.fontSizeMax = label.fontSize;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        slider.onValueChanged.AddListener(value =>
        {
            WalkMotion = value;
            PlayerPrefs.SetFloat(WalkMotionKey, value);
        });
    }

    private void ConnectEvents()
    {
        if (openButton) openButton.onClick.AddListener(OpenSettings);
        closeButton.onClick.AddListener(CloseSettings);
        if (applyButton != null)
            applyButton.onClick.AddListener(ApplySettings);
        masterVolumeSlider.onValueChanged.AddListener(_ => ApplySettings());
        bgmVolumeSlider.onValueChanged.AddListener(_ => ApplySettings());
        sfxVolumeSlider.onValueChanged.AddListener(_ => ApplySettings());
        ambienceVolumeSlider.onValueChanged.AddListener(_ => ApplySettings());
        sensitivitySlider.onValueChanged.AddListener(_ => ApplySettings());
        fullScreenToggle.onValueChanged.AddListener(on => { ApplySettings(); Sfx.UI(on ? "ui_on" : "ui_off"); });
        resolutionDropdown.onValueChanged.AddListener(_ => { ApplySettings(); Sfx.UI("ui_select"); });
        if (quitButton) quitButton.onClick.AddListener(OpenQuitConfirm);
        if (confirmQuitButton) confirmQuitButton.onClick.AddListener(QuitGame);
        if (cancelQuitButton) cancelQuitButton.onClick.AddListener(CloseQuitConfirm);
        controlKeyButton.onClick.AddListener(ToggleControlKeyBackground);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (!managedByGameFlow) CloseTopUI();
            return;
        }

        if (controlKeyBackground.activeSelf && Time.frameCount > controlKeyOpenedFrame && AnyInputPressed())
            HideControlKeys();
    }

    private void CloseTopUI()
    {
        if (resolutionDropdown && resolutionDropdown.IsExpanded)
        {
            resolutionDropdown.Hide();
            return;
        }

        if (controlKeyBackground.activeSelf)
        {
            HideControlKeys();
            return;
        }

        if (quitConfirmPanel && quitConfirmPanel.activeSelf)
        {
            CloseQuitConfirm();
            return;
        }

        if (settingsPanel.activeSelf)
            CloseSettings();
    }
    public void HandleBack() => CloseTopUI();

    private bool AnyInputPressed()
    {
        bool keyboardPressed = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        bool mousePressed = Mouse.current != null &&
            (Mouse.current.leftButton.wasPressedThisFrame ||
             Mouse.current.rightButton.wasPressedThisFrame ||
             Mouse.current.middleButton.wasPressedThisFrame ||
             Mouse.current.forwardButton.wasPressedThisFrame ||
             Mouse.current.backButton.wasPressedThisFrame);

        return keyboardPressed || mousePressed;
    }

    private void LoadSettings()
    {
        float masterVolume = PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
        BgmVolume = PlayerPrefs.GetFloat(BgmVolumeKey, 1f);
        SfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, 1f);
        AmbienceVolume = PlayerPrefs.GetFloat(AmbienceVolumeKey, 1f);
        Sensitivity = PlayerPrefs.GetFloat(SensitivityKey, 1f);
        WalkMotion = Mathf.Clamp01(PlayerPrefs.GetFloat(WalkMotionKey, .6f));
        bool fullScreen = PlayerPrefs.GetInt(FullScreenKey, Screen.fullScreen ? 1 : 0) == 1;

        masterVolumeSlider.SetValueWithoutNotify(masterVolume);
        bgmVolumeSlider.SetValueWithoutNotify(BgmVolume);
        sfxVolumeSlider.SetValueWithoutNotify(SfxVolume);
        ambienceVolumeSlider.SetValueWithoutNotify(AmbienceVolume);
        sensitivitySlider.SetValueWithoutNotify(Sensitivity);
        fullScreenToggle.SetIsOnWithoutNotify(fullScreen);

        ApplyMixerVolumes(masterVolume, BgmVolume, SfxVolume, AmbienceVolume);
        Screen.fullScreen = fullScreen;
    }

    private void BuildResolutionOptions()
    {
        resolutions.Clear();
        resolutionDropdown.ClearOptions();

        List<string> options = new List<string>();
        int savedWidth = PlayerPrefs.GetInt(ResolutionWidthKey, 1920);
        int savedHeight = PlayerPrefs.GetInt(ResolutionHeightKey, 1080);
        int selectedIndex = 0;
        float nearestDistance = float.PositiveInfinity;

        foreach (Resolution resolution in Screen.resolutions)
        {
            bool alreadyAdded = resolutions.Exists(item =>
                item.width == resolution.width && item.height == resolution.height);

            if (alreadyAdded)
                continue;

            resolutions.Add(resolution);
            options.Add($"{resolution.width} x {resolution.height}");

            float distance = Mathf.Abs(resolution.width - savedWidth) + Mathf.Abs(resolution.height - savedHeight);
            if (distance < nearestDistance)
            { nearestDistance = distance; selectedIndex = resolutions.Count - 1; }
        }

        if (resolutions.Count == 0)
        {
            resolutions.Add(new Resolution { width = Mathf.Max(640, savedWidth), height = Mathf.Max(480, savedHeight) });
            options.Add($"{resolutions[0].width} x {resolutions[0].height}");
        }

        resolutionDropdown.AddOptions(options);
        resolutionDropdown.SetValueWithoutNotify(selectedIndex);
        resolutionDropdown.RefreshShownValue();

        Resolution selectedResolution = resolutions[selectedIndex];
        Screen.SetResolution(selectedResolution.width, selectedResolution.height, fullScreenToggle.isOn);
    }

    public void OpenSettings()
    {
        uiBackground.SetActive(true);
        settingsPanel.SetActive(true);
        Sfx.UI("ui_open");
        if (managedByGameFlow) masterVolumeSlider.Select();
    }

    public void CloseSettings()
    {
        if (settingsPanel.activeSelf) Sfx.UI("ui_close");
        if (settingsPanel.activeInHierarchy && settingsPanel.TryGetComponent(out Rubber.UI.PoolMenuDrawer drawer))
            drawer.Close(FinishCloseSettings);
        else
            FinishCloseSettings();
    }

    private void FinishCloseSettings()
    {
        settingsPanel.SetActive(false);
        controlKeyBackground.SetActive(false);
        uiBackground.SetActive(false);
        SettingsClosed?.Invoke();
    }

    public void ToggleControlKeyBackground()
    {
        if (controlKeyBackground.activeSelf)
        {
            HideControlKeys();
            return;
        }
        Sfx.UI("ui_controls");
        controlKeyBackground.SetActive(true);
        controlKeyOpenedFrame = Time.frameCount;
    }

    private void HideControlKeys()
    {
        Sfx.UI("ui_back");
        if (controlKeyBackground.TryGetComponent(out Rubber.UI.PoolKeyGuide guide))
            guide.Hide();
        else
            controlKeyBackground.SetActive(false);
    }

    public void QuitGame()
    {
        Sfx.UI("ui_exit");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OpenQuitConfirm()
    {
        uiBackground.SetActive(true);
        Sfx.UI("ui_confirm");
        quitConfirmPanel.SetActive(true);
    }

    public void CloseQuitConfirm()
    {
        Sfx.UI("ui_back");
        if (quitConfirmPanel.activeInHierarchy && quitConfirmPanel.TryGetComponent(out Rubber.UI.PoolMenuDrawer drawer))
            drawer.Close(FinishCloseQuitConfirm);
        else
            FinishCloseQuitConfirm();
    }

    private void FinishCloseQuitConfirm()
    {
        quitConfirmPanel.SetActive(false);
        uiBackground.SetActive(false);
    }

    public void ApplySettings()
    {
        if (resolutionDropdown.value < 0 || resolutionDropdown.value >= resolutions.Count)
            return;

        float masterVolume = masterVolumeSlider.value;
        BgmVolume = bgmVolumeSlider.value;
        SfxVolume = sfxVolumeSlider.value;
        AmbienceVolume = ambienceVolumeSlider.value;
        Sensitivity = sensitivitySlider.value;
        bool isFullScreen = fullScreenToggle.isOn;
        Resolution resolution = resolutions[resolutionDropdown.value];

        ApplyMixerVolumes(masterVolume, BgmVolume, SfxVolume, AmbienceVolume);
        Screen.SetResolution(resolution.width, resolution.height, fullScreenToggle.isOn);

        PlayerPrefs.SetFloat(MasterVolumeKey, masterVolume);
        PlayerPrefs.SetFloat(BgmVolumeKey, BgmVolume);
        PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
        PlayerPrefs.SetFloat(AmbienceVolumeKey, AmbienceVolume);
        PlayerPrefs.SetFloat(SensitivityKey, Sensitivity);
        PlayerPrefs.SetInt(FullScreenKey, isFullScreen ? 1 : 0);
        PlayerPrefs.SetInt(ResolutionWidthKey, resolution.width);
        PlayerPrefs.SetInt(ResolutionHeightKey, resolution.height);
        PlayerPrefs.Save();
    }

    private void ApplyMixerVolumes(float master, float bgm, float sfx, float ambience)
    {
        if (audioMixer == null)
        {
            Debug.LogError("GameSettingsUI의 Audio Mixer가 연결되지 않았습니다.", this);
            return;
        }

        SetMixerVolume(MasterMixerParameter, master);
        SetMixerVolume(BgmMixerParameter, bgm);
        SetMixerVolume(SfxMixerParameter, sfx);
        SetMixerVolume(AmbienceMixerParameter, ambience);
    }

    private void SetMixerVolume(string parameterName, float volume)
    {
        float decibel = volume <= 0.0001f ? -80f : Mathf.Log10(volume) * 20f;
        audioMixer.SetFloat(parameterName, decibel);
    }
}
