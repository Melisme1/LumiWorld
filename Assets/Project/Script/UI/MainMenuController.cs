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
    [Tooltip("Để trống để mở /huong-dan/ trên website LumiWorld. Khi không kết nối được, dùng hướng dẫn offline trong StreamingAssets/Tutorial.")]
    [SerializeField] private string onlineTutorialUrl = "";

    // Trang hướng dẫn nằm trên website LumiWorld.
    private const string TutorialSection = "/huong-dan/";   // trang Hướng dẫn đầy đủ trên web của server

    // Scene đăng nhập, phải có trong Build Settings (xem Tools > LumiWorld > Set Up Login Scene)
    private const string LoginSceneName = "Login";

    // Thẻ tài khoản (trạng thái, tên, nút Log In / Log Out), tạo lúc chạy để không phải sửa scene.
    // Cùng bảng màu, khung gỗ và font Nunito với màn Login (AuthScreen).
    // Tông gỗ của các nút Continue / Settings / Quit và tông chữ, nút xanh của màn Login.
    private static readonly Color32 WoodFrameColor = new Color32(150, 101, 58, 255);
    private static readonly Color32 PlankColor = new Color32(248, 228, 196, 255);
    private static readonly Color32 PlankEdgeColor = new Color32(232, 200, 152, 255);
    private static readonly Color32 InkColor = new Color32(78, 53, 32, 255);
    private static readonly Color32 MutedColor = new Color32(138, 104, 72, 255);
    private static readonly Color32 ButtonGreen = new Color32(85, 139, 62, 255);
    private static readonly Color32 ButtonGreenDark = new Color32(58, 101, 42, 255);
    private static readonly Color32 AvatarColor = new Color32(228, 240, 214, 255);
    private static readonly Color32 WarningColor = new Color32(176, 72, 52, 255);

    private GameObject accountPanel;
    private TextMeshProUGUI accountStatusText;
    private TextMeshProUGUI accountText;
    private TextMeshProUGUI accountInitialText;
    private TextMeshProUGUI accountButtonLabel;
    private Button accountButton;
    private Sprite accountRoundedSprite;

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

    // Set by AuthScreen after a successful Log In / Register: the menu goes straight into the game
    // behind the loading screen instead of waiting for the player to press Continue.
    public static bool EnterGameAfterLogin;


    private System.Collections.IEnumerator Start()
    {
        if (LauncherLogin.Pending)
        {
            yield return LauncherLogin.Exchange();
            if (!AuthSession.IsLoggedIn)
            {
                AuthScreen.OpenRegisterNext = false;
                SceneManager.LoadScene(LoginSceneName);
                yield break;
            }
        }
        if (AuthSession.IsLoggedIn)
        {
            int epoch = GameSession.Epoch;
            yield return GameSession.Verify(true);
            if (epoch != GameSession.Epoch) yield break;
        }
        InitializeMenu();

        if (EnterGameAfterLogin)
        {
            EnterGameAfterLogin = false;
            if (AuthSession.IsLoggedIn) StartCoroutine(EnterGameAfterLoginRoutine());
            else LoadingScreen.Hide();
        }
    }

    /// <summary>
    /// Vừa đăng nhập xong: vào thẳng game. Tài khoản đã có world (hoặc không hỏi được server) thì như Continue;
    /// tài khoản mới chưa có world thì tạo world đầu tiên. Lỗi thì ẩn màn tải và để người chơi ở menu.
    /// </summary>
    private System.Collections.IEnumerator EnterGameAfterLoginRoutine()
    {
        LoadingScreen.Show("Syncing your island...");
        SaveSync.CloudSaveState state = SaveSync.CloudSaveState.Unknown;
        yield return SaveSync.CheckCloudSave(s => state = s);
        if (this == null) yield break;

        if (state == SaveSync.CloudSaveState.Missing)
        {
            CancelSaveCheck();
            saveState = state;
            yield return CreateNewGame();
            yield break;
        }
        OnPlay();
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

    /// <summary>
    /// Ensures the Main Menu background covers 100% of any viewport aspect ratio (4:3, 16:10, 16:9, 21:9...)
    /// without letterboxing, stretching distortion, or exposing the default camera skybox.
    /// </summary>
    private void EnsureFullscreenBackground()
    {
        Canvas canvas = null;
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            canvas = root.GetComponentInChildren<Canvas>(true);
            if (canvas != null) break;
        }
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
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
        if (saveState == SaveSync.CloudSaveState.Unknown && AuthSession.IsLoggedIn)
        {
            if (accountText != null) accountText.text = "Cloud save unavailable. Continue to retry.";
        }
        if (SaveSync.NeedsReview(AuthSession.PlayerId) && accountText != null)
            accountText.text = AuthSession.Username + " · Unsynced save kept for review";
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
        if (LauncherLogin.Pending) return;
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
        StartCoroutine(SaveSync.PullBeforePlay(() => LoadingScreen.LoadScene(gameSceneName), () =>
        {
            LoadingScreen.Hide();
            startingGame = false;
            string reviewNotice = "Unsynced progress was kept for review. No local save was uploaded. Check your cloud save and try again.";
            string reviewFolder = SaveSync.GetLatestReviewFolder(AuthSession.PlayerId);
            if (!string.IsNullOrEmpty(reviewFolder))
                reviewNotice += $"\n\nSaved backup folder:\n{reviewFolder}";
            GameDialogUI.ShowNotice(SaveSync.NeedsReview(AuthSession.PlayerId)
                ? reviewNotice
                : "Could not load your cloud save. Check your connection and try again.");
            RefreshPlayButtons(true);
        }));
    }

    public void OnNewGame()
    {
        if (LauncherLogin.Pending) return;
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
        if (saveState != SaveSync.CloudSaveState.Missing)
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

    // Đang hỏi server trước khi mở hướng dẫn (chặn bấm nhiều lần)
    private bool tutorialOpening;

    /// <summary>
    /// Mở trang hướng dẫn theo thứ tự:
    /// 1. onlineTutorialUrl đặt trong Inspector (nếu có);
    /// 2. trang /huong-dan/ trên website của server game đang dùng (ApiClient.BaseUrl), nếu server trả lời /health;
    /// 3. bản HTML offline đi kèm game trong StreamingAssets/Tutorial (khi mất mạng hoặc server tắt).
    /// Bản offline khi build được chép vào [Tên game]_Data/StreamingAssets, nên đường dẫn tính theo chỗ
    /// người chơi giải nén game, không phụ thuộc máy build.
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

        if (tutorialOpening) return;
        StartCoroutine(OpenTutorialRoutine());
    }

    private System.Collections.IEnumerator OpenTutorialRoutine()
    {
        tutorialOpening = true;
        // Link server (Cloudflare tunnel) đổi mỗi lần bật server nên luôn đọc lúc bấm nút
        string server = ApiClient.BaseUrl != null ? ApiClient.BaseUrl.Trim().TrimEnd('/') : string.Empty;
        if (string.IsNullOrEmpty(server))
        {
            tutorialOpening = false;
            OpenOfflineTutorial();
            yield break;
        }
        bool online = false;
        using (var request = UnityEngine.Networking.UnityWebRequest.Get(server + "/health"))
        {
            request.timeout = ApiClient.TimeoutSeconds;
            yield return request.SendWebRequest();
            online = request.result == UnityEngine.Networking.UnityWebRequest.Result.Success;
        }
        tutorialOpening = false;

        if (online)
        {
            Application.OpenURL(ApiClient.WebUrl + TutorialSection);
            yield break;
        }

        OpenOfflineTutorial();
    }

    private static void OpenOfflineTutorial()
    {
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
            if (startingGame) return;
            startingGame = true;
            LoadingScreen.Show("Signing out...");
            StartCoroutine(SaveSync.Logout(confirmed =>
            {
                LoadingScreen.Hide();
                startingGame = false;
                sessionRejected = false;
                RefreshAccountBar();
                RefreshPlayButtons(recheck: false);
                if (!confirmed) GameDialogUI.ShowNotice("Signed out locally. Server sign-out could not be confirmed.");
            }, message =>
            {
                LoadingScreen.Hide();
                startingGame = false;
                GameDialogUI.ShowNotice(message);
            }));
            return;
        }

        startNewGameAfterLogin = false;
        AuthScreen.OpenRegisterNext = false;
        SceneManager.LoadScene(LoginSceneName);
    }

    private void OnDestroy()
    {
        DestroyAccountBar();
    }

    private void DestroyAccountBar()
    {
        if (accountPanel != null) Destroy(accountPanel);
        accountPanel = null;
        accountText = null;
        accountButton = null;
        if (accountRoundedSprite != null)
        {
            Destroy(accountRoundedSprite.texture);
            Destroy(accountRoundedSprite);
            accountRoundedSprite = null;
        }
    }

    /// <summary>
    /// Thẻ tài khoản góc trên bên phải: nền kem bo tròn, viền gỗ và bóng đổ như bảng Login,
    /// ô tròn chữ cái đầu của tên, dòng trạng thái nhỏ, tên người chơi và nút bo tròn Log In / Log Out.
    /// </summary>
    private void BuildAccountBar()
    {
        if (accountPanel != null) return;

        // Ưu tiên tìm Canvas thuộc Scene MainMenu để tránh gán nhầm vào Canvas DontDestroyOnLoad (GameDialogUI)
        Canvas canvas = null;
        var rootObjects = gameObject.scene.GetRootGameObjects();
        foreach (var root in rootObjects)
        {
            canvas = root.GetComponentInChildren<Canvas>(true);
            if (canvas != null) break;
        }
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();

        if (canvas == null)
        {
            Debug.LogWarning("MainMenuController: không có Canvas, không hiện được thẻ tài khoản.");
            return;
        }

        accountRoundedSprite = CreateRoundedSprite(16);

        // Khung gỗ ngoài (nâu đậm) + mặt gỗ sáng bên trong, giống tấm biển của các nút menu
        accountPanel = new GameObject("AccountCard", typeof(RectTransform), typeof(Image));
        accountPanel.transform.SetParent(canvas.transform, false);
        var frameImage = accountPanel.GetComponent<Image>();
        frameImage.sprite = accountRoundedSprite;
        frameImage.type = Image.Type.Sliced;
        frameImage.pixelsPerUnitMultiplier = 0.7f;
        frameImage.color = WoodFrameColor;
        var shadow = accountPanel.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.15f, 0.09f, 0.03f, 0.45f);
        shadow.effectDistance = new Vector2(0f, -6f);
        PlaceTopRight((RectTransform)accountPanel.transform, new Vector2(-28f, -24f), new Vector2(500f, 108f));

        var plank = CreateAccountImage("Plank", accountPanel.transform, PlankColor);
        plank.pixelsPerUnitMultiplier = 0.8f;
        var plankRect = plank.rectTransform;
        StretchRect(plankRect);
        plankRect.offsetMin = new Vector2(6f, 6f);
        plankRect.offsetMax = new Vector2(-6f, -6f);
        var plankEdge = plank.gameObject.AddComponent<Outline>();
        plankEdge.effectColor = PlankEdgeColor;
        plankEdge.effectDistance = new Vector2(2f, -2f);

        // Ô tròn chữ cái đầu: viền xanh, lòng xanh nhạt
        var avatarRing = CreateAccountImage("AvatarRing", plank.transform, ButtonGreen);
        avatarRing.pixelsPerUnitMultiplier = 0.5f;
        PlaceLeftMiddle(avatarRing.rectTransform, 14f, new Vector2(68f, 68f));
        var avatar = CreateAccountImage("Avatar", avatarRing.transform, AvatarColor);
        avatar.pixelsPerUnitMultiplier = 0.5f;
        StretchRect(avatar.rectTransform);
        avatar.rectTransform.offsetMin = new Vector2(4f, 4f);
        avatar.rectTransform.offsetMax = new Vector2(-4f, -4f);
        accountInitialText = CreateAccountText("Initial", avatar.transform, 30f, ButtonGreenDark, true, TextAlignmentOptions.Center);
        StretchRect(accountInitialText.rectTransform);

        // Dòng trạng thái nhỏ phía trên, tên người chơi to phía dưới (mỗi ô đủ cao cho một dòng chữ)
        accountStatusText = CreateAccountText("Status", plank.transform, 17f, MutedColor, false, TextAlignmentOptions.BottomLeft);
        PlaceTextRow(accountStatusText.rectTransform, top: 12f, height: 26f);

        accountText = CreateAccountText("Name", plank.transform, 27f, InkColor, true, TextAlignmentOptions.TopLeft);
        accountText.textWrappingMode = TextWrappingModes.NoWrap;
        accountText.overflowMode = TextOverflowModes.Ellipsis;
        PlaceTextRow(accountText.rectTransform, top: 40f, height: 40f);

        // Nút Log In / Log Out: viên thuốc xanh có viền xanh đậm như nút Log In ở màn Login
        var buttonImage = CreateAccountImage("AccountButton", plank.transform, ButtonGreen);
        buttonImage.pixelsPerUnitMultiplier = 0.42f;
        var buttonRim = buttonImage.gameObject.AddComponent<Outline>();
        buttonRim.effectColor = ButtonGreenDark;
        buttonRim.effectDistance = new Vector2(2f, -2f);
        var buttonShadow = buttonImage.gameObject.AddComponent<Shadow>();
        buttonShadow.effectColor = new Color(0.15f, 0.25f, 0.1f, 0.5f);
        buttonShadow.effectDistance = new Vector2(0f, -4f);
        var buttonRect = buttonImage.rectTransform;
        buttonRect.anchorMin = new Vector2(1f, 0.5f);
        buttonRect.anchorMax = new Vector2(1f, 0.5f);
        buttonRect.pivot = new Vector2(1f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(-16f, 0f);
        buttonRect.sizeDelta = new Vector2(150f, 56f);

        accountButton = buttonImage.gameObject.AddComponent<Button>();
        accountButton.targetGraphic = buttonImage;
        ColorBlock colors = accountButton.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
        colors.selectedColor = Color.white;
        colors.colorMultiplier = 1.2f;
        accountButton.colors = colors;
        accountButton.onClick.AddListener(OnAccountButton);

        accountButtonLabel = CreateAccountText("Label", buttonImage.transform, 23f, Color.white, true, TextAlignmentOptions.Center);
        StretchRect(accountButtonLabel.rectTransform);
    }

    /// <summary>Một dòng chữ nằm giữa ô chữ cái (bên trái) và nút (bên phải), tính từ mép trên của mặt gỗ.</summary>
    private static void PlaceTextRow(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(98f, -top - height);
        rect.offsetMax = new Vector2(-180f, -top);
    }

    private Image CreateAccountImage(string name, Transform parent, Color color)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        var image = imageObject.GetComponent<Image>();
        image.sprite = accountRoundedSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        return image;
    }

    private static TextMeshProUGUI CreateAccountText(string name, Transform parent, float size, Color color, bool heading, TextAlignmentOptions alignment)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        var text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        if (heading) text.fontStyle = FontStyles.Bold;
        TMP_FontAsset font = heading ? LumiWorld.Acs.LumiWorldUITheme.Heading : LumiWorld.Acs.LumiWorldUITheme.Body;
        if (font != null) text.font = font;
        return text;
    }

    private static void PlaceTopRight(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void PlaceLeftMiddle(RectTransform rect, float left, Vector2 size)
    {
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(left, 0f);
        rect.sizeDelta = size;
    }

    private static void StretchRect(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>Ô vuông trắng bo góc khử răng cưa, 9-slice (giống AuthScreen), tạo lúc chạy để không cần file ảnh.</summary>
    private static Sprite CreateRoundedSprite(int radius)
    {
        int size = radius * 2 + 2;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "MainMenuAccountRounded",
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
                float dx = Mathf.Max(radius - px, Mathf.Max(0f, px - (size - radius)));
                float dy = Mathf.Max(radius - py, Mathf.Max(0f, py - (size - radius)));
                float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    private void RefreshAccountBar()
    {
        if (accountText == null) return;

        if (AuthSession.IsLoggedIn)
        {
            string name = string.IsNullOrEmpty(AuthSession.DisplayName) ? "Island Keeper" : AuthSession.DisplayName;
            accountStatusText.text = "Signed in as";
            accountStatusText.color = MutedColor;
            accountText.text = name;
            accountInitialText.text = name.Substring(0, 1).ToUpperInvariant();
            accountButtonLabel.text = "Log Out";
        }
        else if (sessionRejected || !string.IsNullOrEmpty(AuthSession.AccessToken))
        {
            accountStatusText.text = "Session expired";
            accountStatusText.color = WarningColor;
            accountText.text = "Please log in again";
            accountInitialText.text = "!";
            accountButtonLabel.text = "Log In";
        }
        else
        {
            accountStatusText.text = "Not logged in";
            accountStatusText.color = MutedColor;
            accountText.text = "Guest";
            accountInitialText.text = "?";
            accountButtonLabel.text = "Log In";
        }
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
