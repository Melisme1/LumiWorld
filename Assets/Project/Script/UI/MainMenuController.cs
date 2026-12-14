using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.IO;

public class MainMenuController : MonoBehaviour
{
    [Header("Scenes")]
    [SerializeField] private string gameSceneName = "GameScene";

    [Header("Buttons")]
    [SerializeField] private Button continueButton;

    [Header("Tutorial")]
    [Tooltip("Link trang hướng dẫn online (https://...). Để trống thì mở bản đi kèm game trong StreamingAssets/Tutorial.")]
    [SerializeField] private string onlineTutorialUrl = "";

    // Scene đăng nhập, phải có trong Build Settings (xem Tools > LumiWorld > Set Up Login Scene)
    private const string LoginSceneName = "Login";

    private static readonly Color32 AccentColor = new Color32(63, 125, 90, 255);
    private static readonly Color32 AccountBadgeFill = new Color32(28, 36, 32, 152);
    private static readonly Color32 AccountBadgeBorder = new Color32(255, 255, 255, 42);

    // Dòng trạng thái tài khoản và nút Log In / Log Out, tạo lúc chạy để không phải sửa scene
    private GameObject accountBadgeObject;
    private TextMeshProUGUI accountText;
    private TextMeshProUGUI accountButtonLabel;
    private Button accountButton;

    // Server vừa từ chối token (401), nên dòng trạng thái báo hết phiên
    private bool sessionRejected;

    // New Game chỉ hiện cho tài khoản chưa có world; tài khoản đã có world chỉ thấy Continue.
    private Button newGameButton;
    private SaveSync.CloudSaveState saveState = SaveSync.CloudSaveState.Unknown;
    private Coroutine saveCheck;
    private int saveCheckId;

    // The player pressed New Game before logging in. Kept only to be cleared; the menu no longer
    // starts the game by itself after login.
    private static bool startNewGameAfterLogin;

    /// <summary>The player left the login screen with Back: forget the pending New Game.</summary>
    public static void CancelPendingNewGame() => startNewGameAfterLogin = false;


    private void OnEnable()
    {
        ApiClient.SessionExpired += HandleSessionExpired;
    }

    private void OnDisable()
    {
        ApiClient.SessionExpired -= HandleSessionExpired;
    }

    private void Start()
    {
        InitializeMenu();
    }


    private void InitializeMenu()
    {
        EnsureFullscreenBackground();
        BuildAccountBar();
        BindMenuButton("Tutorial", OnTutorial);
        BindMenuButton("Setting", OnSettings);
        if (continueButton == null) continueButton = FindMenuButton("Continue");
        newGameButton = FindMenuButton("NewGame");
        RefreshAccountBar();
        RefreshPlayButtons(recheck: true);
    }

    private Canvas FindMenuCanvas()
    {
        var rootObjects = gameObject.scene.GetRootGameObjects();
        foreach (var root in rootObjects)
        {
            Canvas canvas = root.GetComponentInChildren<Canvas>(true);
            if (canvas != null) return canvas;
        }
        return FindAnyObjectByType<Canvas>();
    }

    /// <summary>
    /// Ensures the Main Menu background covers 100% of any viewport aspect ratio (4:3, 16:10, 16:9, 21:9...)
    /// without letterboxing, stretching distortion, or exposing the default camera skybox.
    /// </summary>
    private void EnsureFullscreenBackground()
    {
        Canvas canvas = FindMenuCanvas();
        if (canvas == null) return;

        Image bgImage = null;
        Transform canvasTransform = canvas.transform;
        for (int i = 0; i < canvasTransform.childCount; i++)
        {
            Transform child = canvasTransform.GetChild(i);
            if (child.GetComponent<Button>() != null) continue;
            Image candidate = child.GetComponent<Image>();
            if (candidate != null && candidate.sprite != null)
            {
                bgImage = candidate;
                break;
            }
        }

        if (bgImage == null) return;

        RectTransform rt = bgImage.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;
        bgImage.preserveAspect = false;

        AspectRatioFitter fitter = bgImage.GetComponent<AspectRatioFitter>();
        if (fitter == null) fitter = bgImage.gameObject.AddComponent<AspectRatioFitter>();

        Rect spriteRect = bgImage.sprite.rect;
        float ratio = spriteRect.height > 0.01f ? spriteRect.width / spriteRect.height : (16f / 9f);
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = ratio;
    }

