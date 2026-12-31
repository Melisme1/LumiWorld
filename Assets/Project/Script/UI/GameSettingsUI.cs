using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Redesigned Settings modal implementing P-14 using LumiWorldUITheme. Used in game and on the Main Menu.
/// Tabs: Audio (mute + BGM/SFX sliders), Display (full screen, resolution, quality, frame rate),
/// Controls (read-only key list) and Account (player + Home + Log out).
/// </summary>
[DisallowMultipleComponent]
public class GameSettingsUI : MonoBehaviour
{
    public static GameSettingsUI Instance { get; private set; }

    private enum SettingsTab
    {
        Audio = 0,
        Display = 1,
        Controls = 2,
        Account = 3
    }

    private const int TabCount = 4;
    private const float WindowWidth = 640f;
    private const float WindowHeight = 474f;
    private const float BodyWidth = 592f;
    private const float BodyHeight = 306f;
    private const float RowWidth = BodyWidth - 36f;

    // Read-only key list for the Controls tab (keyboard and mouse only in this release).
    private static readonly string[,] ControlRows =
    {
        { "Move camera", "W A S D / Arrow keys  (Shift = faster)" },
        { "Rotate camera", "Q / E  ·  hold right mouse" },
        { "Pan", "Hold middle mouse  ·  drag empty ground" },
        { "Zoom", "Mouse wheel  ·  Alt + right drag" },
        { "Orbit around the island", "Alt + left drag" },
        { "Place a card", "Drag it from the deck onto a hex" },
        { "Rotate while placing", "R or E (clockwise)  ·  Q" },
        { "Cancel placement", "Esc  ·  right click" },
        { "Open a habitat or building", "Left click it" },
        { "Close a window / Settings", "Esc" },
        { "Login form", "Tab next field  ·  Enter submit" },
    };

    // Approved P-14 slider accent color (#0E87EB)
    private static readonly Color SliderBlue = new Color(0.055f, 0.529f, 0.922f, 1f);

    private Canvas _canvas;
    private GameObject _backdropGo;
    private RectTransform _windowRect;

    private readonly Image[] _tabBg = new Image[TabCount];
    private readonly Image[] _tabIcon = new Image[TabCount];
    private readonly TextMeshProUGUI[] _tabLabel = new TextMeshProUGUI[TabCount];
    private readonly Shadow[] _tabShadow = new Shadow[TabCount];

    private GameObject _audioViewGo;
    private GameObject _displayViewGo;
    private GameObject _controlsViewGo;
    private GameObject _accountViewGo;

    // Display controls
    private Image _fullscreenTrackImg;
    private RectTransform _fullscreenKnobRt;
    private TextMeshProUGUI _fullscreenStateLabel;
    private TextMeshProUGUI _resolutionValue;
    private TextMeshProUGUI _qualityValue;
    private TextMeshProUGUI _frameRateValue;

    // Audio controls
    private Image _muteTrackImg;
    private RectTransform _muteKnobRt;
    private TextMeshProUGUI _muteStateLabel;
    private Slider _bgmSlider;
    private TextMeshProUGUI _bgmPercentText;
    private Slider _sfxSlider;
    private TextMeshProUGUI _sfxPercentText;
    private bool _suppressAudioCallbacks;

    // Account controls
    private TextMeshProUGUI _playerNameText;
    private TextMeshProUGUI _playerSubText;
    private Button _mailboxBtn;
    private TextMeshProUGUI _mailboxLabel;
    private GameObject _accountTabDot;
    private GameObject _mailboxBtnDot;
    private Button _homeBtn;
    private Button _logoutBtn;
    private Image _logoutBg;
    private Image _logoutIcon;
    private TextMeshProUGUI _logoutLabel;

    private SettingsTab _activeTab = SettingsTab.Audio;
    private bool _isMainMenuMode;

    public bool IsOpen => _backdropGo != null && _backdropGo.activeSelf;

    public static void OpenOrCreate(bool isMainMenu = false)
    {
        GameSettingsUI inst = Instance != null
            ? Instance
            : FindAnyObjectByType<GameSettingsUI>(FindObjectsInactive.Include);

        if (inst == null)
        {
            GameObject go = new GameObject("GameSettingsUI");
            inst = go.AddComponent<GameSettingsUI>();
        }

        inst._isMainMenuMode = isMainMenu || IsCurrentlyMainMenuScene();
        inst.Open();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        BuildModalIfNeeded();
        if (_backdropGo != null)
            _backdropGo.SetActive(false);
    }

    private void OnEnable()
    {
        if (GameAudioManager.Instance != null)
            GameAudioManager.Instance.OnVolumeChanged += HandleAudioChanged;
    }

