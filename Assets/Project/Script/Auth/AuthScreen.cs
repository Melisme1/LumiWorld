using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>
/// Login and registration screen.
///
/// Builds its entire UI at runtime, so the scene only needs this one component:
/// nothing to wire in the Inspector, nothing that breaks when the scene is edited.
/// Create the scene with Tools > LumiWorld > Set Up Login Scene.
/// </summary>
[DisallowMultipleComponent]
public class AuthScreen : MonoBehaviour
{
    [Header("Flow")]
    [Tooltip("Scene loaded after a successful login: the main menu, which then starts the game. Must be in Build Settings.")]
    [SerializeField] private string gameSceneName = "MainMenu";

    [Tooltip("Go straight to the game when a saved, unexpired session exists. " +
             "Off while testing, so the login screen always shows.")]
    [SerializeField] private bool skipIfLoggedIn = false;

    [Tooltip("Show the server address field. Useful while testing against a " +
             "tunnel URL that changes every session; hide it for release.")]
    [SerializeField] private bool showServerField = true;

    [Tooltip("Scene opened by the Back button and the Esc key.")]
    [SerializeField] private string backSceneName = "MainMenu";

    // Mirrors the backend's rules. Catching mistakes here matters more than it
    // looks: the auth endpoints allow only 5 requests per minute.
    private static readonly Regex UsernamePattern = new Regex("^[A-Za-z0-9_]{3,20}$");
    private const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 128;

    // Năm sinh: cùng luật với server (1900..năm nay theo giờ Việt Nam). Dưới 18 tuổi chỉ nhắc, không chặn
    private const int MinBirthYear = 1900;
    private const int AdultAge = 18;
    private static int CurrentYear => DateTime.UtcNow.AddHours(7).Year;

    private const float PanelWidth = 600f;

    // Warm parchment and wood tones, matching the Main Menu buttons and the island art.
    private static readonly Color BackgroundColor = new Color32(22, 48, 43, 255);
    private static readonly Color OverlayColor = new Color(0.07f, 0.11f, 0.08f, 0.42f);
    private static readonly Color PanelColor = new Color32(251, 244, 230, 255);
    private static readonly Color FrameColor = new Color32(196, 156, 98, 255);
    private static readonly Color FieldColor = new Color32(240, 228, 204, 255);
    private static readonly Color InkColor = new Color32(78, 53, 32, 255);
    private static readonly Color MutedColor = new Color32(138, 117, 96, 255);
    private static readonly Color AccentColor = new Color32(85, 139, 62, 255);
    private static readonly Color ErrorColor = new Color32(176, 72, 52, 255);

    /// <summary>
    /// Set by the Main Menu before it opens this screen: true when the player pressed New Game
    /// without an account, so the screen opens on the Register tab. Read once, then cleared.
    /// </summary>
    public static bool OpenRegisterNext;

    private enum Mode
    {
        Login,
        Register
    }

    private Mode mode = Mode.Login;
    private bool busy;

    private Sprite roundedSprite;
    private TMP_DefaultControls.Resources uiResources;

    private TMP_Text subtitleText;
    private Button loginTab;
    private Button registerTab;
    private TMP_Text loginTabLabel;
    private TMP_Text registerTabLabel;
    private TMP_InputField usernameField;
    private TMP_InputField passwordField;
    private TMP_InputField confirmField;
    private GameObject confirmRow;
    private TMP_InputField birthYearField;
    private GameObject birthYearRow;
    private Toggle termsToggle;
    private GameObject termsRow;
    private GameObject legalLinksRow;
    private TMP_InputField serverField;
    private GameObject serverRow;
    private TMP_Text serverToggleLabel;
    private Button backButton;
    private TMP_Text messageText;
    private Button submitButton;
    private TMP_Text submitLabel;

    // Chờ server tối đa 20 giây rồi báo link sai
    private const int ServerTimeoutSeconds = 20;
    private int requestAttempt;
    private Coroutine timeoutWatch;

    // ------------------------------------------------------------------
    //  Lifecycle
    // ------------------------------------------------------------------

    private void Awake()
    {
        EnsureEventSystem();
        BuildUi();
    }