    /// <summary>Finds a menu button by its GameObject name in this scene, inactive ones included.</summary>
    private Button FindMenuButton(string objectName)
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name != objectName) continue;
                Button button = child.GetComponent<Button>();
                if (button != null) return button;
            }
        }
        return null;
    }

    /// <summary>Hooks a menu button found by its GameObject name, so the scene needs no wiring.</summary>
    private void BindMenuButton(string objectName, UnityEngine.Events.UnityAction action)
    {
        Button button = FindMenuButton(objectName);

        if (button == null)
        {
            Debug.LogWarning($"MainMenuController: {objectName} button was not found under the menu hierarchy.");
            return;
        }

        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }


    // ========================================
    // CONTINUE / NEW GAME VISIBILITY
    // ========================================

    /// <summary>
    /// Shows exactly one start button:
    /// - not logged in: New Game (opens the Register tab);
    /// - logged in, account has no world yet: New Game, used once;
    /// - logged in, account has a world, or the server cannot be reached: Continue.
    /// </summary>
    private void RefreshPlayButtons(bool recheck)
    {
        if (!AuthSession.IsLoggedIn)
        {
            CancelSaveCheck();
            saveState = SaveSync.CloudSaveState.Unknown;
            ShowPlayButtons(showContinue: false, showNewGame: true, interactable: true);
            return;
        }

        if (recheck || saveCheck == null && saveState == SaveSync.CloudSaveState.Unknown)
        {
            CancelSaveCheck();
            // While asking the server, keep Continue in place but not clickable so the menu does not jump.
            ShowPlayButtons(showContinue: true, showNewGame: false, interactable: false);
            int id = ++saveCheckId;
            saveCheck = StartCoroutine(SaveSync.CheckCloudSave(state =>
            {
                if (id != saveCheckId) return;
                saveCheck = null;
                saveState = state;
                // Never enter the game on its own: back from login the player always sees
                // the right button (New Game for a new account, Continue otherwise) and chooses.
                startNewGameAfterLogin = false;
                ApplySaveState();
            }));
            return;
        }

        ApplySaveState();
    }

    private void ApplySaveState()
    {
        bool isNewAccount = saveState == SaveSync.CloudSaveState.Missing;
        ShowPlayButtons(showContinue: !isNewAccount, showNewGame: isNewAccount, interactable: true);
    }

    private void ShowPlayButtons(bool showContinue, bool showNewGame, bool interactable)
    {
        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(showContinue);
            continueButton.interactable = interactable;
        }
        if (newGameButton != null)
        {
            newGameButton.gameObject.SetActive(showNewGame);
            newGameButton.interactable = interactable;
        }
    }

    private void CancelSaveCheck()
    {
        saveCheckId++;
        if (saveCheck != null) StopCoroutine(saveCheck);
        saveCheck = null;
    }


    // ========================================
    // PLAY
    // ========================================

    private bool startingGame;

    /// <summary>
    /// Nút Continue. Chưa đăng nhập thì mở màn đăng nhập, đăng nhập xong quay về đây.
    /// Đã đăng nhập thì tải save mới nhất từ server (nếu lấy được), rồi vào MapBuilding:
    /// có save thì dựng lại đảo cũ, chưa có thì sinh đảo mới (WorldSaveSystem).
    /// </summary>
    public void OnPlay()
    {
        if (!AuthSession.IsLoggedIn)
        {
            Debug.Log("Chưa đăng nhập, mở màn đăng nhập.");
            startNewGameAfterLogin = false;
            AuthScreen.OpenRegisterNext = false;
            SceneManager.LoadScene(LoginSceneName);
            return;
        }

        if (startingGame) return;
        startingGame = true;
        DestroyAccountBar();
        // Rời đảo người khác bằng đường khác ngoài Back home (về menu) thì vẫn vào đảo của mình
        if (VisitSession.Active) VisitSession.End();
        // Loading screen covers the cloud sync and the scene load until the island is built.
        LoadingScreen.Show("Syncing your island...");
        StartCoroutine(SaveSync.PullBeforePlay(() => LoadingScreen.LoadScene(gameSceneName)));
    }

    public void OnNewGame()
    {
        if (!AuthSession.IsLoggedIn)
        {
            // Not logged in: open the Register tab (Log In is one tap away). Back on the menu,
            // a brand-new account sees New Game, an account with a world sees Continue.
            startNewGameAfterLogin = true;
            AuthScreen.OpenRegisterNext = true;
            SceneManager.LoadScene(LoginSceneName);
            return;
        }
        if (startingGame) return;

        // New Game is a one-time start for a new account; an existing world is never replaced here.
        if (saveState == SaveSync.CloudSaveState.Exists)
        {
            GameDialogUI.ShowNotice("This account already has a world. Press Continue to keep playing.");
            ApplySaveState();
            return;
        }

        GameDialogUI.ShowConfirm(
            "A quiet little island is waiting just for you. Ready to plant your first seeds?",
            () => StartCoroutine(CreateNewGame()),
            confirmText: "LET'S GO", cancelText: "NOT YET", title: "A NEW ADVENTURE");
    }

    private System.Collections.IEnumerator CreateNewGame()
    {
        if (startingGame) yield break;
        startingGame = true;
        if (VisitSession.Active) VisitSession.End();
        bool created = false;
        string error = null;
        LoadingScreen.Show("Creating a new world...");
        yield return SaveSync.StartNewGame((success, message) => { created = success; error = message; },
            firstWorldOnly: true);
        if (!created)
        {
            startingGame = false;
            LoadingScreen.Hide();
            GameDialogUI.ShowNotice(error ?? "Failed to create new world.");
            // The account may already have a world (made on another computer): show the right button.
            RefreshPlayButtons(recheck: true);
            yield break;
        }
        // Unity's Destroy is deferred; let old persistent economy objects disappear first.
        yield return null;
        DestroyAccountBar();
        LoadingScreen.LoadScene(gameSceneName, "Loading your new island...");
    }

    public void OnContinue() => OnPlay();

    /// <summary>
    /// Mở trang hướng dẫn. Có link online thì mở link đó; không thì mở bản HTML đi kèm game.
    /// Bản đi kèm nằm trong StreamingAssets, khi build sẽ được chép vào [Tên game]_Data/StreamingAssets,
    /// nên đường dẫn luôn tính theo chỗ người chơi giải nén game, không phụ thuộc máy build.
    /// </summary>
    public void OnTutorial()
    {
        string url = onlineTutorialUrl != null ? onlineTutorialUrl.Trim() : string.Empty;
        if (url.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase))
        {
            Application.OpenURL(url);
            return;
        }

        string tutorialPath = Path.GetFullPath(Path.Combine(Application.streamingAssetsPath, "Tutorial", "index.html"));
        if (!File.Exists(tutorialPath))
        {
            Debug.LogError($"MainMenuController: Tutorial page not found at '{tutorialPath}'.");
            GameDialogUI.ShowNotice("The tutorial files are missing from this copy of the game. Please re-download the game.");
            return;
        }

        OpenLocalPage(tutorialPath);
    }

    /// <summary>
    /// Mở file HTML trong máy bằng trình duyệt mặc định.
    /// Trên Windows giao thẳng đường dẫn file cho hệ điều hành (như khi nhấp đúp file), vì URL file://
    /// đã mã hóa (%20, %E1%BA...) hay bị Windows từ chối khi thư mục có dấu cách hoặc tiếng Việt,
    /// ví dụ C:\Users\Thầy\Downloads\LumiWorld build\.
    /// </summary>
    private static void OpenLocalPage(string fullPath)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo(fullPath) { UseShellExecute = true };
            System.Diagnostics.Process.Start(startInfo);
            return;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"MainMenuController: could not open '{fullPath}' directly ({e.Message}); trying file URL.");
        }