    private void OnDisable()
    {
        EndLogoutPrompt();
        if (GameAudioManager.Instance != null)
            GameAudioManager.Instance.OnVolumeChanged -= HandleAudioChanged;
    }

    private void OnDestroy()
    {
        EconomyHUD.UnregisterWindow(_backdropGo);
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (logoutPrompt && !signingOut && !GameDialogUI.IsAnyOpen) EndLogoutPrompt();
        if (logoutPrompt) return;
        if (_isMainMenuMode && IsOpen && !EconomyHUD.IsWindowOpen &&
            Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
    }

    public void SetMainMenuMode(bool isMainMenu)
    {
        _isMainMenuMode = isMainMenu;
        if (IsOpen)
            RefreshAccountControls();
    }

    public void OpenWindow() => Open();
    public void CloseWindow() => Close();
    public void ToggleWindow() => Toggle();

    public void Open()
    {
        _isMainMenuMode = _isMainMenuMode || IsCurrentlyMainMenuScene();
        BuildModalIfNeeded();
        if (_backdropGo != null)
        {
            _backdropGo.SetActive(true);
            EconomyHUD.BringWindowToFront(_backdropGo);
            if (_isMainMenuMode) EconomyHUD.UnregisterWindow(_backdropGo);
            else EconomyHUD.RegisterWindow(_backdropGo, Close);
        }

        ApplyScale();
        RefreshAudioControls();
        RefreshDisplayControls();
        RefreshAccountControls();
        SwitchTab(_activeTab);
    }

    public void Close()
    {
        if (IsOpen) EconomyHUD.MarkWindowClosed();
        if (_backdropGo != null)
            _backdropGo.SetActive(false);
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    private void HandleAudioChanged()
    {
        if (IsOpen && !_suppressAudioCallbacks)
            RefreshAudioControls();
    }

    private void ApplyScale()
    {
        if (_canvas == null || _windowRect == null)
            return;
        RectTransform canvasRt = _canvas.GetComponent<RectTransform>();
        float fit = LumiWorldUITheme.ComputeFitScale(canvasRt, out _);
        _windowRect.localScale = new Vector3(fit, fit, 1f);
    }

    private void BuildModalIfNeeded()
    {
        if (_backdropGo != null)
            return;

        _canvas = GetComponentInParent<Canvas>();
        if (_canvas == null)
        {
            GameObject canvasGo = new GameObject("GameSettingsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 140;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        }

        _backdropGo = new GameObject("SettingsBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        _backdropGo.transform.SetParent(_canvas.transform, false);
        _backdropGo.transform.SetAsLastSibling();
        LumiWorldUITheme.Stretch(_backdropGo.GetComponent<RectTransform>());
        _backdropGo.GetComponent<Image>().color = LumiWorldUITheme.Backdrop;
        Button bgBtn = _backdropGo.GetComponent<Button>();
        bgBtn.transition = Selectable.Transition.None;
        // Không đóng khi bấm ra ngoài / vùng trống: chỉ đóng bằng nút X hoặc Esc. Nền vẫn chặn cú bấm xuống game.

        Image winImg = LumiWorldUITheme.CreateRoundedSurface(
            _backdropGo.transform, "SettingsWindow", LumiWorldUITheme.Window, LumiWorldUITheme.Edge,
            radius: 22, borderThickness: 1.5f, shadowDepth: 6f, shadowAlpha: 0.24f, raycastTarget: true);
        _windowRect = winImg.rectTransform;
        _windowRect.anchorMin = new Vector2(0.5f, 0.5f);
        _windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        _windowRect.pivot = new Vector2(0.5f, 0.5f);
        _windowRect.anchoredPosition = Vector2.zero;
        _windowRect.sizeDelta = new Vector2(WindowWidth, WindowHeight);

        Button titleBadge = LumiWorldUITheme.CreatePillButton(
            _windowRect, "SettingsBadge", "Settings", "G-09", true, 16f,
            () => { }, out _, out _, out _, radius: 14);
        titleBadge.interactable = false;
        LumiWorldUITheme.PlaceTopLeft(titleBadge.GetComponent<RectTransform>(), 24f, 18f, 152f, 40f);

        LumiWorldUITheme.CreateCloseButton(_windowRect, 22f, 21f, Close, 34f);

        string[] tabLabels = { "Audio", "Display", "Controls", "Account" };
        string[] tabGlyphs = { "G-28", "G-14", "G-21", "G-29" };
        float tabX = 24f;
        for (int i = 0; i < TabCount; i++)
        {
            int idx = i;
            Button tabBtn = LumiWorldUITheme.CreateSubTabButton(
                _windowRect, "SettingsTab_" + tabLabels[i], tabLabels[i], tabGlyphs[i], 14.5f,
                () => SwitchTab((SettingsTab)idx),
                out _tabBg[i], out _tabIcon[i], out _tabLabel[i], out _tabShadow[i]);
            LumiWorldUITheme.PlaceTopLeft(tabBtn.GetComponent<RectTransform>(), tabX, 72f, 136f, 36f);
            if (i == (int)SettingsTab.Account)
            {
                var dotGo = new GameObject("AccountMailDot", typeof(RectTransform));
                dotGo.transform.SetParent(tabBtn.transform, false);
                var dotRt = dotGo.GetComponent<RectTransform>();
                dotRt.anchorMin = dotRt.anchorMax = dotRt.pivot = new Vector2(1f, 1f);
                dotRt.anchoredPosition = new Vector2(-4f, -4f);
                dotRt.sizeDelta = new Vector2(11f, 11f);
                var dotImg = dotGo.AddComponent<Image>();
                dotImg.sprite = EconomyHUD.CircleSprite;
                dotImg.color = new Color(0.84f, 0.20f, 0.18f, 1f);
                dotImg.raycastTarget = false;
                _accountTabDot = dotGo;
            }
            tabX += 146f;
        }

        Image bodyCard = LumiWorldUITheme.CreateRoundedSurface(
            _windowRect, "BodySurface", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 18, borderThickness: 1.5f, shadowDepth: 2f, shadowAlpha: 0.08f, raycastTarget: true);
        RectTransform bodyRt = bodyCard.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(bodyRt, 24f, 120f, BodyWidth, BodyHeight);

        BuildAudioView(bodyRt);
        BuildDisplayView(bodyRt);
        BuildControlsView(bodyRt);
        BuildAccountView(bodyRt);

        TextMeshProUGUI escHint = LumiWorldUITheme.CreateLabel(
            _windowRect, "EscBackHint", "Esc   Back", 12.5f, LumiWorldUITheme.Muted,
            headingFont: false, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(escHint.rectTransform, 24f, WindowHeight - 38f, BodyWidth, 24f);
    }

    private void BuildAudioView(RectTransform parent)
    {
        _audioViewGo = new GameObject("AudioView", typeof(RectTransform));
        _audioViewGo.transform.SetParent(parent, false);
        LumiWorldUITheme.Stretch(_audioViewGo.GetComponent<RectTransform>());

        BuildToggleRow(_audioViewGo.transform, "MuteRow", "Mute all audio", "Silence music and sound effects", 18f,
            OnMutePillClicked, out _muteTrackImg, out _muteKnobRt, out _muteStateLabel);

        _bgmSlider = BuildBlueVolumeSlider(
            _audioViewGo.transform, "BgmRow", "Background music", 98f,
            out _bgmPercentText, OnBgmSliderChanged);

        _sfxSlider = BuildBlueVolumeSlider(
            _audioViewGo.transform, "SfxRow", "Sound effects", 178f,
            out _sfxPercentText, OnSfxSliderChanged);
    }

    private static Slider BuildBlueVolumeSlider(
        Transform parent, string name, string title, float y,
        out TextMeshProUGUI percentText, UnityEngine.Events.UnityAction<float> onValueChanged)
    {
        GameObject row = new GameObject(name, typeof(RectTransform));
        row.transform.SetParent(parent, false);
        LumiWorldUITheme.PlaceTopLeft(row.GetComponent<RectTransform>(), 18f, y, RowWidth, 66f);

        TextMeshProUGUI lbl = LumiWorldUITheme.CreateLabel(
            row.transform, "Label", title, 14.5f, LumiWorldUITheme.Text, headingFont: false);
        LumiWorldUITheme.PlaceTopLeft(lbl.rectTransform, 4f, 4f, 260f, 24f);

        percentText = LumiWorldUITheme.CreateLabel(
            row.transform, "Percent", "100%", 14f, SliderBlue,
            headingFont: true, align: TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopRight(percentText.rectTransform, 4f, 4f, 80f, 24f);

        GameObject sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderGo.transform.SetParent(row.transform, false);
        LumiWorldUITheme.PlaceTopLeft(sliderGo.GetComponent<RectTransform>(), 4f, 34f, RowWidth - 8f, 24f);

        Image trackBg = LumiWorldUITheme.CreateRoundedSurface(
            sliderGo.transform, "Background", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 5, borderThickness: 1f, shadowDepth: 0f, shadowAlpha: 0f, raycastTarget: true);
        RectTransform bgRt = trackBg.rectTransform;
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.offsetMin = new Vector2(0f, -5f);
        bgRt.offsetMax = new Vector2(0f, 5f);

        GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
        fillArea.transform.SetParent(sliderGo.transform, false);
        RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
        fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRt.offsetMin = new Vector2(0f, -5f);
        fillAreaRt.offsetMax = new Vector2(0f, 5f);

        Image fillImg = LumiWorldUITheme.CreateRoundedSurface(
            fillAreaRt, "Fill", SliderBlue, Color.clear,
            radius: 5, borderThickness: 0f, shadowDepth: 0f, shadowAlpha: 0f, raycastTarget: false);
        RectTransform fillRt = fillImg.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        GameObject handleArea = new GameObject("HandleSlideArea", typeof(RectTransform));
        handleArea.transform.SetParent(sliderGo.transform, false);
        RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
        handleAreaRt.anchorMin = Vector2.zero;
        handleAreaRt.anchorMax = Vector2.one;
        handleAreaRt.offsetMin = new Vector2(10f, 0f);
        handleAreaRt.offsetMax = new Vector2(-10f, 0f);

        Image handleImg = LumiWorldUITheme.CreateRoundedSurface(
            handleAreaRt, "Handle", Color.white, SliderBlue,
            radius: 11, borderThickness: 2.2f, shadowDepth: 2f, shadowAlpha: 0.18f, raycastTarget: true);
        RectTransform handleRt = handleImg.rectTransform;
        handleRt.sizeDelta = new Vector2(22f, 22f);

        Slider slider = sliderGo.GetComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handleImg;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.onValueChanged.AddListener(onValueChanged);
        return slider;
    }

    // =========================================================
    // SHARED ROW BUILDERS
    // =========================================================

    /// <summary>Row with a title, a sub line and an on/off pill on the right (used by Mute and Full screen).</summary>
    private static void BuildToggleRow(Transform parent, string name, string title, string sub, float y,
        UnityEngine.Events.UnityAction onClick, out Image track, out RectTransform knob, out TextMeshProUGUI state)
    {
        Image row = LumiWorldUITheme.CreateRoundedSurface(
            parent, name, LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 14, borderThickness: 1f, shadowDepth: 0f, shadowAlpha: 0f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(row.rectTransform, 18f, y, RowWidth, 64f);

        TextMeshProUGUI titleLabel = LumiWorldUITheme.CreateLabel(row.transform, "Title", title, 15f, LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(titleLabel.rectTransform, 16f, 10f, 260f, 24f);

        TextMeshProUGUI subLabel = LumiWorldUITheme.CreateLabel(row.transform, "Sub", sub, 12f, LumiWorldUITheme.Muted, headingFont: false);
        LumiWorldUITheme.PlaceTopLeft(subLabel.rectTransform, 16f, 34f, 300f, 18f);

        state = LumiWorldUITheme.CreateLabel(row.transform, "State", string.Empty, 13f, LumiWorldUITheme.Muted,
            headingFont: true, align: TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopRight(state.rectTransform, 86f, 20f, 90f, 24f);

        track = LumiWorldUITheme.CreateRoundedSurface(
            row.transform, "Toggle", LumiWorldUITheme.Disabled, Color.clear,
            radius: 16, borderThickness: 0f, shadowDepth: 0f, shadowAlpha: 0f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopRight(track.rectTransform, 14f, 16f, 62f, 32f);
        Button button = track.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(onClick);

        Image knobImg = LumiWorldUITheme.CreateRoundedSurface(
            track.transform, "Knob", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 12, borderThickness: 1f, shadowDepth: 1.5f, shadowAlpha: 0.16f, raycastTarget: false);
        knob = knobImg.rectTransform;
        knob.anchorMin = knob.anchorMax = new Vector2(0f, 0.5f);
        knob.pivot = new Vector2(0.5f, 0.5f);
        knob.sizeDelta = new Vector2(24f, 24f);
        knob.anchoredPosition = new Vector2(16f, 0f);
    }

    /// <summary>Row with a title and a "&lt;  value  &gt;" picker on the right.</summary>
    private static TextMeshProUGUI BuildSelectorRow(Transform parent, string name, string title, float y,
        UnityEngine.Events.UnityAction onPrevious, UnityEngine.Events.UnityAction onNext)
    {
        Image row = LumiWorldUITheme.CreateRoundedSurface(
            parent, name, LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 14, borderThickness: 1f, shadowDepth: 0f, shadowAlpha: 0f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(row.rectTransform, 18f, y, RowWidth, 58f);

        TextMeshProUGUI titleLabel = LumiWorldUITheme.CreateLabel(row.transform, "Title", title, 15f, LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(titleLabel.rectTransform, 16f, 17f, 220f, 24f);

        const float buttonSize = 34f, valueWidth = 170f;
        BuildArrowButton(row.transform, "Next", ">", 14f, onNext);
        BuildArrowButton(row.transform, "Previous", "<", 14f + buttonSize + valueWidth, onPrevious);

        TextMeshProUGUI value = LumiWorldUITheme.CreateLabel(row.transform, "Value", "—", 14.5f, SliderBlue,
            headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopRight(value.rectTransform, 14f + buttonSize, 17f, valueWidth, 24f);
        return value;
    }

    private static void BuildArrowButton(Transform parent, string name, string glyph, float xFromRight, UnityEngine.Events.UnityAction onClick)
    {
        Image bg = LumiWorldUITheme.CreateRoundedSurface(
            parent, name, LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 10, borderThickness: 1f, shadowDepth: 1.5f, shadowAlpha: 0.12f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopRight(bg.rectTransform, xFromRight, 12f, 34f, 34f);
        Button button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        button.onClick.AddListener(onClick);

        TextMeshProUGUI label = LumiWorldUITheme.CreateLabel(bg.transform, "Glyph", glyph, 17f, LumiWorldUITheme.Text,
            headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(label.rectTransform);
    }

    // =========================================================
    // DISPLAY TAB
    // =========================================================

    private void BuildDisplayView(RectTransform parent)
    {
        _displayViewGo = new GameObject("DisplayView", typeof(RectTransform));
        _displayViewGo.transform.SetParent(parent, false);
        LumiWorldUITheme.Stretch(_displayViewGo.GetComponent<RectTransform>());
        Transform view = _displayViewGo.transform;

        BuildToggleRow(view, "FullscreenRow", "Full screen", "Off = play in a window", 14f,
            OnFullscreenClicked, out _fullscreenTrackImg, out _fullscreenKnobRt, out _fullscreenStateLabel);
        _resolutionValue = BuildSelectorRow(view, "ResolutionRow", "Resolution", 88f,
            () => StepResolution(-1), () => StepResolution(1));
        _qualityValue = BuildSelectorRow(view, "QualityRow", "Graphics quality", 156f,
            () => StepQuality(-1), () => StepQuality(1));
        _frameRateValue = BuildSelectorRow(view, "FrameRateRow", "Frame rate", 224f,
            () => StepFrameRate(-1), () => StepFrameRate(1));
    }

    private void RefreshDisplayControls()
    {
        if (_displayViewGo == null) return;
        SetToggleVisual(_fullscreenTrackImg, _fullscreenKnobRt, _fullscreenStateLabel,
            DisplaySettings.IsFullscreen, "On", "Windowed");
        _resolutionValue.text = DisplaySettings.ResolutionLabel(DisplaySettings.CurrentResolution);
        _qualityValue.text = DisplaySettings.QualityLabel(DisplaySettings.QualityIndex);
        _frameRateValue.text = DisplaySettings.FrameRateLabel(DisplaySettings.FrameRateIndex);
    }

    private void OnFullscreenClicked()
    {
        bool fullscreen = !DisplaySettings.IsFullscreen;
        DisplaySettings.SetFullscreen(fullscreen);
        // Screen mode changes at the end of the frame, so show the chosen value now.
        SetToggleVisual(_fullscreenTrackImg, _fullscreenKnobRt, _fullscreenStateLabel, fullscreen, "On", "Windowed");
    }

    private void StepResolution(int step)
    {
        var options = DisplaySettings.Resolutions();
        int index = options.IndexOf(DisplaySettings.CurrentResolution);
        index = Mathf.Clamp((index < 0 ? options.Count - 1 : index) + step, 0, options.Count - 1);
        DisplaySettings.SetResolution(options[index]);
        _resolutionValue.text = DisplaySettings.ResolutionLabel(options[index]);
    }

    private void StepQuality(int step)
    {
        int count = DisplaySettings.QualityCount;
        if (count == 0) return;
        DisplaySettings.SetQuality(Mathf.Clamp(DisplaySettings.QualityIndex + step, 0, count - 1));
        RefreshDisplayControls();
    }

    private void StepFrameRate(int step)
    {
        DisplaySettings.SetFrameRate(Mathf.Clamp(DisplaySettings.FrameRateIndex + step, 0, DisplaySettings.FrameRateCount - 1));
        RefreshDisplayControls();
    }

    // =========================================================
    // CONTROLS TAB
    // =========================================================

    private void BuildControlsView(RectTransform parent)
    {
        _controlsViewGo = new GameObject("ControlsView", typeof(RectTransform));
        _controlsViewGo.transform.SetParent(parent, false);
        LumiWorldUITheme.Stretch(_controlsViewGo.GetComponent<RectTransform>());

        Image panel = LumiWorldUITheme.CreateRoundedSurface(
            _controlsViewGo.transform, "KeyList", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 14, borderThickness: 1f, shadowDepth: 0f, shadowAlpha: 0f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(panel.rectTransform, 18f, 14f, RowWidth, BodyHeight - 28f);

        const float rowHeight = 23.5f, labelWidth = 210f;
        for (int i = 0; i < ControlRows.GetLength(0); i++)
        {
            float y = 10f + i * rowHeight;
            TextMeshProUGUI action = LumiWorldUITheme.CreateLabel(panel.transform, "Action_" + i,
                ControlRows[i, 0], 13f, LumiWorldUITheme.Muted, headingFont: false);
            LumiWorldUITheme.PlaceTopLeft(action.rectTransform, 16f, y, labelWidth, rowHeight);

            TextMeshProUGUI keys = LumiWorldUITheme.CreateLabel(panel.transform, "Keys_" + i,
                ControlRows[i, 1], 13f, LumiWorldUITheme.Text, headingFont: true);
            LumiWorldUITheme.PlaceTopLeft(keys.rectTransform, 16f + labelWidth, y, RowWidth - labelWidth - 32f, rowHeight);
        }
    }

    private void BuildAccountView(RectTransform parent)
    {
        _accountViewGo = new GameObject("AccountView", typeof(RectTransform));
        _accountViewGo.transform.SetParent(parent, false);
        LumiWorldUITheme.Stretch(_accountViewGo.GetComponent<RectTransform>());

        Image cardImg = LumiWorldUITheme.CreateRoundedSurface(
            _accountViewGo.transform, "PlayerCard", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 14, borderThickness: 1f, shadowDepth: 0f, shadowAlpha: 0f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(cardImg.rectTransform, 18f, 20f, RowWidth, 82f);

        Image avatarFrame = LumiWorldUITheme.CreateRoundedSurface(
            cardImg.transform, "AvatarCircle", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 26, borderThickness: 1.2f, shadowDepth: 1f, shadowAlpha: 0.08f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(avatarFrame.rectTransform, 14f, 15f, 52f, 52f);

        GameObject avatarGlyphGo = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
        avatarGlyphGo.transform.SetParent(avatarFrame.transform, false);
        LumiWorldUITheme.Stretch(avatarGlyphGo.GetComponent<RectTransform>(), 13f);
        Image avImg = avatarGlyphGo.GetComponent<Image>();
        avImg.sprite = LumiWorldUITheme.Glyph("G-29");
        avImg.color = LumiWorldUITheme.Text;
        avImg.preserveAspect = true;
        avImg.enabled = avImg.sprite != null;

        _playerNameText = LumiWorldUITheme.CreateLabel(
            cardImg.transform, "PlayerName", "Player", 17f, LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(_playerNameText.rectTransform, 80f, 16f, RowWidth - 100f, 28f);

        _playerSubText = LumiWorldUITheme.CreateLabel(
            cardImg.transform, "PlayerSub", "Signed in", 13f, LumiWorldUITheme.Muted, headingFont: false);
        LumiWorldUITheme.PlaceTopLeft(_playerSubText.rectTransform, 80f, 46f, RowWidth - 100f, 20f);

        _mailboxBtn = LumiWorldUITheme.CreatePillButton(
            _accountViewGo.transform, "MailboxBtn", "Mailbox", "G-29", false, 15f,
            OnMailboxClicked, out _, out Image mailIconImg, out _mailboxLabel, radius: 14);
        if (mailIconImg != null)
        {
            var envSpr = Resources.Load<Sprite>("Events/LuckyGames/Icon_Mail_Envelope");
            if (envSpr != null)
            {
                mailIconImg.sprite = envSpr;
                mailIconImg.color = LumiWorldUITheme.Text;
                mailIconImg.preserveAspect = true;
            }
        }
        LumiWorldUITheme.PlaceTopLeft(_mailboxBtn.GetComponent<RectTransform>(), 18f, 122f, RowWidth, 46f);

        var mDotGo = new GameObject("MailboxBtnDot", typeof(RectTransform));
        mDotGo.transform.SetParent(_mailboxBtn.transform, false);
        var mDotRt = mDotGo.GetComponent<RectTransform>();
        mDotRt.anchorMin = mDotRt.anchorMax = mDotRt.pivot = new Vector2(1f, 1f);
        mDotRt.anchoredPosition = new Vector2(-8f, -6f);
        mDotRt.sizeDelta = new Vector2(12f, 12f);
        var mDotImg = mDotGo.AddComponent<Image>();
        mDotImg.sprite = EconomyHUD.CircleSprite;
        mDotImg.color = new Color(0.84f, 0.20f, 0.18f, 1f);
        mDotImg.raycastTarget = false;
        _mailboxBtnDot = mDotGo;

        _homeBtn = LumiWorldUITheme.CreatePillButton(
            _accountViewGo.transform, "HomeBtn", "Home", "G-30", false, 15f,
            OnHomeClicked, out _, out _, out _, radius: 14);
        LumiWorldUITheme.PlaceTopLeft(_homeBtn.GetComponent<RectTransform>(), 18f, 178f, RowWidth, 46f);

        _logoutBtn = LumiWorldUITheme.CreatePillButton(
            _accountViewGo.transform, "LogoutBtn", "Log out", "G-31", true, 15f,
            OnLogoutClicked, out _logoutBg, out _logoutIcon, out _logoutLabel, radius: 14);
        LumiWorldUITheme.PlaceTopLeft(_logoutBtn.GetComponent<RectTransform>(), 18f, 234f, RowWidth, 46f);
    }

    private void OnMailboxClicked()
    {
        Close();
        LumiWorld.Events.Mailbox.PlayerMailboxUI.OpenOrCreate();
    }

    private void SwitchTab(SettingsTab tab)
    {
        _activeTab = tab;
        for (int i = 0; i < TabCount; i++)
            LumiWorldUITheme.SetSubTabActive(_tabBg[i], _tabIcon[i], _tabLabel[i], _tabShadow[i], i == (int)tab, darkActivePill: false);

        _audioViewGo.SetActive(tab == SettingsTab.Audio);
        _displayViewGo.SetActive(tab == SettingsTab.Display);
        _controlsViewGo.SetActive(tab == SettingsTab.Controls);
        _accountViewGo.SetActive(tab == SettingsTab.Account);
        if (tab == SettingsTab.Display) RefreshDisplayControls();
    }

    private void RefreshAudioControls()
    {
        GameAudioManager audio = GameAudioManager.Instance;
        float bgm = audio != null ? audio.BGMVolume : 0.7f;
        float sfx = audio != null ? audio.SFXVolume : 0.85f;
        bool muted = audio != null && audio.IsMuted;

        _suppressAudioCallbacks = true;
        if (_bgmSlider != null) _bgmSlider.value = bgm;
        if (_sfxSlider != null) _sfxSlider.value = sfx;
        _suppressAudioCallbacks = false;

        if (_bgmPercentText != null) _bgmPercentText.text = $"{Mathf.RoundToInt(bgm * 100f)}%";
        if (_sfxPercentText != null) _sfxPercentText.text = $"{Mathf.RoundToInt(sfx * 100f)}%";

        UpdateMuteVisual(muted);
    }

    private void UpdateMuteVisual(bool muted)
    {
        SetToggleVisual(_muteTrackImg, _muteKnobRt, _muteStateLabel, muted, "Muted", "Off");
    }

    private static void SetToggleVisual(Image track, RectTransform knob, TextMeshProUGUI state, bool on, string onText, string offText)
    {
        if (track != null) track.color = on ? SliderBlue : LumiWorldUITheme.Disabled;
        if (knob != null) knob.anchoredPosition = new Vector2(on ? 46f : 16f, 0f);
        if (state != null)
        {
            state.text = on ? onText : offText;
            state.color = on ? SliderBlue : LumiWorldUITheme.Muted;
        }
    }

    private void RefreshAccountControls()
    {
        bool loggedIn = AuthSession.IsLoggedIn;
        if (loggedIn)
        {
            string display = !string.IsNullOrEmpty(AuthSession.DisplayName) ? AuthSession.DisplayName : AuthSession.Username;
            if (string.IsNullOrEmpty(display)) display = "Player";
            _playerNameText.text = display;
            _playerSubText.text = !string.IsNullOrEmpty(AuthSession.Username)
                ? $"@{AuthSession.Username}  ·  Signed in"
                : "Signed in";
        }
        else
        {
            _playerNameText.text = "Guest";
            _playerSubText.text = "Not signed in";
        }

        int unread = LumiWorld.Events.Mailbox.PlayerMailboxState.UnclaimedCount;
        if (_mailboxLabel != null)
            _mailboxLabel.text = unread > 0 ? $"Mailbox  ({unread} New)" : "Mailbox";
        if (_accountTabDot != null)
            _accountTabDot.SetActive(unread > 0);
        if (_mailboxBtnDot != null)
            _mailboxBtnDot.SetActive(unread > 0);

        if (_homeBtn != null)
            _homeBtn.gameObject.SetActive(!_isMainMenuMode);

        RectTransform logoutRt = _logoutBtn.GetComponent<RectTransform>();
        LumiWorldUITheme.PlaceTopLeft(logoutRt, 18f, _isMainMenuMode ? 178f : 234f, RowWidth, 46f);

        if (_logoutLabel != null)
            _logoutLabel.text = loggedIn ? "Log out" : "Log in";
    }

    private void OnMutePillClicked()
    {
        if (GameAudioManager.Instance == null)
            return;
        _suppressAudioCallbacks = true;
        GameAudioManager.Instance.ToggleMute();
        _suppressAudioCallbacks = false;
        UpdateMuteVisual(GameAudioManager.Instance.IsMuted);
    }

    private void OnBgmSliderChanged(float value)
    {
        if (_bgmPercentText != null)
            _bgmPercentText.text = $"{Mathf.RoundToInt(value * 100f)}%";
        if (_suppressAudioCallbacks || GameAudioManager.Instance == null)
            return;

        _suppressAudioCallbacks = true;
        GameAudioManager.Instance.SetBGMVolume(value);
        _suppressAudioCallbacks = false;
    }

    private void OnSfxSliderChanged(float value)
    {
        if (_sfxPercentText != null)
            _sfxPercentText.text = $"{Mathf.RoundToInt(value * 100f)}%";
        if (_suppressAudioCallbacks || GameAudioManager.Instance == null)
            return;

        _suppressAudioCallbacks = true;
        GameAudioManager.Instance.SetSFXVolume(value);
        _suppressAudioCallbacks = false;
    }

    private void OnHomeClicked()
    {
        if (WorldSaveSystem.Instance != null)
            WorldSaveSystem.Instance.SaveNow();
        if (VisitSession.Active)
            VisitSession.End();

        Close();
        SceneManager.LoadScene("MainMenu");
    }

    private bool logoutPrompt, signingOut;
    private GameTimeRuntime pausedForLogout;

    private void EndLogoutPrompt()
    {
        if (!logoutPrompt) return;
        logoutPrompt = false;
        if (signingOut) LoadingScreen.Hide();
        signingOut = false;
        if (pausedForLogout != null) pausedForLogout.Resume();
        pausedForLogout = null;
    }

    private void OnLogoutClicked()
    {
        if (logoutPrompt || GameSession.Ending || GameDialogUI.IsAnyOpen) return;
        if (!AuthSession.IsLoggedIn)
        {
            Close();
            LoadLoginOrMenu();
            return;
        }

        logoutPrompt = true;
        int epoch = GameSession.Epoch;
        WorldSaveSystem checkpoint = null;
        var clock = GameTimeRuntime.Instance;
        if (clock != null && !clock.IsPaused)
        {
            pausedForLogout = clock;
            clock.Pause();
        }
        // Start the regular real-time save while the user decides. Do not switch a visit
        // to the owner's slot until the account has actually ended.
        if (clock != null && clock.IsPaused && !WorldLaunch.IsVisit && !VisitSession.Active &&
            GameSession.WorldLoaded && WorldSaveSystem.Instance != null && SaveSync.CaptureForLogout())
            checkpoint = WorldSaveSystem.Instance;

        GameDialogUI.ShowConfirm(
            "Save progress and log out of this account?",
            onConfirm: () =>
            {
                if (!logoutPrompt || signingOut) return;
                if (epoch != GameSession.Epoch) { EndLogoutPrompt(); return; }
                signingOut = true;
                LoadingScreen.Show(SaveSync.WaitingForCloud ? "Saving your island..." : "Signing out...");
                StartCoroutine(SaveSync.Logout(confirmed =>
                {
                    EndLogoutPrompt();
                    if (!confirmed) SessionGuard.Notice("Signed out locally. Server sign-out could not be confirmed.");
                    Close();
                    LoadLoginOrMenu();
                }, message =>
                {
                    EndLogoutPrompt();
                    GameDialogUI.ShowNotice(message);
                }, clock != null && clock.IsPaused ? checkpoint : null));
            },
            onCancel: EndLogoutPrompt,
            title: "Log out",
            confirmText: "Log out",
            cancelText: "Stay");
    }

    private static void LoadLoginOrMenu()
    {
        string target = Application.CanStreamedLevelBeLoaded("Login") ? "Login" : "MainMenu";
        SceneManager.LoadScene(target);
    }

    private static bool IsCurrentlyMainMenuScene()
    {
        return string.Equals(SceneManager.GetActiveScene().name, "MainMenu", System.StringComparison.OrdinalIgnoreCase);
    }
}
