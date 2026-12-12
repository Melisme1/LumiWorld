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
    private const int MinBirthYear = 1900;   // giống server (AuthEndpoints.MinBirthYear) và trang web
    private const int MinPlayerAge = 13;   // chặn đăng ký ngay trên UI nếu chưa đủ 13 tuổi
    // Năm hiện tại theo giờ Việt Nam (UTC+7), cùng cách tính với server (nhánh T.Anh)
    private static int CurrentYear => DateTime.UtcNow.AddHours(7).Year;
    private const string TermsPath = "/dieu-khoan/";
    private const string PrivacyPath = "/chinh-sach/";
    private const int MaxPasswordLength = 128;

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
    private static readonly Color NoticeColor = new Color32(252, 236, 200, 255);
    private static readonly Color NoticeInkColor = new Color32(128, 84, 30, 255);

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
    private TMP_Dropdown birthYearDropdown;
    private GameObject birthRow;
    private GameObject ageRuleNotice;
    private Sprite arrowSprite;
    private Sprite checkSprite;
    private GameObject termsRow;
    private Toggle termsToggle;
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
        if (arrowSprite != null)
        {
            Destroy(arrowSprite.texture);
            Destroy(arrowSprite);
        }
        if (checkSprite != null)
        {
            Destroy(checkSprite.texture);
            Destroy(checkSprite);
        }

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

        string problem = Validate(username, password, confirmField.text);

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
                birthYear = ParseBirthYear(),
                acceptTerms = termsToggle != null && termsToggle.isOn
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

    private string Validate(string username, string password, string confirm)
    {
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

        int year = ParseBirthYear();
        if (year < MinBirthYear || year > CurrentYear)
            return Texts.BirthYearInvalid;

        if (IsTooYoung(year))
            return Texts.TooYoung;

        if (termsToggle == null || !termsToggle.isOn)
            return Texts.TermsRequired;

        return null;
    }

    /// <summary>Năm sinh đã gõ, 0 nếu trống hoặc không phải số.</summary>
    private int ParseBirthYear()
    {
        if (birthYearDropdown == null || birthYearDropdown.value <= 0) return 0;   // dòng 0 là "Select your birth year"
        return int.TryParse(birthYearDropdown.options[birthYearDropdown.value].text, out int year) ? year : 0;
    }

    /// <summary>Tuổi tính theo năm (năm nay − năm sinh), giống trang web và server.</summary>
    private static bool IsTooYoung(int birthYear)
    {
        return birthYear >= MinBirthYear && CurrentYear - birthYear < MinPlayerAge;
    }

    /// <summary>
    /// Chọn năm sinh xong: chưa đủ 13 tuổi thì báo ngay bằng thông báo của game (không chờ server);
    /// chọn lại năm hợp lệ thì xoá thông báo lỗi đó.
    /// </summary>
    private void RefreshBirthHint()
    {
        if (ageRuleNotice != null) ageRuleNotice.SetActive(mode == Mode.Register);
        if (messageText == null || mode != Mode.Register) return;

        int year = ParseBirthYear();
        if (IsTooYoung(year))
            ShowMessage(Texts.TooYoung, true);
        else if (messageText.text == Texts.TooYoung || messageText.text == Texts.BirthYearInvalid)
            ShowMessage("", false);
    }

    /// <summary>
    /// Link Điều khoản / Chính sách trên chính server đang kết nối (ô Server đang gõ, hoặc ApiClient.BaseUrl).
    /// Link tunnel đổi mỗi lần bật server nên không ghi cố định.
    /// </summary>
    private string ServerPageUrl(string path)
    {
        string server = serverField != null ? serverField.text.Trim() : string.Empty;
        bool valid = server.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                     server.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (!valid) server = ApiClient.BaseUrl ?? string.Empty;
        return server.Trim().TrimEnd('/') + path;
    }

    private void OpenLegalPage(string linkId)
    {
        string url = ServerPageUrl(linkId == "privacy" ? PrivacyPath : TermsPath);
        if (url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) Application.OpenURL(url);
        else ShowMessage(Texts.CannotReachServer, true);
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

        // Log In / Register đưa thẳng vào game: menu chỉ chạy ngầm sau màn tải rồi vào đảo.
        if (gameSceneName == "MainMenu")
        {
            MainMenuController.EnterGameAfterLogin = true;
            LoadingScreen.Show("Syncing your island...");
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
            case "INVALID_CREDENTIALS": return Texts.InvalidCredentials;
            case "ACCOUNT_SUSPENDED": return Texts.AccountSuspended;
            case "BIRTH_YEAR_INVALID": return Texts.BirthYearInvalid;
            case "TERMS_NOT_ACCEPTED": return Texts.TermsRequired;
        }

        if (error.StatusCode >= 500)
            return Texts.ServerError;

        // Chỉ hiện thông báo của game; câu chữ server gửi về (error.Detail) chỉ ghi vào Console.
        return string.Format(Texts.UnknownError, error.StatusCode);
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
        if (birthRow != null) birthRow.SetActive(register);
        if (birthYearDropdown != null) birthYearDropdown.SetValueWithoutNotify(0);
        if (termsRow != null) termsRow.SetActive(register);
        if (termsToggle != null) termsToggle.isOn = false;
        RefreshBirthHint();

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
        if (birthYearDropdown != null) birthYearDropdown.interactable = !value;
        if (termsToggle != null) termsToggle.interactable = !value;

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
        if (mode == Mode.Register) order.Add(confirmField);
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

        // Năm sinh (chỉ khi Đăng ký): danh sách thả xuống từ năm nay về 1900, như trang web
        BuildBirthYearRow(content);

        BuildTermsRow(content);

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

    /// <summary>
    /// Hàng "Birth year": nhãn, ô thả xuống (dòng 0 "Select your birth year", rồi năm nay … 1900),
    /// dòng giải thích nhỏ, và ô ghi chú vàng nhạt chỉ hiện khi năm đã chọn cho thấy người chơi dưới 18 tuổi.
    /// </summary>
    private void BuildBirthYearRow(Transform content)
    {
        birthRow = new GameObject(Texts.BirthYearLabel, typeof(RectTransform), typeof(VerticalLayoutGroup));
        birthRow.transform.SetParent(content, false);
        var rowLayout = birthRow.GetComponent<VerticalLayoutGroup>();
        rowLayout.spacing = 6f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = false;

        AddText(birthRow.transform, Texts.BirthYearLabel, 19f, MutedColor, FontStyles.Bold);

        arrowSprite = CreateArrowSprite(24);
        var dropdownResources = uiResources;
        dropdownResources.dropdown = arrowSprite;
        GameObject dropdownObject = TMP_DefaultControls.CreateDropdown(dropdownResources);
        dropdownObject.name = "Birth Year Dropdown";
        dropdownObject.transform.SetParent(birthRow.transform, false);
        SetHeight(dropdownObject, 60f);

        var frame = dropdownObject.GetComponent<Image>();
        frame.sprite = roundedSprite;
        frame.type = Image.Type.Sliced;
        frame.color = FieldColor;

        birthYearDropdown = dropdownObject.GetComponent<TMP_Dropdown>();
        ColorBlock colors = birthYearDropdown.colors;
        colors.highlightedColor = new Color(0.97f, 0.97f, 0.97f);
        colors.pressedColor = new Color(0.9f, 0.9f, 0.9f);
        birthYearDropdown.colors = colors;

        // Chữ đang chọn
        TMP_Text caption = birthYearDropdown.captionText;
        ApplyFont(caption, false);
        caption.fontSize = 25f;
        caption.color = InkColor;
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        caption.rectTransform.offsetMin = new Vector2(18f, 4f);
        caption.rectTransform.offsetMax = new Vector2(-52f, -4f);

        // Mũi tên tam giác nâu bên phải
        Transform arrow = dropdownObject.transform.Find("Arrow");
        if (arrow != null)
        {
            var arrowImage = arrow.GetComponent<Image>();
            arrowImage.sprite = arrowSprite;
            arrowImage.color = MutedColor;
            var arrowRect = (RectTransform)arrow;
            arrowRect.sizeDelta = new Vector2(18f, 12f);
            arrowRect.anchoredPosition = new Vector2(-22f, 0f);
        }

        // Danh sách năm: nền kem viền gỗ, mỗi dòng cao 40, cuộn chuột nhanh
        RectTransform template = birthYearDropdown.template;
        template.sizeDelta = new Vector2(0f, 280f);
        template.anchoredPosition = new Vector2(0f, -4f);
        var templateImage = template.GetComponent<Image>();
        templateImage.sprite = roundedSprite;
        templateImage.type = Image.Type.Sliced;
        templateImage.color = PanelColor;
        template.gameObject.AddComponent<Outline>().effectColor = FrameColor;
        var scroll = template.GetComponent<ScrollRect>();
        if (scroll != null) scroll.scrollSensitivity = 40f;

        Transform item = template.Find("Viewport/Content/Item");
        if (item != null)
        {
            var itemRect = (RectTransform)item;
            itemRect.sizeDelta = new Vector2(itemRect.sizeDelta.x, 40f);
            var contentRect = (RectTransform)item.parent;
            contentRect.sizeDelta = new Vector2(contentRect.sizeDelta.x, 40f);

            var itemBackground = item.Find("Item Background")?.GetComponent<Image>();
            if (itemBackground != null) itemBackground.color = PanelColor;
            var itemToggle = item.GetComponent<Toggle>();
            if (itemToggle != null)
            {
                ColorBlock itemColors = itemToggle.colors;
                itemColors.normalColor = PanelColor;
                itemColors.highlightedColor = FieldColor;
                itemColors.pressedColor = FieldColor;
                itemColors.selectedColor = FieldColor;
                itemToggle.colors = itemColors;
            }

            // Dòng đang chọn: vạch xanh bên trái
            var checkmark = item.Find("Item Checkmark")?.GetComponent<Image>();
            if (checkmark != null)
            {
                checkmark.sprite = roundedSprite;
                checkmark.type = Image.Type.Sliced;
                checkmark.pixelsPerUnitMultiplier = 3f;
                checkmark.color = AccentColor;
                var checkRect = checkmark.rectTransform;
                checkRect.anchorMin = new Vector2(0f, 0.5f);
                checkRect.anchorMax = new Vector2(0f, 0.5f);
                checkRect.sizeDelta = new Vector2(6f, 24f);
                checkRect.anchoredPosition = new Vector2(12f, 0f);
            }

            var itemLabel = item.Find("Item Label")?.GetComponent<TMP_Text>();
            if (itemLabel != null)
            {
                ApplyFont(itemLabel, false);
                itemLabel.fontSize = 22f;
                itemLabel.color = InkColor;
                itemLabel.alignment = TextAlignmentOptions.MidlineLeft;
                itemLabel.rectTransform.offsetMin = new Vector2(28f, 0f);
            }
        }

        Transform handle = template.Find("Scrollbar/Sliding Area/Handle");
        if (handle != null) handle.GetComponent<Image>().color = FrameColor;
        Transform scrollbar = template.Find("Scrollbar");
        if (scrollbar != null) scrollbar.GetComponent<Image>().color = FieldColor;

        var options = new List<string> { Texts.BirthYearPlaceholder };
        for (int year = CurrentYear; year >= MinBirthYear; year--) options.Add(year.ToString());
        birthYearDropdown.ClearOptions();
        birthYearDropdown.AddOptions(options);
        birthYearDropdown.SetValueWithoutNotify(0);
        birthYearDropdown.onValueChanged.AddListener(_ => RefreshBirthHint());

        // Luật chơi của game (luôn hiện khi Đăng ký): đủ 13 tuổi trở lên, không quá 180 phút mỗi ngày
        Image notice = CreateImage("Age Rule Notice", birthRow.transform, NoticeColor, roundedSprite);
        notice.type = Image.Type.Sliced;
        notice.pixelsPerUnitMultiplier = 1.5f;
        var noticeLayout = notice.gameObject.AddComponent<VerticalLayoutGroup>();
        noticeLayout.padding = new RectOffset(14, 14, 8, 8);
        noticeLayout.childControlWidth = true;
        noticeLayout.childControlHeight = true;
        noticeLayout.childForceExpandWidth = true;
        noticeLayout.childForceExpandHeight = false;
        TMP_Text noticeText = AddText(notice.transform, Texts.AgeRule, 17f, NoticeInkColor, FontStyles.Normal);
        noticeText.textWrappingMode = TextWrappingModes.Normal;
        ageRuleNotice = notice.gameObject;
    }

    /// <summary>Dấu tích (✓) nét dày bo tròn, khử răng cưa, màu trắng để tô bằng Image.color.</summary>
    private static Sprite CreateCheckSprite(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "AuthScreenCheck",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        // Ba điểm của dấu tích (toạ độ 0..1, gốc ở dưới bên trái)
        Vector2 a = new Vector2(0.18f, 0.52f) * size;
        Vector2 b = new Vector2(0.42f, 0.27f) * size;
        Vector2 c = new Vector2(0.84f, 0.75f) * size;
        float halfThickness = size * 0.075f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float distance = Mathf.Min(DistanceToSegment(p, a, b), DistanceToSegment(p, b, c));
                float alpha = Mathf.Clamp01(halfThickness - distance + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>Tam giác trỏ xuống, khử răng cưa, dùng làm mũi tên của ô thả xuống.</summary>
    private static Sprite CreateArrowSprite(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "AuthScreenArrow",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Đỉnh ở dưới (y = 0), cạnh đáy ở trên (y = size)
                float py = y + 0.5f;
                float halfWidth = half * (py / size);
                float distance = halfWidth - Mathf.Abs(x + 0.5f - half);
                float alpha = Mathf.Clamp01(distance + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>
    /// Ô tích "Tôi đồng ý Điều khoản sử dụng và Chính sách bảo mật". Hai cụm chữ là link (TMP &lt;link&gt;)
    /// mở trang /dieu-khoan/ và /chinh-sach/ trên server; bấm vào chỗ khác của dòng chữ thì tích / bỏ tích.
    /// </summary>
    private void BuildTermsRow(Transform content)
    {
        termsRow = new GameObject("Terms", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        termsRow.transform.SetParent(content, false);
        var rowLayout = termsRow.GetComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 12f;
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        // Ô vuông bo góc màu ô nhập, dấu tích xanh khi bật
        Image box = CreateImage("Checkbox", termsRow.transform, FieldColor, roundedSprite);
        box.type = Image.Type.Sliced;
        box.pixelsPerUnitMultiplier = 1.6f;
        box.gameObject.AddComponent<Outline>().effectColor = FrameColor;
        var boxLayout = box.gameObject.AddComponent<LayoutElement>();
        boxLayout.minWidth = boxLayout.preferredWidth = 32f;
        boxLayout.minHeight = boxLayout.preferredHeight = 32f;

        Image check = CreateImage("Checkmark", box.transform, AccentColor, roundedSprite);
        check.type = Image.Type.Sliced;
        check.pixelsPerUnitMultiplier = 2f;
        Stretch(check.rectTransform);
        // Dấu tích vẽ bằng hình (font Nunito không có ký tự ✓, hiện thành ô vuông rỗng)
        checkSprite = CreateCheckSprite(64);
        Image tick = CreateImage("Tick", check.transform, Color.white, checkSprite);
        tick.preserveAspect = true;
        tick.raycastTarget = false;
        Stretch(tick.rectTransform);
        tick.rectTransform.offsetMin = new Vector2(5f, 5f);
        tick.rectTransform.offsetMax = new Vector2(-5f, -5f);

        termsToggle = box.gameObject.AddComponent<Toggle>();
        termsToggle.targetGraphic = box;
        termsToggle.graphic = check;
        termsToggle.isOn = false;

        TMP_Text label = AddText(termsRow.transform, Texts.TermsAgreement, 18f, InkColor, FontStyles.Normal);
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = true;
        var labelLayout = label.gameObject.AddComponent<LayoutElement>();
        labelLayout.flexibleWidth = 1f;
        var links = label.gameObject.AddComponent<AuthTermsLink>();
        links.Init(label, OpenLegalPage, () => { if (termsToggle.interactable) termsToggle.isOn = !termsToggle.isOn; });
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
        public const string BirthYearPlaceholder = "Select your birth year";
        public const string AgeRule = "<b>LumiWorld is for players aged 13 and over.</b> Please play no more than 180 minutes a day.";
        public const string BirthYearInvalid = "Select your birth year.";
        public const string TooYoung = "You must be at least 13 years old to create an account.";
        public const string TermsAgreement = "I have read and agree to the <link=\"terms\"><u><color=#558B3E><b>Terms of Use</b></color></u></link> and the <link=\"privacy\"><u><color=#558B3E><b>Privacy Policy</b></color></u></link>.";
        public const string TermsRequired = "You need to accept the Terms of Use and the Privacy Policy to create an account.";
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