#endif
        Application.OpenURL("file:///" + fullPath.Replace('\\', '/').TrimStart('/'));
    }


    // ========================================
    // ACCOUNT
    // ========================================

    private void OnAccountButton()
    {
        if (AuthSession.IsLoggedIn)
        {
            AuthSession.LogOut();
            sessionRejected = false;
            RefreshAccountBar();
            RefreshPlayButtons(recheck: false);
            return;
        }

        startNewGameAfterLogin = false;
        AuthScreen.OpenRegisterNext = false;
        SceneManager.LoadScene(LoginSceneName);
    }

    private void HandleSessionExpired()
    {
        sessionRejected = true;
        RefreshAccountBar();
        // Token rejected: do not ask the server again; Continue leads back through login.
        CancelSaveCheck();
        saveState = SaveSync.CloudSaveState.Unknown;
        ShowPlayButtons(showContinue: true, showNewGame: false, interactable: true);
    }

    private void OnDestroy()
    {
        DestroyAccountBar();
    }

    private void DestroyAccountBar()
    {
        if (accountBadgeObject != null) Destroy(accountBadgeObject);
        else if (accountText != null) Destroy(accountText.gameObject);
        if (accountButton != null) Destroy(accountButton.gameObject);
        accountBadgeObject = null;
        accountText = null;
        accountButton = null;
        accountButtonLabel = null;
    }

    private void BuildAccountBar()
    {
        if (accountText != null) return;

        // Ưu tiên tìm Canvas thuộc Scene MainMenu để tránh gán nhầm vào Canvas DontDestroyOnLoad (GameDialogUI)
        Canvas canvas = FindMenuCanvas();

        if (canvas == null)
        {
            Debug.LogWarning("MainMenuController: không có Canvas, không hiện được dòng tài khoản.");
            return;
        }

        accountBadgeObject = new GameObject("AccountBadge", typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        accountBadgeObject.transform.SetParent(canvas.transform, false);
        var badgeGraphic = accountBadgeObject.GetComponent<RoundedCapsuleGraphic>();
        badgeGraphic.ConfigurePill(AccountBadgeFill, AccountBadgeBorder, radius: 18f, fullCapsule: true, borderWidth: 1.1f, shadowAlpha: 0.14f, shadowDepth: 2f, shadowBlur: 4f);
        badgeGraphic.raycastTarget = false;
        var badgeLayout = accountBadgeObject.GetComponent<HorizontalLayoutGroup>();
        badgeLayout.padding = new RectOffset(16, 16, 6, 6);
        badgeLayout.childAlignment = TextAnchor.MiddleRight;
        badgeLayout.childControlWidth = true;
        badgeLayout.childControlHeight = true;
        var badgeFitter = accountBadgeObject.GetComponent<ContentSizeFitter>();
        badgeFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        badgeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        PlaceTopRight((RectTransform)accountBadgeObject.transform, new Vector2(-24f, -24f), new Vector2(260f, 38f));

        var textObject = new GameObject("AccountText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(accountBadgeObject.transform, false);
        accountText = textObject.GetComponent<TextMeshProUGUI>();
        accountText.fontSize = 22;
        accountText.alignment = TextAlignmentOptions.MidlineRight;
        accountText.color = Color.white;
        accountText.textWrappingMode = TextWrappingModes.NoWrap;

        var buttonObject = new GameObject("AccountButton", typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
        buttonObject.transform.SetParent(canvas.transform, false);
        var buttonGraphic = buttonObject.GetComponent<RoundedCapsuleGraphic>();
        buttonGraphic.ConfigurePill(AccentColor, new Color(1f, 1f, 1f, 0.22f), radius: 22f, fullCapsule: true, borderWidth: 1.2f, shadowAlpha: 0.18f, shadowDepth: 3f, shadowBlur: 5f);
        accountButton = buttonObject.GetComponent<Button>();
        accountButton.targetGraphic = buttonGraphic;
        accountButton.onClick.AddListener(OnAccountButton);
        PlaceTopRight((RectTransform)buttonObject.transform, new Vector2(-24f, -74f), new Vector2(168f, 44f));

        var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(buttonObject.transform, false);
        accountButtonLabel = labelObject.GetComponent<TextMeshProUGUI>();
        accountButtonLabel.fontSize = 21;
        accountButtonLabel.alignment = TextAlignmentOptions.Center;
        accountButtonLabel.color = Color.white;
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
    }

    private static void PlaceTopRight(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void RefreshAccountBar()
    {
        if (accountText == null) return;

        if (AuthSession.IsLoggedIn)
        {
            accountText.text = "Logged in as " + AuthSession.DisplayName;
            accountButtonLabel.text = "Log Out";
        }
        else if (sessionRejected || !string.IsNullOrEmpty(AuthSession.AccessToken))
        {
            accountText.text = "Session expired. Log in again.";
            accountButtonLabel.text = "Log In";
        }
        else
        {
            accountText.text = "Not logged in";
            accountButtonLabel.text = "Log In";
        }

        if (accountBadgeObject != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)accountBadgeObject.transform);
    }


    // ========================================
    // SETTINGS
    // ========================================

    /// <summary>Opens the shared Settings window (Audio, Display, Controls, Account) in Main Menu mode.</summary>
    public void OnSettings() => GameSettingsUI.OpenOrCreate(isMainMenu: true);

    public void OnCloseSettings() => GameSettingsUI.Instance?.Close();


    // ========================================
    // QUIT
    // ========================================

    public void OnQuit()
    {
        Debug.Log("Quit Game");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }


}