    private void Start()
    {
        if (skipIfLoggedIn && AuthSession.IsLoggedIn && CanLoadGameScene())
        {
            SceneManager.LoadScene(gameSceneName);
            return;
        }

        bool register = OpenRegisterNext;
        OpenRegisterNext = false;
        // A new account starts with an empty form; Log In keeps the last username for convenience.
        usernameField.text = register ? "" : AuthSession.Username;
        SetMode(register ? Mode.Register : Mode.Login);

        // Bị đưa về đây vì server từ chối phiên cũ (xem SessionGuard)
        string notice = SessionGuard.TakeMessage();
        if (!string.IsNullOrEmpty(notice)) ShowMessage(notice, true);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null || busy)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            GoBack();
            return;
        }

        if (keyboard.tabKey.wasPressedThisFrame)
            FocusNext(keyboard.shiftKey.isPressed ? -1 : 1);
        else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            Submit();
    }

    private void OnDestroy()
    {
        if (roundedSprite == null)
            return;

        Destroy(roundedSprite.texture);
        Destroy(roundedSprite);
    }

    // ------------------------------------------------------------------
    //  Submitting
    // ------------------------------------------------------------------

    private void Submit()
    {
        if (busy)
            return;

        string username = usernameField.text.Trim();
        string password = passwordField.text;

        string problem = Validate(username, password, confirmField.text, out int birthYear);

        if (problem != null)
        {
            ShowMessage(problem, true);
            return;
        }

        if (serverField != null)
            ApiClient.BaseUrl = serverField.text;

        SetBusy(true);

        // Mỗi lần gửi một số mới: trả lời của lần gửi đã quá giờ (bị bỏ) thì không được tác động lên màn hình nữa
        int attempt = ++requestAttempt;
        Action<AuthResponse> succeeded = response => { if (attempt == requestAttempt) OnAuthSucceeded(response); };
        Action<ApiError> failed = error => { if (attempt == requestAttempt) OnAuthFailed(error); };

        if (mode == Mode.Login)
        {
            ShowMessage(Texts.LoggingIn, false);

            var body = new LoginRequest { username = username, password = password, deviceLabel = "Windows PC" };
            StartCoroutine(ApiClient.Post<LoginRequest, AuthResponse>(
                "/api/v1/auth/game/login", body, false, succeeded, failed, null, ServerTimeoutSeconds));
        }
        else
        {
            ShowMessage(Texts.Registering, false);

            var body = new RegisterRequest
            {
                username = username,
                password = password,
                confirmPassword = confirmField.text,
                birthYear = birthYear,
                acceptTerms = termsToggle.isOn
            };
            StartCoroutine(ApiClient.Post<RegisterRequest, AuthResponse>(
                "/api/v1/auth/register", body, false, succeeded, failed, null, ServerTimeoutSeconds));
        }

        if (timeoutWatch != null) StopCoroutine(timeoutWatch);
        timeoutWatch = StartCoroutine(WatchForNoReply(attempt));
    }

    /// <summary>
    /// Chốt chặn 20 giây: server không trả lời (link sai, tunnel đã tắt, mạng treo) thì thôi chờ,
    /// mở lại các ô và báo kiểm tra link server. Trả lời tới muộn sau đó bị bỏ qua.
    /// </summary>
    private IEnumerator WatchForNoReply(int attempt)
    {
        yield return new WaitForSecondsRealtime(ServerTimeoutSeconds + 1f);
        timeoutWatch = null;
        if (attempt != requestAttempt || !busy) yield break;

        requestAttempt++;
        Debug.LogWarning($"AuthScreen: không có phản hồi từ {ApiClient.BaseUrl} sau {ServerTimeoutSeconds} giây.", this);
        ShowMessage(Texts.ServerNoReply, true);
        SetBusy(false);
        if (serverField != null) Focus(serverField);
    }

    private string Validate(string username, string password, string confirm, out int birthYear)
    {
        birthYear = 0;
        if (mode == Mode.Login)
        {
            if (username.Length == 0)
                return Texts.UsernameRequired;

            if (password.Length == 0)
                return Texts.PasswordRequired;

            return null;
        }

        if (!UsernamePattern.IsMatch(username))
            return Texts.UsernameInvalid;

        if (password.Length < MinPasswordLength)
            return Texts.PasswordTooShort;

        if (password != confirm)
            return Texts.PasswordMismatch;

        if (!TryReadBirthYear(out birthYear))
            return string.Format(Texts.BirthYearInvalid, MinBirthYear, CurrentYear);

        if (!termsToggle.isOn)
            return Texts.TermsNotAccepted;

        return null;
    }

    private bool TryReadBirthYear(out int year)
    {
        return int.TryParse(birthYearField.text.Trim(), out year)
               && year >= MinBirthYear && year <= CurrentYear;
    }

    /// <summary>Nhập xong năm sinh dưới 18 tuổi: nhắc quy định (Nghị định 147/2024/NĐ-CP), không chặn đăng ký.</summary>
    private void OnBirthYearChanged(string _)
    {
        if (busy || mode != Mode.Register) return;
        bool minor = TryReadBirthYear(out int year) && CurrentYear - year < AdultAge;
        ShowMessage(minor ? Texts.MinorNotice : "", false);
    }

    /// <summary>Mở trang Điều khoản / Chính sách trên website (chạy cùng server, cùng địa chỉ với ô Server).</summary>
    private void OpenSitePage(string path)
    {
        string baseUrl = serverField != null ? serverField.text.Trim() : ApiClient.BaseUrl;
        if (string.IsNullOrEmpty(baseUrl) ||
            !(baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
              baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
        {
            ShowMessage(Texts.ServerNeededForLinks, true);
            return;
        }
        Application.OpenURL(baseUrl.TrimEnd('/') + path);
    }

    private void OnAuthSucceeded(AuthResponse response)
    {
        // The request can outlive this screen; Unity's null check catches that.
        if (this == null)
            return;

        if (timeoutWatch != null) { StopCoroutine(timeoutWatch); timeoutWatch = null; }
        StartCoroutine(FinishLogin(response, requestAttempt));
    }

    private IEnumerator FinishLogin(AuthResponse response, int attempt)
    {
        if (mode == Mode.Register && response != null)
        {
            // Registration grants a web session only. Exchange credentials through the game endpoint.
            yield return ApiClient.SessionCall("logout-current", response.accessToken, "{}", _ => { }, _ => { });
            var body = new LoginRequest { username = response.username, password = passwordField.text, deviceLabel = "Windows PC" };
            response = null;
            yield return ApiClient.Post<LoginRequest, AuthResponse>("/api/v1/auth/game/login", body,
                false, r => response = r, _ => { }, null, ServerTimeoutSeconds);
            if (response == null)
            {
                SetBusy(false);
                SetMode(Mode.Login);
                ShowMessage("Account created. Please log in to play.", false);
                yield break;
            }
        }
        string failure = null;
        yield return GameSession.Acquire(response, message => failure = message);
        if (this == null || attempt != requestAttempt) yield break;
        if (failure != null || !AuthSession.IsLoggedIn)
        {
            ShowMessage(failure ?? Texts.ServerNoReply, true);
            SetBusy(false);
            yield break;
        }
        ShowMessage(string.Format(Texts.Welcome, response.displayName), false);

        if (!CanLoadGameScene())
        {
            Debug.LogError(
                "AuthScreen: scene '" + gameSceneName + "' is not in Build Settings. " +
                "Run Tools > LumiWorld > Set Up Login Scene.",
                this
            );
            ShowMessage(Texts.GameSceneMissing, true);
            SetBusy(false);
            yield break;
        }

        SceneManager.LoadScene(gameSceneName);
    }

    private void OnAuthFailed(ApiError error)
    {
        if (this == null)
            return;

        if (timeoutWatch != null) { StopCoroutine(timeoutWatch); timeoutWatch = null; }
        Debug.LogWarning("AuthScreen: " + error, this);

        ShowMessage(Describe(error), true);
        SetBusy(false);
        if (IsWrongServer(error) && serverField != null)
        {
            SetServerFieldVisible(true);
            Focus(serverField);
        }

        if (error.Code == "INVALID_CREDENTIALS")
        {
            passwordField.text = "";
            Focus(passwordField);
        }
    }

    /// <summary>
    /// Link server sai: không kết nối được (DNS, bị từ chối, quá giờ, trả về không phải JSON),
    /// hoặc có trả lời nhưng không phải từ LumiServer (trang lỗi HTML của Cloudflare 404/5xx, không có mã lỗi).
    /// </summary>
    private static bool IsWrongServer(ApiError error)
    {
        if (error.IsNetworkError) return !error.Detail.Contains("Insecure connection");
        return string.IsNullOrEmpty(error.Code) && (error.StatusCode == 404 || error.StatusCode >= 500);
    }

    private static string Describe(ApiError error)
    {
        if (error.IsNetworkError && error.Detail.Contains("Insecure connection"))
            return Texts.InsecureHttpBlocked;

        if (IsWrongServer(error))
        {
            return error.Detail.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
                ? Texts.ServerNoReply
                : Texts.CannotReachServer;
        }

        if (error.StatusCode == 429)
            return Texts.TooManyAttempts;

        // Branch on the stable code, never on the server's detail text.
        switch (error.Code)
        {
            case "USERNAME_TAKEN": return Texts.UsernameTaken;
            case "USERNAME_INVALID": return Texts.UsernameInvalid;
            case "PASSWORD_TOO_SHORT": return Texts.PasswordTooShort;
            case "PASSWORD_MISMATCH": return Texts.PasswordMismatch;
            case "BIRTH_YEAR_INVALID": return string.Format(Texts.BirthYearInvalid, MinBirthYear, CurrentYear);
            case "TERMS_NOT_ACCEPTED": return Texts.TermsNotAccepted;
            case "INVALID_CREDENTIALS": return Texts.InvalidCredentials;
            case "ACCOUNT_SUSPENDED": return Texts.AccountSuspended;
        }

        if (error.StatusCode >= 500)
            return Texts.ServerError;

        return string.IsNullOrEmpty(error.Detail)
            ? string.Format(Texts.UnknownError, error.StatusCode)
            : error.Detail;
    }

    /// <summary>Back button and Esc: leave without logging in.</summary>
    private void GoBack()
    {
        if (busy) return;
        MainMenuController.CancelPendingNewGame();
        if (Application.CanStreamedLevelBeLoaded(backSceneName))
            SceneManager.LoadScene(backSceneName);
        else
            Debug.LogWarning("AuthScreen: scene '" + backSceneName + "' is not in Build Settings.", this);
    }

    private void SetServerFieldVisible(bool visible)
    {
        if (serverRow == null) return;
        serverRow.SetActive(visible);
        if (serverToggleLabel != null)
            serverToggleLabel.text = visible ? Texts.HideServer : Texts.ShowServer;
    }

    private bool CanLoadGameScene()
    {
        return Application.CanStreamedLevelBeLoaded(gameSceneName);
    }

    // ------------------------------------------------------------------
    //  State
    // ------------------------------------------------------------------

    private void SetMode(Mode newMode)
    {
        if (busy)
            return;

        mode = newMode;
        bool register = mode == Mode.Register;

        confirmRow.SetActive(register);
        confirmField.text = "";
        birthYearRow.SetActive(register);
        termsRow.SetActive(register);
        legalLinksRow.SetActive(register);
        birthYearField.text = "";
        termsToggle.isOn = false;

        subtitleText.text = register ? Texts.RegisterSubtitle : Texts.LoginSubtitle;
        submitLabel.text = register ? Texts.RegisterButton : Texts.LoginButton;

        StyleTab(loginTab, loginTabLabel, !register);
        StyleTab(registerTab, registerTabLabel, register);

        ShowMessage("", false);
        Focus(usernameField.text.Length == 0 ? usernameField : passwordField);
    }

    private void SetBusy(bool value)
    {
        busy = value;

        submitButton.interactable = !value;
        loginTab.interactable = !value;
        registerTab.interactable = !value;
        if (backButton != null) backButton.interactable = !value;
        usernameField.interactable = !value;
        passwordField.interactable = !value;
        confirmField.interactable = !value;
        birthYearField.interactable = !value;
        termsToggle.interactable = !value;

        if (serverField != null)
            serverField.interactable = !value;
    }

    private void ShowMessage(string message, bool isError)
    {
        messageText.text = message;
        messageText.color = isError ? ErrorColor : MutedColor;
    }

    private void FocusNext(int direction)
    {
        var order = new List<TMP_InputField> { usernameField, passwordField };
        if (mode == Mode.Register)
        {
            order.Add(confirmField);
            order.Add(birthYearField);
        }
        if (serverField != null && serverField.gameObject.activeInHierarchy) order.Add(serverField);

        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        int current = -1;

        for (int i = 0; i < order.Count; i++)
        {
            if (order[i].gameObject == selected)
            {
                current = i;
                break;
            }
        }

        int next = current < 0 ? 0 : (current + direction + order.Count) % order.Count;
        Focus(order[next]);
    }

    private static void Focus(TMP_InputField field)
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(field.gameObject);

        field.ActivateInputField();
    }

    private static void StyleTab(Button tab, TMP_Text label, bool active)
    {
        // The active tab is a filled green pill; the other sits flat on the tab track.
        tab.GetComponent<Image>().color = active ? AccentColor : FieldColor;
        label.color = active ? Color.white : MutedColor;
    }

    // ------------------------------------------------------------------
    //  Building the UI
    // ------------------------------------------------------------------

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null)
            return;

        // This project uses the new Input System only (Player Settings > Active
        // Input Handling). The default StandaloneInputModule would throw every
        // frame, so use InputSystemUIInputModule, and give it actions explicitly:
        // one added from code otherwise starts with none and ignores clicks.
        var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    private void BuildUi()
    {
        roundedSprite = CreateRoundedSprite(16);
        uiResources = new TMP_DefaultControls.Resources
        {
            standard = roundedSprite,
            background = roundedSprite,
            inputField = roundedSprite
        };

        var canvasObject = new GameObject(
            "AuthCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );
        canvasObject.transform.SetParent(transform, false);

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        Image background = CreateImage("Background", canvasObject.transform, BackgroundColor, null);
        Stretch(background.rectTransform);

        // Same island panorama as the loading screen, scaled to cover, under a soft dark veil.
        Sprite art = LoadingScreenArt.Background;
        if (art != null)
        {
            var clip = new GameObject("ArtClip", typeof(RectTransform), typeof(RectMask2D));
            clip.transform.SetParent(canvasObject.transform, false);
            Stretch((RectTransform)clip.transform);
            Image artImage = CreateImage("Art", clip.transform, Color.white, art);
            artImage.preserveAspect = false;
            artImage.raycastTarget = false;
            Stretch(artImage.rectTransform);
            var fitter2 = artImage.gameObject.AddComponent<AspectRatioFitter>();
            fitter2.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter2.aspectRatio = art.rect.width / Mathf.Max(1f, art.rect.height);
        }
        Image veil = CreateImage("Veil", canvasObject.transform, OverlayColor, null);
        veil.raycastTarget = false;
        Stretch(veil.rectTransform);

        backButton = AddButton(canvasObject.transform, Texts.Back, PanelColor, InkColor, 60f, out TMP_Text backLabel);
        backLabel.fontSize = 24f;
        backButton.gameObject.AddComponent<Outline>().effectColor = FrameColor;
        var backRect = (RectTransform)backButton.transform;
        backRect.anchorMin = backRect.anchorMax = new Vector2(0f, 1f);
        backRect.pivot = new Vector2(0f, 1f);
        backRect.anchoredPosition = new Vector2(40f, -40f);
        backRect.sizeDelta = new Vector2(170f, 60f);
        backButton.onClick.AddListener(GoBack);

        Image panel = CreateImage("Panel", canvasObject.transform, PanelColor, roundedSprite);
        panel.type = Image.Type.Sliced;
        panel.pixelsPerUnitMultiplier = 0.55f;   // larger corners than the fields
        // A wooden rim and a soft drop shadow, like the Main Menu signs.
        var rim = panel.gameObject.AddComponent<Outline>();
        rim.effectColor = FrameColor;
        rim.effectDistance = new Vector2(3f, -3f);
        var shadow = panel.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -10f);

        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(PanelWidth, 0f);

        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(56, 56, 48, 44);
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Transform content = panel.transform;

        // The art already carries the logo, so the card opens with its own heading instead.
        subtitleText = AddText(content, "", 44f, InkColor, FontStyles.Bold);
        subtitleText.alignment = TextAlignmentOptions.Center;
        if (LumiWorldUITheme.Display != null) subtitleText.font = LumiWorldUITheme.Display;

        // Two pills side by side, no track behind them.
        var tabRow = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        tabRow.transform.SetParent(content, false);
        var tabLayout = tabRow.GetComponent<HorizontalLayoutGroup>();
        tabLayout.spacing = 10f;
        tabLayout.childControlWidth = true;
        tabLayout.childControlHeight = true;
        tabLayout.childForceExpandWidth = true;
        tabLayout.childForceExpandHeight = true;
        SetHeight(tabRow, 54f);

        loginTab = AddButton(tabRow.transform, Texts.LoginTab, PanelColor, MutedColor, 54f, out loginTabLabel);
        registerTab = AddButton(tabRow.transform, Texts.RegisterTab, PanelColor, MutedColor, 54f, out registerTabLabel);
        loginTab.onClick.AddListener(() => SetMode(Mode.Login));
        registerTab.onClick.AddListener(() => SetMode(Mode.Register));

        usernameField = AddLabeledField(content, Texts.UsernameLabel, Texts.UsernamePlaceholder, false, out _);
        usernameField.characterLimit = 20;
        usernameField.onValidateInput = (text, index, added) => IsUsernameCharacter(added) ? added : '\0';

        passwordField = AddLabeledField(content, Texts.PasswordLabel, Texts.PasswordPlaceholder, true, out _);
        confirmField = AddLabeledField(content, Texts.ConfirmLabel, Texts.ConfirmPlaceholder, true, out confirmRow);

        // Chỉ hiện ở tab Register: năm sinh (4 chữ số) + ô đồng ý Điều khoản / Chính sách
        birthYearField = AddLabeledField(content, Texts.BirthYearLabel, Texts.BirthYearPlaceholder, false, out birthYearRow);
        birthYearField.contentType = TMP_InputField.ContentType.IntegerNumber;
        birthYearField.characterLimit = 4;
        birthYearField.onValidateInput = (text, index, added) => added >= '0' && added <= '9' ? added : '\0';
        birthYearField.onValueChanged.AddListener(OnBirthYearChanged);

        termsToggle = AddCheckbox(content, Texts.TermsLabel, out termsRow);

        legalLinksRow = new GameObject("Legal Links", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        legalLinksRow.transform.SetParent(content, false);
        var linksLayout = legalLinksRow.GetComponent<HorizontalLayoutGroup>();
        linksLayout.spacing = 10f;
        linksLayout.childControlWidth = true;
        linksLayout.childControlHeight = true;
        linksLayout.childForceExpandWidth = true;
        linksLayout.childForceExpandHeight = true;
        SetHeight(legalLinksRow, 32f);
        AddLink(legalLinksRow.transform, Texts.TermsLink, "/dieu-khoan/");
        AddLink(legalLinksRow.transform, Texts.PrivacyLink, "/chinh-sach/");

        messageText = AddText(content, "", 20f, MutedColor, FontStyles.Normal);
        messageText.alignment = TextAlignmentOptions.Center;
        SetHeight(messageText.gameObject, 54f);   // reserve two lines so the panel does not jump

        submitButton = AddButton(content, "", AccentColor, Color.white, 64f, out submitLabel);
        submitButton.onClick.AddListener(Submit);

        if (showServerField)
        {
            // Players rarely need this, so it sits behind a small link and opens by itself
            // when the server cannot be reached.
            Button toggle = AddButton(content, Texts.ShowServer, PanelColor, MutedColor, 36f, out serverToggleLabel);
            serverToggleLabel.fontSize = 19f;
            serverToggleLabel.fontStyle = FontStyles.Underline;
            toggle.onClick.AddListener(() => SetServerFieldVisible(!serverRow.activeSelf));

            serverField = AddLabeledField(content, Texts.ServerLabel, "https://", false, out serverRow);
            serverField.pointSize = 18f;
            serverField.characterLimit = 200;
            serverField.text = ApiClient.BaseUrl;
            SetHeight(serverField.gameObject, 44f);
            SetServerFieldVisible(string.IsNullOrEmpty(ApiClient.BaseUrl));
        }
    }

    private TMP_InputField AddLabeledField(
        Transform parent,
        string label,
        string placeholder,
        bool password,
        out GameObject row)
    {
        row = new GameObject(label, typeof(RectTransform), typeof(VerticalLayoutGroup));
        row.transform.SetParent(parent, false);

        var layout = row.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        AddText(row.transform, label, 19f, MutedColor, FontStyles.Bold);

        GameObject fieldObject = TMP_DefaultControls.CreateInputField(uiResources);
        fieldObject.name = label + " Field";
        fieldObject.transform.SetParent(row.transform, false);
        SetHeight(fieldObject, 60f);

        var image = fieldObject.GetComponent<Image>();
        image.color = FieldColor;
        image.type = Image.Type.Sliced;

        var field = fieldObject.GetComponent<TMP_InputField>();
        ApplyFont(field.textComponent, false);
        ApplyFont((TMP_Text)field.placeholder, false);
        field.fontAsset = field.textComponent.font;
        field.pointSize = 25f;
        field.textComponent.color = InkColor;
        field.textComponent.alignment = TextAlignmentOptions.MidlineLeft;

        // Gạch dọc nhấp nháy chỗ đang gõ (như ô nhập trên web) và nền bôi đen khi chọn chữ
        field.customCaretColor = true;
        field.caretColor = InkColor;
        field.caretWidth = 2;
        field.caretBlinkRate = 0.85f;
        field.selectionColor = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.35f);

        var placeholderText = (TMP_Text)field.placeholder;
        placeholderText.text = placeholder;
        placeholderText.color = MutedColor;
        placeholderText.fontStyle = FontStyles.Normal;
        placeholderText.alignment = TextAlignmentOptions.MidlineLeft;

        RectTransform textArea = field.textViewport;
        textArea.offsetMin = new Vector2(18f, 4f);
        textArea.offsetMax = new Vector2(-18f, -4f);

        if (password)
        {
            field.contentType = TMP_InputField.ContentType.Password;
            field.asteriskChar = '•';
            field.characterLimit = MaxPasswordLength;
        }

        // Tab moves between fields; it must never be typed into one. The username
        // field replaces this with a stricter validator that also rejects tab.
        field.onValidateInput = (text, index, added) => added == '\t' ? '\0' : added;

        return field;
    }

    /// <summary>Ô tick tự dựng: cả hàng (ô vuông + chữ) bấm được, dấu tick là hình vuông xanh bên trong.</summary>
    private Toggle AddCheckbox(Transform parent, string label, out GameObject row)
    {
        row = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Toggle), typeof(HorizontalLayoutGroup));
        row.transform.SetParent(parent, false);
        row.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);   // trong suốt, chỉ để nhận click

        var layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        Image box = CreateImage("Box", row.transform, FieldColor, roundedSprite);
        box.type = Image.Type.Sliced;
        box.gameObject.AddComponent<Outline>().effectColor = FrameColor;
        var boxSize = box.gameObject.AddComponent<LayoutElement>();
        boxSize.minWidth = boxSize.preferredWidth = 34f;
        boxSize.minHeight = boxSize.preferredHeight = 34f;

        Image check = CreateImage("Check", box.transform, AccentColor, roundedSprite);
        check.type = Image.Type.Sliced;
        check.raycastTarget = false;
        Stretch(check.rectTransform);
        check.rectTransform.offsetMin = new Vector2(7f, 7f);
        check.rectTransform.offsetMax = new Vector2(-7f, -7f);

        TMP_Text text = AddText(row.transform, label, 19f, InkColor, FontStyles.Normal);
        text.textWrappingMode = TextWrappingModes.Normal;
        var textSize = text.gameObject.AddComponent<LayoutElement>();
        textSize.flexibleWidth = 1f;

        var toggle = row.GetComponent<Toggle>();
        toggle.targetGraphic = box;
        toggle.graphic = check;
        toggle.isOn = false;
        return toggle;
    }

    private void AddLink(Transform parent, string label, string path)
    {
        Button link = AddButton(parent, label, PanelColor, AccentColor, 32f, out TMP_Text text);
        text.fontSize = 18f;
        text.fontStyle = FontStyles.Underline;
        link.onClick.AddListener(() => OpenSitePage(path));
    }

    private Button AddButton(
        Transform parent,
        string label,
        Color background,
        Color textColor,
        float height,
        out TMP_Text labelText)
    {
        GameObject buttonObject = TMP_DefaultControls.CreateButton(uiResources);
        buttonObject.name = string.IsNullOrEmpty(label) ? "Submit Button" : label + " Button";
        buttonObject.transform.SetParent(parent, false);
        SetHeight(buttonObject, height);

        var image = buttonObject.GetComponent<Image>();
        image.color = background;
        image.type = Image.Type.Sliced;

        var button = buttonObject.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.93f, 0.93f, 0.93f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(1f, 1f, 1f, 0.55f);
        button.colors = colors;

        labelText = buttonObject.GetComponentInChildren<TMP_Text>();
        labelText.text = label;
        labelText.fontSize = 25f;
        labelText.fontStyle = FontStyles.Bold;
        labelText.color = textColor;
        ApplyFont(labelText, true);

        return button;
    }

    private TMP_Text AddText(Transform parent, string value, float size, Color color, FontStyles style)
    {
        GameObject textObject = TMP_DefaultControls.CreateText(uiResources);
        textObject.transform.SetParent(parent, false);

        var text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        ApplyFont(text, style == FontStyles.Bold);

        return text;
    }

    /// <summary>The game's UI fonts (Nunito), falling back to TMP's default when not found.</summary>
    private static void ApplyFont(TMP_Text text, bool heading)
    {
        if (text == null) return;
        TMP_FontAsset font = heading ? LumiWorldUITheme.Heading : LumiWorldUITheme.Body;
        if (font != null) text.font = font;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Image CreateImage(string name, Transform parent, Color color, Sprite sprite)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);

        var image = imageObject.GetComponent<Image>();
        image.color = color;
        image.sprite = sprite;

        return image;
    }

    private static void SetHeight(GameObject target, float height)
    {
        // Explicit check rather than ??: Unity objects override == null, and ??
        // bypasses that override.
        if (!target.TryGetComponent(out LayoutElement element))
            element = target.AddComponent<LayoutElement>();

        element.minHeight = height;
        element.preferredHeight = height;
    }

    private static bool IsUsernameCharacter(char c)
    {
        return (c >= 'a' && c <= 'z') ||
               (c >= 'A' && c <= 'Z') ||
               (c >= '0' && c <= '9') ||
               c == '_';
    }

    /// <summary>
    /// A white square with anti-aliased rounded corners, 9-sliced so it
    /// stretches to any size. Generated here to avoid shipping a texture asset.
    /// </summary>
    private static Sprite CreateRoundedSprite(int radius)
    {
        int size = radius * 2 + 2;

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "AuthScreenRounded",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;

                // Distance from this pixel to the nearest corner centre; zero
                // along the straight edges.
                float dx = Mathf.Max(radius - px, Mathf.Max(0f, px - (size - radius)));
                float dy = Mathf.Max(radius - py, Mathf.Max(0f, py - (size - radius)));
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius)
        );
    }

    // ------------------------------------------------------------------
    //  Player-facing text, in one place so it can be localized later.
    // ------------------------------------------------------------------

    private static class Texts
    {
        public const string LoginTab = "Log In";
        public const string RegisterTab = "Register";
        public const string LoginSubtitle = "Welcome back";
        public const string RegisterSubtitle = "Create your account";

        public const string UsernameLabel = "Username";
        public const string UsernamePlaceholder = "3 to 20 letters, numbers or _";
        public const string PasswordLabel = "Password";
        public const string PasswordPlaceholder = "Enter your password";
        public const string ConfirmLabel = "Confirm password";
        public const string ConfirmPlaceholder = "Enter your password again";
        public const string BirthYearLabel = "Birth year";
        public const string BirthYearPlaceholder = "e.g. 2008";
        public const string TermsLabel = "I have read and agree to the Terms of Use and the Privacy Policy.";
        public const string TermsLink = "Terms of Use";
        public const string PrivacyLink = "Privacy Policy";
        public const string BirthYearInvalid = "Enter your birth year (from {0} to {1}).";
        public const string TermsNotAccepted = "Please accept the Terms of Use and the Privacy Policy to create an account.";
        public const string MinorNotice = "You're under 18: ask a parent before buying Gems, and play no more than 180 minutes a day.";
        public const string ServerNeededForLinks = "Enter the server address first to open this page.";
        public const string ServerLabel = "Server";
        public const string ShowServer = "Server settings";
        public const string HideServer = "Hide server settings";
        public const string Back = "Back";

        public const string LoginButton = "Log In";
        public const string RegisterButton = "Create Account";
        public const string LoggingIn = "Logging in…";
        public const string Registering = "Creating your account…";
        public const string Welcome = "Welcome, {0}!";

        public const string UsernameRequired = "Enter your username.";
        public const string PasswordRequired = "Enter your password.";
        public const string UsernameInvalid = "Usernames must be 3–20 characters, using only letters, numbers and underscores.";
        public const string PasswordTooShort = "Passwords must be at least 8 characters.";
        public const string PasswordMismatch = "The passwords don't match.";
        public const string UsernameTaken = "That username is already taken.";
        public const string InvalidCredentials = "Incorrect username or password.";
        public const string AccountSuspended = "This account can't be used right now.";

        public const string CannotReachServer = "Could not reach the server. Check the server address below and try again.";
        public const string ServerNoReply = "No reply from the server after 20 seconds. Check the server address below and try again.";
        public const string InsecureHttpBlocked = "Unity is blocking http:// connections. Use an https:// address instead.";
        public const string TooManyAttempts = "Too many attempts. Wait a minute, then try again.";
        public const string ServerError = "The server ran into a problem. Try again later.";
        public const string UnknownError = "Something went wrong (code {0}).";
        public const string GameSceneMissing = "You're logged in, but the game scene isn't in Build Settings yet.";
    }
}
