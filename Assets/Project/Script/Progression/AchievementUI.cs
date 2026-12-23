using System.Collections.Generic;
using System.Globalization;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Redesigned Achievements & Island Milestones modal (Warm Stone Vector v2).
/// - 100% resolution-independent RoundedCapsuleGraphic surfaces (zero 9-slice stretching/blur)
/// - Philosopher Bold display headers + Nunito SemiBold/ExtraBold body typography
/// - Island Chapter Switcher (Starter / Wet with live active state & ready badges + Ember Dune locked teaser)
/// - Claim All button + Chapter Completion Progress bar (e.g., 4 / 11 Completed)
/// - Unified single-region layout: 4 Island Milestones journey strip (A-01..A-04) + 2-column auto-sorted Achievements grid (A-05..A-11)
/// - Icon reward chips (Coins, Harmony H-01, Gem, Bonus) and dimmed bottom-sorted Claimed items
/// </summary>
[DisallowMultipleComponent]
public class AchievementUI : MonoBehaviour
{
    public static AchievementUI Instance { get; private set; }

    private const float ModalWidth = 1120f;
    private const float ModalHeight = 684f;
    private const float InnerPadX = 26f;
    private const float InnerWidth = ModalWidth - InnerPadX * 2f; // 1068

    private static readonly Color ColWindow = new Color(0.922f, 0.902f, 0.871f, 1f);        // #EBE6DE
    private static readonly Color ColWell = new Color(0.886f, 0.863f, 0.824f, 1f);          // #E2DCD2
    private static readonly Color ColSurface = new Color(0.980f, 0.973f, 0.957f, 1f);       // #FAF8F4
    private static readonly Color ColReadyBg = new Color(0.953f, 0.976f, 0.937f, 1f);       // #F3F9EF
    private static readonly Color ColClaimedBg = new Color(0.902f, 0.882f, 0.847f, 1f);     // #E6E1D8
    private static readonly Color ColClaimedPill = new Color(0.867f, 0.843f, 0.800f, 1f);   // #DDD7CC
    private static readonly Color ColChipBg = new Color(0.922f, 0.902f, 0.867f, 1f);        // #EBE6DD
    private static readonly Color ColReadyChipBg = new Color(0.890f, 0.933f, 0.867f, 1f);   // #E3EEDD
    private static readonly Color ColChipDimBg = new Color(0.867f, 0.843f, 0.800f, 1f);     // #DDD7CC
    private static readonly Color ColBonusChipBg = new Color(0.910f, 0.953f, 0.890f, 1f);   // #E8F3E3
    private static readonly Color ColScrollTrack = new Color(0.835f, 0.808f, 0.765f, 1f);   // #D5CEC3
    private static readonly Color ColScrollHandle = new Color(0.659f, 0.620f, 0.569f, 1f);  // #A89E91
    private static readonly Color ColEdge = new Color(0.839f, 0.812f, 0.773f, 1f);          // #D6CFC5
    private static readonly Color ColText = new Color(0.208f, 0.161f, 0.122f, 1f);          // #35291F
    private static readonly Color ColMuted = new Color(0.459f, 0.420f, 0.376f, 1f);         // #756B60
    private static readonly Color ColDimText = new Color(0.541f, 0.502f, 0.459f, 1f);       // #8A8075
    private static readonly Color ColDimSub = new Color(0.604f, 0.565f, 0.522f, 1f);        // #9A9085
    private static readonly Color ColSage = new Color(0.333f, 0.545f, 0.243f, 1f);          // #558B3E
    private static readonly Color ColSageBorder = new Color(0.275f, 0.459f, 0.196f, 1f);    // #467532
    private static readonly Color ColSageInk = new Color(0.282f, 0.482f, 0.204f, 1f);       // #487B34
    private static readonly Color ColClaimedInk = new Color(0.431f, 0.522f, 0.396f, 1f);    // #6E8565
    private static readonly Color ColDarkPill = new Color(0.231f, 0.220f, 0.204f, 1f);      // #3B3834
    private static readonly Color ColCoral = new Color(0.788f, 0.337f, 0.271f, 1f);         // #C95645
    private static readonly Color ColGold = new Color(0.886f, 0.635f, 0.231f, 1f);          // #E2A23B
    private static readonly Color ColGemInk = new Color(0.180f, 0.455f, 0.569f, 1f);        // #2E7491
    private static readonly Color ColLockedInk = new Color(0.553f, 0.514f, 0.471f, 1f);     // #8D8378

    private enum AchievementCategory
    {
        All = 0,
        Building = 1,
        Creatures = 2,
        Collection = 3
    }

    private sealed class ChapterTabDef
    {
        public string IslandId;
        public string Label;
        public string DisplayName;
        public string GlyphId;
        public bool IsUnlocked;
        public float Width;
    }

    private static readonly ChapterTabDef[] Chapters =
    {
        new ChapterTabDef { IslandId = "starter",  Label = "Starter",    DisplayName = "Starter Island", GlyphId = "I-01", IsUnlocked = true, Width = 104f },
        new ChapterTabDef { IslandId = "wet",      Label = "Wet",        DisplayName = "Wet Island",     GlyphId = "I-02", IsUnlocked = true, Width = 86f },
        new ChapterTabDef { IslandId = "desert",   Label = "Ember Dune", DisplayName = "Ember Dune",     GlyphId = "I-03", IsUnlocked = true, Width = 122f },
        new ChapterTabDef { IslandId = "frost",    Label = "Frostveil",  DisplayName = "Frostveil",      GlyphId = "I-04", IsUnlocked = true, Width = 108f },
        new ChapterTabDef { IslandId = "solumbra", Label = "Solumbra",   DisplayName = "Solumbra",       GlyphId = "I-05", IsUnlocked = true, Width = 116f }
    };

    private sealed class ChapterTabView
    {
        public Button Button;
        public RoundedCapsuleGraphic ActiveBg;
        public Image Icon;
        public TextMeshProUGUI Label;
        public GameObject ReadyBadgeGo;
        public RoundedCapsuleGraphic ReadyBadgeBg;
        public TextMeshProUGUI ReadyBadgeText;
    }

    private sealed class CategoryTabView
    {
        public Button Button;
        public RoundedCapsuleGraphic Bg;
        public TextMeshProUGUI Label;
    }

    private sealed class AchievementEntry
    {
        public string Key;
        public bool IsMilestone;
        public int MilestoneIndex;
        public int OrderIndex;
        public string Id;
        public string BadgeId;
        public AchievementCategory Category;
        public string CategoryLabel;
        public string Title;
        public string Description;
        public int Current;
        public int Target;
        public float ProgressFraction;
        public int RewardCoins;
        public int RewardHarmony;
        public int RewardGems;
        public string RewardBonus;
        public bool IsCompleted;
        public bool IsClaimed;

        public bool CanClaim => IsCompleted && !IsClaimed;
    }

    private Canvas _canvas;
    private GameObject _backdropGo;
    private RectTransform _windowRect;

    // Header
    private readonly ChapterTabView[] _chapterTabs = new ChapterTabView[Chapters.Length];
    private Button _claimAllBtn;
    private RoundedCapsuleGraphic _claimAllBg;
    private TextMeshProUGUI _claimAllLabel;
    private TextMeshProUGUI _harmonyChipText;

    // Progress & Filter Strip
    private TextMeshProUGUI _chapterProgressTitle;
    private TextMeshProUGUI _chapterProgressSummary;
    private RectTransform _chapterProgressFillRect;
    private RoundedCapsuleGraphic _chapterProgressFillGraphic;
    private readonly CategoryTabView[] _categoryTabs = new CategoryTabView[4];

    // Section 1: Island Milestones Strip
    private RectTransform _milestonesHeaderRect;
    private TextMeshProUGUI _milestonesHeaderLeft;
    private TextMeshProUGUI _milestonesHeaderRight;
    private RectTransform _milestonesWellRect;
    private RectTransform _milestonesRowContent;

    // Section 2: Achievements 2-Column Scroll Grid
    private RectTransform _achievementsHeaderRect;
    private TextMeshProUGUI _achievementsHeaderLeft;
    private RectTransform _achievementsWellRect;
    private RectTransform _achievementsGridContent;
    private ScrollRect _achievementsScroll;
    private TextMeshProUGUI _emptyGridLabel;

    // Floating celebratory toast banner
    private RectTransform _toastRect;
    private CanvasGroup _toastGroup;
    private RoundedCapsuleGraphic _toastBg;
    private TextMeshProUGUI _toastText;
    private float _toastTimer;

    private AchievementCategory _activeCategory = AchievementCategory.All;
    private string _islandChapter = "starter";
    private readonly List<AchievementEntry> _chapterEntries = new List<AchievementEntry>();
    private readonly List<AchievementEntry> _filteredMilestones = new List<AchievementEntry>();
    private readonly List<AchievementEntry> _filteredAchievements = new List<AchievementEntry>();

    private bool _suppressDataEvents;
    private AchievementManager _subscribedMgr;
    private float _lastAppliedScale = -1f;
    private Vector2 _lastScreenSize;

    public bool IsOpen => _backdropGo != null && _backdropGo.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        HideLegacyHudButton();
        BuildModalIfNeeded();
        if (_backdropGo != null)
            _backdropGo.SetActive(false);
    }

    private void OnEnable()
    {
        EnsureSubscribed();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void EnsureSubscribed()
    {
        AchievementManager current = AchievementManager.Instance;
        if (current == null || current == _subscribedMgr)
            return;

        Unsubscribe();
        _subscribedMgr = current;
        _subscribedMgr.OnMilestonesChanged += HandleDataChanged;
        _subscribedMgr.OnAchievementsUpdated += HandleDataChanged;
        _subscribedMgr.OnHarmonyChanged += HandleHarmonyChanged;
    }

    private void Unsubscribe()
    {
        if (_subscribedMgr == null)
            return;

        _subscribedMgr.OnMilestonesChanged -= HandleDataChanged;
        _subscribedMgr.OnAchievementsUpdated -= HandleDataChanged;
        _subscribedMgr.OnHarmonyChanged -= HandleHarmonyChanged;
        _subscribedMgr = null;
    }

    private void OnDestroy()
    {
        EconomyHUD.UnregisterWindow(_backdropGo);
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        Vector2 curScreen = new Vector2(Screen.width, Screen.height);
        if (curScreen != _lastScreenSize)
        {
            _lastScreenSize = curScreen;
            ApplyScale();
        }

        if (_toastGroup != null)
        {
            if (_toastTimer > 0f)
            {
                _toastTimer = Mathf.Max(0f, _toastTimer - Time.unscaledDeltaTime);
                float targetAlpha = _toastTimer > 0.35f ? 1f : (_toastTimer / 0.35f);
                _toastGroup.alpha = Mathf.MoveTowards(_toastGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 8f);
            }
            else if (_toastGroup.alpha > 0.001f)
            {
                _toastGroup.alpha = 0f;
            }
        }
    }

    private void HideLegacyHudButton()
    {
        Transform local = transform.Find("AchievementHUDButton");
        if (local != null) local.gameObject.SetActive(false);

        GameObject global = GameObject.Find("AchievementHUDButton");
        if (global != null) global.SetActive(false);
    }

    public void ToggleWindow()
    {
        if (IsOpen) CloseWindow();
        else OpenWindow();
    }

    public void OpenWindow()
    {
        BuildModalIfNeeded();
        HideLegacyHudButton();
        if (_backdropGo != null)
        {
            _backdropGo.SetActive(true);
            EconomyHUD.RegisterWindow(_backdropGo, CloseWindow);
            EconomyHUD.BringWindowToFront(_backdropGo);
        }

        _lastScreenSize = new Vector2(Screen.width, Screen.height);
        ApplyScale();
        HideToastImmediate();
        EnsureSubscribed();

        if (AchievementManager.Instance != null)
            AchievementManager.Instance.EvaluateMilestones();

        RefreshData();
    }

    public void CloseWindow()
    {
        if (IsOpen) EconomyHUD.MarkWindowClosed();
        if (_backdropGo != null)
            _backdropGo.SetActive(false);
    }

    public void RefreshData()
    {
        if (!IsOpen)
            return;

        RebuildEntries();
        ApplyCategoryFilter(resetScroll: true);
    }

    private void HandleDataChanged()
    {
        if (!IsOpen || _suppressDataEvents)
            return;

        RebuildEntries();
        ApplyCategoryFilter(resetScroll: false);
    }

    private void HandleHarmonyChanged(int _, int __)
    {
        if (IsOpen)
            UpdateHeaderAndProgress();
    }

    private void ApplyScale()
    {
        if (_canvas == null || _windowRect == null)
            return;

        RectTransform canvasRt = _canvas.GetComponent<RectTransform>();
        float fit = LumiWorldUITheme.ComputeResponsiveModalScale(canvasRt, ModalWidth, ModalHeight, marginX: 48f, marginY: 64f);
        if (!Mathf.Approximately(fit, _lastAppliedScale))
        {
            _lastAppliedScale = fit;
            _windowRect.localScale = new Vector3(fit, fit, 1f);
        }
    }

    // =========================================================
    // MODAL CONSTRUCTION (100% VECTOR ROUNDEDCAPSULEGRAPHIC)
    // =========================================================

    private void BuildModalIfNeeded()
    {
        if (_backdropGo != null)
            return;

        _canvas = GetComponentInParent<Canvas>();
        if (_canvas == null)
        {
            GameObject canvasGo = new GameObject("AchievementUICanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 120;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        }

        _backdropGo = new GameObject("AchievementBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        _backdropGo.transform.SetParent(_canvas.transform, false);
        _backdropGo.transform.SetAsLastSibling();
        LumiWorldUITheme.Stretch(_backdropGo.GetComponent<RectTransform>());
        _backdropGo.GetComponent<Image>().color = LumiWorldUITheme.Backdrop;
        Button bgBtn = _backdropGo.GetComponent<Button>();
        bgBtn.transition = Selectable.Transition.None;
        bgBtn.onClick.AddListener(() => { });

        // Main Warm Stone Vector Modal Window (1120 x 676)
        RoundedCapsuleGraphic winG = CreateVectorBox(
            _backdropGo.transform, "AchievementWindow",
            ColWindow, ColEdge, radius: 24f, fullCapsule: false, borderWidth: 1.6f,
            shadowAlpha: 0.26f, shadowDepth: 7f, shadowBlur: 14f, raycastTarget: true);
        _windowRect = winG.rectTransform;
        _windowRect.anchorMin = _windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        _windowRect.pivot = new Vector2(0.5f, 0.5f);
        _windowRect.anchoredPosition = Vector2.zero;
        _windowRect.sizeDelta = new Vector2(ModalWidth, ModalHeight);

        BuildHeader();
        BuildProgressAndCategoryStrip();
        BuildMilestonesSection();
        BuildAchievementsSection();
        BuildToastBanner();
    }

    private void BuildHeader()
    {
        // 1. Editorial Title in Philosopher Bold (NO dark disabled pill!)
        TextMeshProUGUI title = CreateText(
            _windowRect, "Title", "Achievements", 27f, ColText,
            LumiWorldUITheme.Display, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(title.rectTransform, InnerPadX, 13f, 190f, 40f);

        // 2. Island Chapter Segmented Switcher (Starter | Wet | Ember Dune | Frostveil | Solumbra)
        const float swW = 560f;
        const float swH = 38f;
        RoundedCapsuleGraphic swTrack = CreateVectorBox(
            _windowRect, "ChapterSwitcher",
            ColWell, ColEdge, radius: 19f, fullCapsule: true, borderWidth: 1.2f,
            shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(swTrack.rectTransform, 204f, 15f, swW, swH);

        float cursorX = 4f;
        for (int i = 0; i < Chapters.Length; i++)
        {
            ChapterTabDef def = Chapters[i];
            int idx = i;

            if (!def.IsUnlocked)
            {
                // Subtle hairline separator before locked teaser slot
                GameObject div = new GameObject("LockedDivider", typeof(RectTransform), typeof(Image));
                div.transform.SetParent(swTrack.transform, false);
                LumiWorldUITheme.PlaceTopLeft((RectTransform)div.transform, cursorX + 2f, 10f, 1.2f, 18f);
                Image divImg = div.GetComponent<Image>();
                divImg.color = ColEdge;
                divImg.raycastTarget = false;
                cursorX += 8f;
            }

            GameObject tabGo = new GameObject("Chapter_" + def.IslandId, typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform tabRt = (RectTransform)tabGo.transform;
            tabRt.SetParent(swTrack.transform, false);
            LumiWorldUITheme.PlaceTopLeft(tabRt, cursorX, 3f, def.Width, 32f);
            Image hit = tabGo.GetComponent<Image>();
            hit.color = Color.clear;

            RoundedCapsuleGraphic activeBg = CreateVectorBox(
                tabRt, "ActiveBg",
                ColDarkPill, Color.clear, radius: 16f, fullCapsule: true, borderWidth: 0f,
                shadowAlpha: 0.16f, shadowDepth: 1.5f, shadowBlur: 3f, raycastTarget: false);
            LumiWorldUITheme.Stretch(activeBg.rectTransform);
            activeBg.gameObject.SetActive(false);

            Sprite glyphSp = LumiWorldUITheme.Glyph(def.GlyphId) ?? LumiWorldUITheme.Art(def.GlyphId);
            Image iconImg = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            iconImg.transform.SetParent(tabRt, false);
            LumiWorldUITheme.PlaceTopLeft(iconImg.rectTransform, 10f, 7f, 18f, 18f);
            iconImg.sprite = glyphSp;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.enabled = glyphSp != null;

            TextMeshProUGUI lbl = CreateText(
                tabRt, "Label", def.Label, 12.5f, def.IsUnlocked ? ColText : ColLockedInk,
                LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
            float labelW = def.IsUnlocked ? def.Width - 56f : def.Width - 52f;
            LumiWorldUITheme.PlaceTopLeft(lbl.rectTransform, 32f, 0f, labelW, 32f);

            GameObject badgeGo = null;
            RoundedCapsuleGraphic badgeBg = null;
            TextMeshProUGUI badgeTxt = null;

            if (def.IsUnlocked)
            {
                badgeBg = CreateVectorBox(
                    tabRt, "ReadyDot",
                    ColCoral, Color.clear, radius: 9.5f, fullCapsule: true, borderWidth: 0f,
                    shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
                badgeGo = badgeBg.gameObject;
                LumiWorldUITheme.PlaceTopRight(badgeBg.rectTransform, 7f, 6.5f, 19f, 19f);

                badgeTxt = CreateText(badgeBg.transform, "Count", "0", 10.5f, Color.white, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
                LumiWorldUITheme.Stretch(badgeTxt.rectTransform);
                badgeGo.SetActive(false);
            }
            else
            {
                Sprite lockSp = LumiWorldUITheme.Glyph("Lock");
                if (lockSp != null)
                {
                    Image lockImg = new GameObject("LockIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    lockImg.transform.SetParent(tabRt, false);
                    LumiWorldUITheme.PlaceTopRight(lockImg.rectTransform, 10f, 9f, 13f, 13f);
                    lockImg.sprite = lockSp;
                    lockImg.color = ColLockedInk;
                    lockImg.preserveAspect = true;
                    lockImg.raycastTarget = false;
                }
            }

            Button btn = tabGo.GetComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => OnChapterClicked(idx));

            _chapterTabs[i] = new ChapterTabView
            {
                Button = btn,
                ActiveBg = activeBg,
                Icon = iconImg,
                Label = lbl,
                ReadyBadgeGo = badgeGo,
                ReadyBadgeBg = badgeBg,
                ReadyBadgeText = badgeTxt
            };

            cursorX += def.Width + 4f;
        }

        // 3. Right Header Controls: Close X, Harmony Chip, Claim All (N)
        RoundedCapsuleGraphic closeBg = CreateVectorBox(
            _windowRect, "CloseBtn",
            ColSurface, ColEdge, radius: 18f, fullCapsule: true, borderWidth: 1.3f,
            shadowAlpha: 0.10f, shadowDepth: 2f, shadowBlur: 4f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopRight(closeBg.rectTransform, InnerPadX, 16f, 36f, 36f);

        Button closeBtn = closeBg.gameObject.AddComponent<Button>();
        closeBtn.targetGraphic = closeBg;
        ConfigureSoftHoverTint(closeBtn);
        closeBtn.onClick.AddListener(() =>
        {
            GameAudioManager.Instance?.PlayClick();
            CloseWindow();
        });

        Sprite closeSp = LumiWorldUITheme.Glyph("Close");
        if (closeSp != null)
        {
            Image xImg = new GameObject("XIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            xImg.transform.SetParent(closeBg.transform, false);
            LumiWorldUITheme.Stretch(xImg.rectTransform, 10f);
            xImg.sprite = closeSp;
            xImg.color = ColMuted;
            xImg.preserveAspect = true;
            xImg.raycastTarget = false;
        }
        else
        {
            TextMeshProUGUI xTxt = CreateText(closeBg.transform, "X", "×", 18f, ColMuted, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(xTxt.rectTransform);
        }

        // Harmony Counter Pill (Warm Ivory + H-01 leaves + Philosopher Bold)
        RoundedCapsuleGraphic harmPill = CreateVectorBox(
            _windowRect, "HarmonyPill",
            ColSurface, ColEdge, radius: 18f, fullCapsule: true, borderWidth: 1.3f,
            shadowAlpha: 0.10f, shadowDepth: 2f, shadowBlur: 4f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopRight(harmPill.rectTransform, InnerPadX + 46f, 16f, 96f, 36f);

        Sprite harmSp = ResolveHarmonySprite();
        if (harmSp != null)
        {
            Image hIcon = new GameObject("HarmonyIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            hIcon.transform.SetParent(harmPill.transform, false);
            LumiWorldUITheme.PlaceTopLeft(hIcon.rectTransform, 11f, 7f, 22f, 22f);
            hIcon.sprite = harmSp;
            hIcon.preserveAspect = true;
            hIcon.raycastTarget = false;
        }

        _harmonyChipText = CreateText(
            harmPill.transform, "HarmonyVal", "0", 16.5f, ColText,
            LumiWorldUITheme.Display, TextAlignmentOptions.MidlineRight);
        RectTransform hTxtRt = _harmonyChipText.rectTransform;
        hTxtRt.anchorMin = Vector2.zero;
        hTxtRt.anchorMax = Vector2.one;
        hTxtRt.offsetMin = new Vector2(36f, 0f);
        hTxtRt.offsetMax = new Vector2(-13f, 0f);

        // Claim All (N) Botanical Green Pill Button
        _claimAllBg = CreateVectorBox(
            _windowRect, "ClaimAllBtn",
            ColSage, ColSageBorder, radius: 18f, fullCapsule: true, borderWidth: 1.2f,
            shadowAlpha: 0.18f, shadowDepth: 2.5f, shadowBlur: 5f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopRight(_claimAllBg.rectTransform, InnerPadX + 152f, 16f, 144f, 36f);

        _claimAllBtn = _claimAllBg.gameObject.AddComponent<Button>();
        _claimAllBtn.targetGraphic = _claimAllBg;
        ConfigureGreenHoverTint(_claimAllBtn);
        _claimAllBtn.onClick.AddListener(ExecuteClaimAll);

        _claimAllLabel = CreateText(_claimAllBg.transform, "Label", "Claim All", 13f, Color.white, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(_claimAllLabel.rectTransform, 6f);
        _claimAllBg.gameObject.SetActive(false);
    }

    private void BuildProgressAndCategoryStrip()
    {
        const float stripY = 62f;

        // Left: Chapter Progress Card (518 x 42)
        RoundedCapsuleGraphic progCard = CreateVectorBox(
            _windowRect, "ChapterProgressCard",
            ColSurface, ColEdge, radius: 14f, fullCapsule: false, borderWidth: 1.2f,
            shadowAlpha: 0.08f, shadowDepth: 2f, shadowBlur: 4f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(progCard.rectTransform, InnerPadX, stripY, 518f, 42f);

        _chapterProgressTitle = CreateText(
            progCard.transform, "ProgTitle", "Starter Island Progress", 12.5f, ColText,
            LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(_chapterProgressTitle.rectTransform, 15f, 4f, 200f, 18f);

        _chapterProgressSummary = CreateText(
            progCard.transform, "ProgSummary", "0 / 11 Completed", 11.5f, ColSage,
            LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopRight(_chapterProgressSummary.rectTransform, 15f, 4f, 280f, 18f);

        RoundedCapsuleGraphic barTrack = CreateVectorBox(
            progCard.transform, "ProgTrack",
            ColWell, Color.clear, radius: 4.5f, fullCapsule: true, borderWidth: 0f,
            shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
        LumiWorldUITheme.PlaceTopLeft(barTrack.rectTransform, 15f, 26f, 488f, 9f);

        _chapterProgressFillGraphic = CreateVectorBox(
            barTrack.transform, "ProgFill",
            ColSage, Color.clear, radius: 4.5f, fullCapsule: true, borderWidth: 0f,
            shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
        _chapterProgressFillRect = _chapterProgressFillGraphic.rectTransform;
        _chapterProgressFillRect.anchorMin = new Vector2(0f, 0f);
        _chapterProgressFillRect.anchorMax = new Vector2(0f, 1f);
        _chapterProgressFillRect.offsetMin = Vector2.zero;
        _chapterProgressFillRect.offsetMax = Vector2.zero;

        // Right: 4 Clean Vector Category Filter Pills
        string[] labels = { "All", "Building", "Creatures", "Collection" };
        float[] widths = { 96f, 102f, 108f, 110f };
        const float tabGap = 7f;
        float totalW = 0f;
        for (int i = 0; i < widths.Length; i++)
            totalW += widths[i] + (i > 0 ? tabGap : 0f);

        float x = ModalWidth - InnerPadX - totalW;
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            RoundedCapsuleGraphic bg = CreateVectorBox(
                _windowRect, "CatTab_" + labels[i],
                ColSurface, ColEdge, radius: 18f, fullCapsule: true, borderWidth: 1.2f,
                shadowAlpha: 0.08f, shadowDepth: 1.5f, shadowBlur: 3f, raycastTarget: true);
            LumiWorldUITheme.PlaceTopLeft(bg.rectTransform, x, stripY + 4f, widths[i], 36f);

            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            ConfigureSoftHoverTint(btn);
            btn.onClick.AddListener(() => SelectCategory((AchievementCategory)idx));

            TextMeshProUGUI lbl = CreateText(bg.transform, "Label", labels[i], 12.5f, ColMuted, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(lbl.rectTransform, 4f);

            _categoryTabs[i] = new CategoryTabView { Button = btn, Bg = bg, Label = lbl };
            x += widths[i] + tabGap;
        }
    }

    private void BuildMilestonesSection()
    {
        // Header row (y = 114)
        GameObject hdrGo = new GameObject("MilestonesHeader", typeof(RectTransform));
        _milestonesHeaderRect = (RectTransform)hdrGo.transform;
        _milestonesHeaderRect.SetParent(_windowRect, false);
        LumiWorldUITheme.PlaceTopLeft(_milestonesHeaderRect, InnerPadX, 114f, InnerWidth, 18f);

        _milestonesHeaderLeft = CreateText(
            _milestonesHeaderRect, "Left", "ISLAND MILESTONES (4)", 11.5f, ColMuted,
            LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(_milestonesHeaderLeft.rectTransform, 2f, 0f, 300f, 18f);

        _milestonesHeaderRight = CreateText(
            _milestonesHeaderRect, "Right", "Core milestones for Starter Island ecosystem", 11.5f, ColMuted,
            LumiWorldUITheme.Body, TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopRight(_milestonesHeaderRight.rectTransform, 2f, 0f, 400f, 18f);

        // Recessed Warm Well (y = 135, h = 160 -> cards 140px tall)
        RoundedCapsuleGraphic well = CreateVectorBox(
            _windowRect, "MilestonesWell",
            ColWell, ColEdge, radius: 18f, fullCapsule: false, borderWidth: 1.2f,
            shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
        _milestonesWellRect = well.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(_milestonesWellRect, InnerPadX, 135f, InnerWidth, 160f);

        GameObject rowGo = new GameObject("MilestonesRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        _milestonesRowContent = (RectTransform)rowGo.transform;
        _milestonesRowContent.SetParent(_milestonesWellRect, false);
        LumiWorldUITheme.Stretch(_milestonesRowContent);

        HorizontalLayoutGroup hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(12, 12, 10, 10);
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;
    }

    private void BuildAchievementsSection()
    {
        // Header row (y = 305)
        GameObject hdrGo = new GameObject("AchievementsHeader", typeof(RectTransform));
        _achievementsHeaderRect = (RectTransform)hdrGo.transform;
        _achievementsHeaderRect.SetParent(_windowRect, false);
        LumiWorldUITheme.PlaceTopLeft(_achievementsHeaderRect, InnerPadX, 305f, InnerWidth, 18f);

        _achievementsHeaderLeft = CreateText(
            _achievementsHeaderRect, "Left", "ACHIEVEMENTS (7)", 11.5f, ColMuted,
            LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(_achievementsHeaderLeft.rectTransform, 2f, 0f, 300f, 18f);

        TextMeshProUGUI hdrRight = CreateText(
            _achievementsHeaderRect, "Right", "Auto-sorted: Ready first · Claimed dimmed at bottom", 11.5f, ColMuted,
            LumiWorldUITheme.Body, TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopRight(hdrRight.rectTransform, 2f, 0f, 440f, 18f);

        // Recessed Warm Well with 2-Column Scroll Grid (y = 326, h = 338 -> fits 3 full rows cleanly with zero clipping!)
        RoundedCapsuleGraphic well = CreateVectorBox(
            _windowRect, "AchievementsWell",
            ColWell, ColEdge, radius: 18f, fullCapsule: false, borderWidth: 1.2f,
            shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: true);
        _achievementsWellRect = well.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(_achievementsWellRect, InnerPadX, 326f, InnerWidth, 338f);

        GameObject vpGo = new GameObject("ScrollViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        vpGo.transform.SetParent(_achievementsWellRect, false);
        RectTransform vpRt = (RectTransform)vpGo.transform;
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = new Vector2(4f, 4f);
        vpRt.offsetMax = new Vector2(-16f, -4f);
        vpGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);

        GameObject gridGo = new GameObject("GridContent", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        _achievementsGridContent = (RectTransform)gridGo.transform;
        _achievementsGridContent.SetParent(vpRt, false);
        _achievementsGridContent.anchorMin = new Vector2(0f, 1f);
        _achievementsGridContent.anchorMax = new Vector2(1f, 1f);
        _achievementsGridContent.pivot = new Vector2(0.5f, 1f);
        _achievementsGridContent.anchoredPosition = Vector2.zero;
        _achievementsGridContent.sizeDelta = Vector2.zero;

        // 1048px viewport width -> pad 8+8 + 2*510 + gap 12 = 1048 exact; 3 rows = 8 + 96*3 + 10*2 + 8 = 324 <= 330 viewport!
        GridLayoutGroup glg = gridGo.GetComponent<GridLayoutGroup>();
        glg.padding = new RectOffset(8, 8, 8, 8);
        glg.spacing = new Vector2(12f, 10f);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 2;
        glg.cellSize = new Vector2(510f, 96f);
        glg.startCorner = GridLayoutGroup.Corner.UpperLeft;
        glg.startAxis = GridLayoutGroup.Axis.Horizontal;
        glg.childAlignment = TextAnchor.UpperLeft;

        ContentSizeFitter csf = gridGo.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Crisp vector vertical scrollbar on right inner edge
        RoundedCapsuleGraphic sbTrack = CreateVectorBox(
            _achievementsWellRect, "Scrollbar",
            ColScrollTrack, Color.clear, radius: 3f, fullCapsule: true, borderWidth: 0f,
            shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: true);
        RectTransform sbRt = sbTrack.rectTransform;
        sbRt.anchorMin = new Vector2(1f, 0f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(1f, 0.5f);
        sbRt.anchoredPosition = new Vector2(-7f, 0f);
        sbRt.sizeDelta = new Vector2(6f, -24f);

        GameObject slideArea = new GameObject("SlidingArea", typeof(RectTransform));
        slideArea.transform.SetParent(sbRt, false);
        LumiWorldUITheme.Stretch((RectTransform)slideArea.transform);

        RoundedCapsuleGraphic handleBg = CreateVectorBox(
            slideArea.transform, "Handle",
            ColScrollHandle, Color.clear, radius: 3f, fullCapsule: true, borderWidth: 0f,
            shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: true);
        LumiWorldUITheme.Stretch(handleBg.rectTransform);

        Scrollbar scrollbar = sbTrack.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handleBg.rectTransform;
        scrollbar.targetGraphic = handleBg;
        scrollbar.transition = Selectable.Transition.None;

        _achievementsScroll = vpGo.GetComponent<ScrollRect>();
        _achievementsScroll.viewport = vpRt;
        _achievementsScroll.content = _achievementsGridContent;
        _achievementsScroll.verticalScrollbar = scrollbar;
        _achievementsScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        _achievementsScroll.horizontal = false;
        _achievementsScroll.vertical = true;
        _achievementsScroll.movementType = ScrollRect.MovementType.Clamped;
        _achievementsScroll.scrollSensitivity = 32f;

        _emptyGridLabel = CreateText(
            _achievementsWellRect, "EmptyLabel", "No achievements in this category.", 14f, ColMuted,
            LumiWorldUITheme.Body, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(_emptyGridLabel.rectTransform, 24f);
        _emptyGridLabel.gameObject.SetActive(false);
    }

    private void BuildToastBanner()
    {
        _toastBg = CreateVectorBox(
            _windowRect, "ClaimToast",
            ColReadyBg, ColSage, radius: 17f, fullCapsule: true, borderWidth: 1.5f,
            shadowAlpha: 0.22f, shadowDepth: 4f, shadowBlur: 8f, raycastTarget: false);
        _toastRect = _toastBg.rectTransform;
        _toastRect.anchorMin = _toastRect.anchorMax = new Vector2(0.5f, 0f);
        _toastRect.pivot = new Vector2(0.5f, 0f);
        _toastRect.anchoredPosition = new Vector2(0f, 16f);
        _toastRect.sizeDelta = new Vector2(360f, 34f);

        _toastGroup = _toastBg.gameObject.AddComponent<CanvasGroup>();
        _toastGroup.alpha = 0f;
        _toastGroup.interactable = false;
        _toastGroup.blocksRaycasts = false;

        HorizontalLayoutGroup hlg = _toastBg.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(20, 20, 0, 0);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;

        ContentSizeFitter csf = _toastBg.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        _toastText = CreateText(_toastRect, "ToastText", string.Empty, 12.5f, ColSageInk, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
    }

    // =========================================================
    // CHAPTER & CATEGORY INTERACTIONS
    // =========================================================

    private void OnChapterClicked(int index)
    {
        if (index < 0 || index >= Chapters.Length)
            return;

        ChapterTabDef def = Chapters[index];
        GameAudioManager.Instance?.PlayClick();

        if (!def.IsUnlocked)
        {
            ShowToast($"{def.DisplayName} achievements coming soon!", isWarning: true);
            return;
        }

        if (_islandChapter == def.IslandId)
            return;

        _islandChapter = def.IslandId;
        RebuildEntries();
        ApplyCategoryFilter(resetScroll: true);
    }

    private void SelectCategory(AchievementCategory category)
    {
        if (_activeCategory == category)
            return;

        GameAudioManager.Instance?.PlayClick();
        _activeCategory = category;
        ApplyCategoryFilter(resetScroll: true);
    }

    // =========================================================
    // DATA REBUILD & FILTERING
    // =========================================================

    private void RebuildEntries()
    {
        _chapterEntries.Clear();
        AchievementManager mgr = AchievementManager.Instance;
        if (mgr == null)
            return;

        if (mgr.Milestones != null)
        {
            int order = 0;
            for (int i = 0; i < mgr.Milestones.Count; i++)
            {
                IslandMilestone m = mgr.Milestones[i];
                if (m == null || NormalizeIslandId(m.islandId) != _islandChapter) continue;
                AchievementCategory cat = ResolveCategory(m.id);
                float frac = m.isCompleted ? 1f : Mathf.Clamp01(m.currentProgress);
                _chapterEntries.Add(new AchievementEntry
                {
                    Key = "M_" + m.id,
                    IsMilestone = true,
                    MilestoneIndex = m.index,
                    OrderIndex = order++,
                    Id = m.id,
                    BadgeId = ResolveBadgeId(m.id, true, i),
                    Category = cat,
                    CategoryLabel = cat.ToString(),
                    Title = FormatMilestoneTitle(m.title, m.id),
                    Description = string.IsNullOrEmpty(m.shortCondition) ? m.description : m.shortCondition,
                    Current = m.isCompleted ? 100 : Mathf.RoundToInt(frac * 100f),
                    Target = 100,
                    ProgressFraction = frac,
                    RewardCoins = m.rewardCoins,
                    RewardHarmony = m.rewardHarmony,
                    RewardGems = m.rewardGems,
                    RewardBonus = m.rewardBonusInfo,
                    IsCompleted = m.isCompleted,
                    IsClaimed = m.isClaimed
                });
            }
        }

        if (mgr.Achievements != null)
        {
            int order = 0;
            for (int i = 0; i < mgr.Achievements.Count; i++)
            {
                AchievementGoal g = mgr.Achievements[i];
                if (g == null || NormalizeIslandId(g.islandId) != _islandChapter) continue;
                AchievementCategory cat = ResolveCategory(g.id);
                int target = Mathf.Max(1, g.targetCount);
                int cur = Mathf.Clamp(g.currentCount, 0, target);
                _chapterEntries.Add(new AchievementEntry
                {
                    Key = "A_" + g.id,
                    IsMilestone = false,
                    MilestoneIndex = -1,
                    OrderIndex = order++,
                    Id = g.id,
                    BadgeId = ResolveBadgeId(g.id, false, i),
                    Category = cat,
                    CategoryLabel = cat.ToString(),
                    Title = string.IsNullOrEmpty(g.title) ? g.id : g.title,
                    Description = g.description,
                    Current = cur,
                    Target = target,
                    ProgressFraction = Mathf.Clamp01(cur / (float)target),
                    RewardCoins = g.rewardCoins,
                    RewardHarmony = g.harmonyPoints,
                    RewardGems = g.rewardGems,
                    RewardBonus = !string.IsNullOrEmpty(g.rewardBonusLabel)
                        ? g.rewardBonusLabel
                        : (g.rewardEpicOrLegendGacha ? "Epic Gacha" : (g.rewardGachaCard ? "Gacha Card" : string.Empty)),
                    IsCompleted = g.IsCompleted,
                    IsClaimed = g.isClaimed
                });
            }
        }
    }

    private void ApplyCategoryFilter(bool resetScroll)
    {
        _filteredMilestones.Clear();
        _filteredAchievements.Clear();

        for (int i = 0; i < _chapterEntries.Count; i++)
        {
            AchievementEntry e = _chapterEntries[i];
            if (_activeCategory != AchievementCategory.All && e.Category != _activeCategory)
                continue;

            if (e.IsMilestone) _filteredMilestones.Add(e);
            else _filteredAchievements.Add(e);
        }

        // Milestones keep their natural 1 -> 2 -> 3 -> 4 journey story sequence
        _filteredMilestones.Sort((a, b) => a.OrderIndex.CompareTo(b.OrderIndex));

        // Achievements auto-sort: Ready to Claim (0) -> In Progress highest % first (1) -> Claimed dimmed at bottom (2)
        _filteredAchievements.Sort((a, b) =>
        {
            int rankA = a.CanClaim ? 0 : (!a.IsClaimed ? 1 : 2);
            int rankB = b.CanClaim ? 0 : (!b.IsClaimed ? 1 : 2);
            if (rankA != rankB) return rankA.CompareTo(rankB);
            if (rankA == 1)
            {
                int cmpPct = b.ProgressFraction.CompareTo(a.ProgressFraction);
                if (cmpPct != 0) return cmpPct;
            }
            return a.OrderIndex.CompareTo(b.OrderIndex);
        });

        UpdateHeaderAndProgress();
        UpdateCategoryTabVisuals();
        RebuildMilestoneCards();
        RebuildAchievementCards();
        AdjustSectionLayout();

        if (resetScroll && _achievementsScroll != null)
            _achievementsScroll.verticalNormalizedPosition = 1f;
    }

    private void UpdateHeaderAndProgress()
    {
        // 1. Update Island Chapter Switcher active highlight & live ready dots across ALL chapters
        ChapterTabDef activeDef = Chapters[0];
        for (int i = 0; i < Chapters.Length; i++)
        {
            ChapterTabDef def = Chapters[i];
            ChapterTabView view = _chapterTabs[i];
            if (view == null) continue;

            bool isActive = def.IsUnlocked && def.IslandId == _islandChapter;
            if (isActive) activeDef = def;

            if (view.ActiveBg != null)
                view.ActiveBg.gameObject.SetActive(isActive);

            if (def.IsUnlocked)
            {
                view.Label.color = isActive ? Color.white : ColText;
                if (view.Icon != null)
                    view.Icon.color = isActive ? Color.white : ColMuted;

                int chReady = CountClaimableForChapter(def.IslandId);
                if (view.ReadyBadgeGo != null)
                {
                    view.ReadyBadgeGo.SetActive(chReady > 0);
                    if (chReady > 0)
                    {
                        view.ReadyBadgeBg.FillColor = isActive ? ColSage : ColCoral;
                        view.ReadyBadgeText.text = chReady > 9 ? "9+" : chReady.ToString();
                    }
                }
            }
            else
            {
                view.Label.color = ColLockedInk;
                if (view.Icon != null)
                    view.Icon.color = ColLockedInk;
            }
        }

        // 2. Chapter Progress Summary & Claim All button
        int total = _chapterEntries.Count;
        int completed = 0;
        int ready = 0;
        for (int i = 0; i < _chapterEntries.Count; i++)
        {
            if (_chapterEntries[i].IsCompleted || _chapterEntries[i].IsClaimed) completed++;
            if (_chapterEntries[i].CanClaim) ready++;
        }

        if (_chapterProgressTitle != null)
            _chapterProgressTitle.text = $"{activeDef.DisplayName} Progress";

        if (_chapterProgressSummary != null)
        {
            _chapterProgressSummary.text = ready > 0
                ? $"{completed} / {total} Completed  ·  {ready} Ready to Claim"
                : $"{completed} / {total} Completed";
            _chapterProgressSummary.color = ready > 0 ? ColSage : ColMuted;
        }

        if (_chapterProgressFillRect != null)
        {
            float frac = total > 0 ? Mathf.Clamp01(completed / (float)total) : 0f;
            _chapterProgressFillRect.anchorMax = new Vector2(frac, 1f);
            if (_chapterProgressFillGraphic != null)
                _chapterProgressFillGraphic.FillColor = frac >= 0.999f ? ColGold : ColSage;
        }

        if (_claimAllBg != null)
        {
            _claimAllBg.gameObject.SetActive(ready > 0);
            if (ready > 0 && _claimAllLabel != null)
                _claimAllLabel.text = $"Claim All ({ready})";
        }

        // 3. Global Harmony counter
        int totalHarmony = AchievementManager.Instance != null ? AchievementManager.Instance.TotalHarmony : 0;
        if (_harmonyChipText != null)
            _harmonyChipText.text = totalHarmony.ToString("N0", CultureInfo.InvariantCulture);

        // 4. Section headers
        if (_milestonesHeaderLeft != null)
            _milestonesHeaderLeft.text = $"ISLAND MILESTONES ({_filteredMilestones.Count})";
        if (_milestonesHeaderRight != null)
            _milestonesHeaderRight.text = $"Core milestones for {activeDef.DisplayName} ecosystem";
        if (_achievementsHeaderLeft != null)
            _achievementsHeaderLeft.text = $"ACHIEVEMENTS ({_filteredAchievements.Count})";
    }

    private void UpdateCategoryTabVisuals()
    {
        string[] baseLabels = { $"All ({_chapterEntries.Count})", "Building", "Creatures", "Collection" };
        for (int i = 0; i < _categoryTabs.Length; i++)
        {
            CategoryTabView view = _categoryTabs[i];
            if (view == null) continue;
            bool active = i == (int)_activeCategory;
            view.Bg.SetStyleColors(active ? ColDarkPill : ColSurface, active ? Color.clear : ColEdge, active ? 0f : 1.2f);
            view.Label.text = baseLabels[i];
            view.Label.color = active ? Color.white : ColMuted;
        }
    }

    private void AdjustSectionLayout()
    {
        bool hasMilestones = _filteredMilestones.Count > 0;
        _milestonesHeaderRect.gameObject.SetActive(hasMilestones);
        _milestonesWellRect.gameObject.SetActive(hasMilestones);

        if (hasMilestones)
        {
            LumiWorldUITheme.PlaceTopLeft(_achievementsHeaderRect, InnerPadX, 305f, InnerWidth, 18f);
            LumiWorldUITheme.PlaceTopLeft(_achievementsWellRect, InnerPadX, 326f, InnerWidth, 338f);
        }
        else
        {
            LumiWorldUITheme.PlaceTopLeft(_achievementsHeaderRect, InnerPadX, 114f, InnerWidth, 18f);
            LumiWorldUITheme.PlaceTopLeft(_achievementsWellRect, InnerPadX, 135f, InnerWidth, 529f);
        }
    }

    // =========================================================
    // CARD BUILDERS (SECTION 1: MILESTONES | SECTION 2: 2-COL GRID)
    // =========================================================

    private void RebuildMilestoneCards()
    {
        ClearChildren(_milestonesRowContent);
        if (_filteredMilestones.Count == 0)
            return;

        // Uniform 253px card width for the standard 4-card journey strip (stays well-proportioned when filtered to 1-3!)
        float cardWidth = 253.5f;

        for (int i = 0; i < _filteredMilestones.Count; i++)
        {
            AchievementEntry e = _filteredMilestones[i];
            bool isReady = e.CanClaim;
            bool isClaimed = e.IsClaimed;

            Color bgCol = isReady ? ColReadyBg : (isClaimed ? ColClaimedBg : ColSurface);
            Color bdCol = isReady ? ColSage : ColEdge;
            float bdW = isReady ? 1.8f : 1.2f;

            RoundedCapsuleGraphic card = CreateVectorBox(
                _milestonesRowContent, "MilestoneCard_" + e.BadgeId,
                bgCol, bdCol, radius: 14f, fullCapsule: false, borderWidth: bdW,
                shadowAlpha: isClaimed ? 0f : 0.10f, shadowDepth: isClaimed ? 0f : 2f, shadowBlur: 4f,
                raycastTarget: false);
            LayoutElement le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = cardWidth;
            le.minWidth = cardWidth;
            le.flexibleWidth = 0f;

            RectTransform rt = card.rectTransform;

            // Hand-painted hex badge (54x54)
            CreateBadgeImage(rt, e.BadgeId, 11f, 10f, 54f, isClaimed ? 0.56f : 1f);

            // Title + short clear description
            TextMeshProUGUI titleTxt = CreateText(
                rt, "Title", e.Title, 14.5f, isClaimed ? ColDimText : ColText,
                LumiWorldUITheme.Heading, TextAlignmentOptions.TopLeft);
            LumiWorldUITheme.PlaceTopLeft(titleTxt.rectTransform, 73f, 10f, cardWidth - 83f, 21f);

            TextMeshProUGUI descTxt = CreateText(
                rt, "Desc", e.Description, 11f, isClaimed ? ColDimSub : ColMuted,
                LumiWorldUITheme.Body, TextAlignmentOptions.TopLeft, wrap: true);
            LumiWorldUITheme.PlaceTopLeft(descTxt.rectTransform, 73f, 32f, cardWidth - 83f, 34f);

            // Reward Chips Row (y = 74)
            BuildRewardChipsRow(rt, 11f, 74f, e, isClaimed, compact: true);

            // Bottom Action / Progress Bar (y = 102..131)
            if (isReady)
            {
                string key = e.Key;
                RoundedCapsuleGraphic claimBg = CreateVectorBox(
                    rt, "ClaimBtn",
                    ColSage, ColSageBorder, radius: 14.5f, fullCapsule: true, borderWidth: 1.1f,
                    shadowAlpha: 0.16f, shadowDepth: 2f, shadowBlur: 4f, raycastTarget: true);
                LumiWorldUITheme.PlaceTopLeft(claimBg.rectTransform, 11f, 102f, cardWidth - 22f, 29f);

                Button btn = claimBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = claimBg;
                ConfigureGreenHoverTint(btn);
                btn.onClick.AddListener(() => ExecuteClaimEntry(key));

                TextMeshProUGUI btnTxt = CreateText(claimBg.transform, "Lbl", "Claim Reward", 12f, Color.white, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
                LumiWorldUITheme.Stretch(btnTxt.rectTransform);
            }
            else if (isClaimed)
            {
                RoundedCapsuleGraphic claimedBg = CreateVectorBox(
                    rt, "ClaimedStamp",
                    ColClaimedPill, Color.clear, radius: 14.5f, fullCapsule: true, borderWidth: 0f,
                    shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
                LumiWorldUITheme.PlaceTopLeft(claimedBg.rectTransform, 11f, 102f, cardWidth - 22f, 29f);

                TextMeshProUGUI lbl = CreateText(claimedBg.transform, "Lbl", "Claimed", 11.8f, ColClaimedInk, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
                LumiWorldUITheme.Stretch(lbl.rectTransform);
            }
            else
            {
                TextMeshProUGUI pLbl = CreateText(rt, "ProgLbl", "Progress", 10.5f, ColMuted, LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
                LumiWorldUITheme.PlaceTopLeft(pLbl.rectTransform, 13f, 100f, 80f, 16f);

                int pctInt = Mathf.RoundToInt(Mathf.Clamp01(e.ProgressFraction) * 100f);
                TextMeshProUGUI pVal = CreateText(rt, "ProgVal", $"{pctInt}%", 10.5f, ColText, LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineRight);
                LumiWorldUITheme.PlaceTopRight(pVal.rectTransform, 13f, 100f, 80f, 16f);

                CreateMiniProgressBar(rt, 13f, 119f, cardWidth - 26f, 9f, e.ProgressFraction);
            }
        }
    }

    private void RebuildAchievementCards()
    {
        ClearChildren(_achievementsGridContent);
        _emptyGridLabel.gameObject.SetActive(_filteredAchievements.Count == 0);

        for (int i = 0; i < _filteredAchievements.Count; i++)
        {
            AchievementEntry e = _filteredAchievements[i];
            bool isReady = e.CanClaim;
            bool isClaimed = e.IsClaimed;

            Color bgCol = isReady ? ColReadyBg : (isClaimed ? ColClaimedBg : ColSurface);
            Color bdCol = isReady ? ColSage : ColEdge;
            float bdW = isReady ? 1.8f : 1.2f;

            RoundedCapsuleGraphic card = CreateVectorBox(
                _achievementsGridContent, "AchCard_" + e.BadgeId,
                bgCol, bdCol, radius: 14f, fullCapsule: false, borderWidth: bdW,
                shadowAlpha: isClaimed ? 0f : 0.10f, shadowDepth: isClaimed ? 0f : 2f, shadowBlur: 4f,
                raycastTarget: false);
            RectTransform rt = card.rectTransform;

            // Left: Hand-painted hexagonal badge (62x62)
            CreateBadgeImage(rt, e.BadgeId, 12f, 17f, 62f, isClaimed ? 0.54f : 1f);

            // Title + snug Category Tag pill (childControlHeight=true fixes the 100px vertical stretch bug!)
            GameObject titleRow = new GameObject("TitleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            RectTransform trRt = (RectTransform)titleRow.transform;
            trRt.SetParent(rt, false);
            LumiWorldUITheme.PlaceTopLeft(trRt, 84f, 11f, 314f, 22f);
            HorizontalLayoutGroup trHlg = titleRow.GetComponent<HorizontalLayoutGroup>();
            trHlg.spacing = 8f;
            trHlg.childAlignment = TextAnchor.MiddleLeft;
            trHlg.childControlWidth = true;
            trHlg.childControlHeight = true;
            trHlg.childForceExpandWidth = false;
            trHlg.childForceExpandHeight = false;

            TextMeshProUGUI titleTxt = CreateText(
                trRt, "Title", e.Title, 14.5f, isClaimed ? ColDimText : ColText,
                LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
            titleTxt.rectTransform.sizeDelta = new Vector2(180f, 22f);
            titleTxt.overflowMode = TextOverflowModes.Ellipsis;
            LayoutElement titleLe = titleTxt.gameObject.AddComponent<LayoutElement>();
            titleLe.minHeight = 22f;
            titleLe.preferredHeight = 22f;

            Color catFill = isClaimed ? ColClaimedPill : (isReady ? ColReadyChipBg : ColChipBg);
            RoundedCapsuleGraphic catBg = CreateVectorBox(
                trRt, "CatTag",
                catFill, Color.clear, radius: 9.5f, fullCapsule: true, borderWidth: 0f,
                shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
            catBg.rectTransform.sizeDelta = new Vector2(72f, 19f);
            LayoutElement catLe = catBg.gameObject.AddComponent<LayoutElement>();
            catLe.minWidth = 66f;
            catLe.preferredWidth = 72f;
            catLe.minHeight = 19f;
            catLe.preferredHeight = 19f;

            TextMeshProUGUI catTxt = CreateText(catBg.transform, "Lbl", e.CategoryLabel, 10f, isClaimed ? ColDimSub : ColMuted, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(catTxt.rectTransform, 4f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(trRt);

            // Clear 1-line Description (auto-sizes down gently from 11.2 -> 9.8 so full text fits without ellipsis)
            TextMeshProUGUI descTxt = CreateText(
                rt, "Desc", e.Description, 11.2f, isClaimed ? ColDimSub : ColMuted,
                LumiWorldUITheme.Body, TextAlignmentOptions.MidlineLeft);
            descTxt.enableAutoSizing = true;
            descTxt.fontSizeMin = 9.6f;
            descTxt.fontSizeMax = 11.2f;
            descTxt.overflowMode = TextOverflowModes.Ellipsis;
            LumiWorldUITheme.PlaceTopLeft(descTxt.rectTransform, 84f, 35f, 314f, 18f);

            // Bottom Row: Icon Reward Chips + compact Progress bar (if In Progress)
            float chipsEnd = BuildRewardChipsRow(rt, 84f, 62f, e, isClaimed, compact: false);

            if (!isReady && !isClaimed)
            {
                // Thanh tiến độ bắt đầu sau chip cuối (chip "Gacha Card" từng bị thanh đè lên), cùng mép phải như cũ.
                const float barRight = 392f;
                float barX = Mathf.Max(254f, chipsEnd + 6f);
                float barW = Mathf.Max(60f, barRight - barX);
                TextMeshProUGUI cntTxt = CreateText(rt, "Count", $"{e.Current} / {e.Target}", 10.5f, ColMuted, LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineRight);
                LumiWorldUITheme.PlaceTopLeft(cntTxt.rectTransform, barX + barW - 56f, 52f, 56f, 14f);
                CreateMiniProgressBar(rt, barX, 68f, barW, 8f, e.ProgressFraction);
            }

            // Right Action / Status Pill (88 x 32)
            if (isReady)
            {
                string key = e.Key;
                RoundedCapsuleGraphic claimBg = CreateVectorBox(
                    rt, "ClaimBtn",
                    ColSage, ColSageBorder, radius: 16f, fullCapsule: true, borderWidth: 1.1f,
                    shadowAlpha: 0.16f, shadowDepth: 2f, shadowBlur: 4f, raycastTarget: true);
                LumiWorldUITheme.PlaceTopRight(claimBg.rectTransform, 14f, 32f, 88f, 32f);

                Button btn = claimBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = claimBg;
                ConfigureGreenHoverTint(btn);
                btn.onClick.AddListener(() => ExecuteClaimEntry(key));

                TextMeshProUGUI lbl = CreateText(claimBg.transform, "Lbl", "Claim", 12.5f, Color.white, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
                LumiWorldUITheme.Stretch(lbl.rectTransform);
            }
            else if (isClaimed)
            {
                RoundedCapsuleGraphic stampBg = CreateVectorBox(
                    rt, "ClaimedPill",
                    ColClaimedPill, Color.clear, radius: 16f, fullCapsule: true, borderWidth: 0f,
                    shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
                LumiWorldUITheme.PlaceTopRight(stampBg.rectTransform, 14f, 32f, 88f, 32f);

                TextMeshProUGUI lbl = CreateText(stampBg.transform, "Lbl", "Claimed", 12f, ColClaimedInk, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
                LumiWorldUITheme.Stretch(lbl.rectTransform);
            }
            else
            {
                int pctInt = Mathf.FloorToInt(Mathf.Clamp01(e.ProgressFraction) * 100f);
                RoundedCapsuleGraphic pctBg = CreateVectorBox(
                    rt, "PctPill",
                    ColWell, ColEdge, radius: 16f, fullCapsule: true, borderWidth: 1.0f,
                    shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f, raycastTarget: false);
                LumiWorldUITheme.PlaceTopRight(pctBg.rectTransform, 14f, 32f, 88f, 32f);

                TextMeshProUGUI lbl = CreateText(pctBg.transform, "Lbl", $"{pctInt}%", 12.2f, ColText, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
                LumiWorldUITheme.Stretch(lbl.rectTransform);
            }
        }
    }

    /// <summary>Vẽ hàng chip phần thưởng; trả về toạ độ x ngay sau chip cuối cùng.</summary>
    private float BuildRewardChipsRow(RectTransform parent, float x, float y, AchievementEntry e, bool dimmed, bool compact)
    {
        float cx = x;
        float h = 21f;
        float gap = compact ? 4f : 5f;
        Color chipFill = dimmed ? ColChipDimBg : ColChipBg;
        Color coinTxtCol = dimmed ? ColDimText : ColText;
        Color harmTxtCol = dimmed ? ColDimText : ColSageInk;
        Color gemTxtCol = dimmed ? ColDimText : ColGemInk;

        // 1. Coin chip
        if (e.RewardCoins > 0)
        {
            float w = e.RewardCoins >= 100 ? 49f : 43f;
            RoundedCapsuleGraphic chip = CreateVectorBox(parent, "ChipCoin", chipFill, Color.clear, 10.5f, true, 0f, 0f, 0f, 0f, false);
            LumiWorldUITheme.PlaceTopLeft(chip.rectTransform, cx, y, w, h);

            Sprite coinSp = EconomyHUD.CoinSprite;
            if (coinSp != null)
            {
                Image ic = new GameObject("Ic", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                ic.transform.SetParent(chip.transform, false);
                LumiWorldUITheme.PlaceTopLeft(ic.rectTransform, 5f, 4f, 13f, 13f);
                ic.sprite = coinSp;
                ic.color = dimmed ? new Color(1f, 1f, 1f, 0.58f) : Color.white;
                ic.preserveAspect = true;
                ic.raycastTarget = false;
            }
            TextMeshProUGUI txt = CreateText(chip.transform, "Val", e.RewardCoins.ToString(), 10.5f, coinTxtCol, LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.PlaceTopLeft(txt.rectTransform, 20f, 0f, w - 22f, h);
            cx += w + gap;
        }

        // 2. Harmony chip (H-01 leaf)
        if (e.RewardHarmony > 0)
        {
            float w = 51f;
            RoundedCapsuleGraphic chip = CreateVectorBox(parent, "ChipHarm", chipFill, Color.clear, 10.5f, true, 0f, 0f, 0f, 0f, false);
            LumiWorldUITheme.PlaceTopLeft(chip.rectTransform, cx, y, w, h);

            Sprite harmSp = ResolveHarmonySprite();
            if (harmSp != null)
            {
                Image ic = new GameObject("Ic", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                ic.transform.SetParent(chip.transform, false);
                LumiWorldUITheme.PlaceTopLeft(ic.rectTransform, 5f, 3.5f, 14f, 14f);
                ic.sprite = harmSp;
                ic.color = dimmed ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
                ic.preserveAspect = true;
                ic.raycastTarget = false;
            }
            TextMeshProUGUI txt = CreateText(chip.transform, "Val", $"+{e.RewardHarmony}", 10.5f, harmTxtCol, LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.PlaceTopLeft(txt.rectTransform, 21f, 0f, w - 23f, h);
            cx += w + gap;
        }

        // 3. Gem chip (crisp vector GemDiamondGraphic)
        if (e.RewardGems > 0)
        {
            float w = 40f;
            RoundedCapsuleGraphic chip = CreateVectorBox(parent, "ChipGem", chipFill, Color.clear, 10.5f, true, 0f, 0f, 0f, 0f, false);
            LumiWorldUITheme.PlaceTopLeft(chip.rectTransform, cx, y, w, h);

            GemDiamondGraphic gemIc = new GameObject("Ic", typeof(RectTransform), typeof(CanvasRenderer), typeof(GemDiamondGraphic)).GetComponent<GemDiamondGraphic>();
            gemIc.transform.SetParent(chip.transform, false);
            LumiWorldUITheme.PlaceTopLeft(gemIc.rectTransform, 5f, 4.5f, 12f, 12f);
            gemIc.dimmed = dimmed;
            gemIc.raycastTarget = false;

            TextMeshProUGUI txt = CreateText(chip.transform, "Val", $"+{e.RewardGems}", 10.5f, gemTxtCol, LumiWorldUITheme.Heading, TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.PlaceTopLeft(txt.rectTransform, 18f, 0f, w - 20f, h);
            cx += w + gap;
        }

        // 4. Bonus chip (e.g., Nature Card on M2_NEW_SPECIES)
        if (!string.IsNullOrEmpty(e.RewardBonus))
        {
            float w = compact ? 74f : 82f;
            RoundedCapsuleGraphic chip = CreateVectorBox(parent, "ChipBonus", dimmed ? ColChipDimBg : ColBonusChipBg, Color.clear, 10.5f, true, 0f, 0f, 0f, 0f, false);
            LumiWorldUITheme.PlaceTopLeft(chip.rectTransform, cx, y, w, h);

            TextMeshProUGUI txt = CreateText(chip.transform, "Val", e.RewardBonus, 9.8f, harmTxtCol, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(txt.rectTransform, 3f);
            cx += w + gap;
        }
        return cx;
    }

    // =========================================================
    // CLAIM EXECUTION (SINGLE & CLAIM ALL)
    // =========================================================

    private void ExecuteClaimEntry(string entryKey)
    {
        if (string.IsNullOrEmpty(entryKey) || AchievementManager.Instance == null)
            return;

        AchievementEntry entry = FindChapterEntryByKey(entryKey);
        if (entry == null || !entry.CanClaim)
            return;

        GameAudioManager.Instance?.PlayClick();

        _suppressDataEvents = true;
        bool ok;
        string rewardInfo;
        try
        {
            ok = entry.IsMilestone
                ? AchievementManager.Instance.ClaimMilestone(entry.MilestoneIndex, out rewardInfo)
                : AchievementManager.Instance.ClaimAchievement(entry.Id, out rewardInfo);
        }
        finally
        {
            _suppressDataEvents = false;
        }

        if (ok)
        {
            GameAudioManager.Instance?.PlayProgressionReward();
        }

        string msg = ok
            ? (string.IsNullOrEmpty(rewardInfo) ? $"Claimed {entry.Title}!" : $"{entry.Title}: {rewardInfo}")
            : (string.IsNullOrEmpty(rewardInfo) ? "Cannot claim reward yet." : rewardInfo);
        ShowToast(msg, isWarning: !ok);

        RebuildEntries();
        ApplyCategoryFilter(resetScroll: false);
    }

    private void ExecuteClaimAll()
    {
        AchievementManager mgr = AchievementManager.Instance;
        if (mgr == null)
            return;

        // Snapshot all claimable entries in the active chapter before claiming
        var toClaim = new List<AchievementEntry>();
        for (int i = 0; i < _chapterEntries.Count; i++)
        {
            if (_chapterEntries[i].CanClaim)
                toClaim.Add(_chapterEntries[i]);
        }

        if (toClaim.Count == 0)
            return;

        GameAudioManager.Instance?.PlayClick();

        int claimedCount = 0;
        int sumCoins = 0;
        int sumHarmony = 0;
        int sumGems = 0;
        bool grantedCard = false;

        _suppressDataEvents = true;
        try
        {
            for (int i = 0; i < toClaim.Count; i++)
            {
                AchievementEntry e = toClaim[i];
                bool ok = e.IsMilestone
                    ? mgr.ClaimMilestone(e.MilestoneIndex, out _)
                    : mgr.ClaimAchievement(e.Id, out _);

                if (ok)
                {
                    claimedCount++;
                    sumCoins += e.RewardCoins;
                    sumHarmony += e.RewardHarmony;
                    sumGems += e.RewardGems;
                    if (!string.IsNullOrEmpty(e.RewardBonus)) grantedCard = true;
                }
            }
        }
        finally
        {
            _suppressDataEvents = false;
        }

        if (claimedCount > 0)
        {
            GameAudioManager.Instance?.PlayProgressionReward();
            string summary = $"Claimed {claimedCount} reward{(claimedCount > 1 ? "s" : "")}! +{sumCoins} Coins · +{sumHarmony} Harmony";
            if (sumGems > 0) summary += $" · +{sumGems} Gem";
            if (grantedCard) summary += " · +Nature Card";
            ShowToast(summary, isWarning: false);
        }
        else
        {
            ShowToast("Cannot claim rewards right now.", isWarning: true);
        }

        RebuildEntries();
        ApplyCategoryFilter(resetScroll: false);
    }

    // =========================================================
    // HELPERS
    // =========================================================

    private void ShowToast(string message, bool isWarning)
    {
        if (_toastBg == null || _toastText == null || _toastGroup == null)
            return;

        _toastBg.SetStyleColors(
            isWarning ? new Color(0.985f, 0.945f, 0.925f, 1f) : ColReadyBg,
            isWarning ? ColCoral : ColSage,
            1.5f);
        _toastText.text = message;
        _toastText.color = isWarning ? ColCoral : ColSageInk;
        LayoutRebuilder.ForceRebuildLayoutImmediate(_toastRect);
        _toastTimer = 2.8f;
        _toastGroup.alpha = 1f;
    }

    private void HideToastImmediate()
    {
        _toastTimer = 0f;
        if (_toastGroup != null) _toastGroup.alpha = 0f;
    }

    private int CountClaimableForChapter(string chapterId)
    {
        AchievementManager mgr = AchievementManager.Instance;
        if (mgr == null) return 0;

        int count = 0;
        if (mgr.Milestones != null)
        {
            for (int i = 0; i < mgr.Milestones.Count; i++)
            {
                IslandMilestone m = mgr.Milestones[i];
                if (m != null && NormalizeIslandId(m.islandId) == chapterId && m.isCompleted && !m.isClaimed)
                    count++;
            }
        }
        if (mgr.Achievements != null)
        {
            for (int i = 0; i < mgr.Achievements.Count; i++)
            {
                AchievementGoal g = mgr.Achievements[i];
                if (g != null && NormalizeIslandId(g.islandId) == chapterId && g.IsCompleted && !g.isClaimed)
                    count++;
            }
        }
        return count;
    }

    private AchievementEntry FindChapterEntryByKey(string key)
    {
        for (int i = 0; i < _chapterEntries.Count; i++)
        {
            if (_chapterEntries[i].Key == key)
                return _chapterEntries[i];
        }
        return null;
    }

    private static string NormalizeIslandId(string islandId) =>
        string.IsNullOrEmpty(islandId) ? "starter" : islandId;

    private static string FormatMilestoneTitle(string title, string fallbackId)
    {
        string raw = string.IsNullOrEmpty(title) ? fallbackId : title;
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        // Convert ALL CAPS milestone titles ("FIRST HABITAT") into friendly Title Case ("First Habitat")
        bool allUpper = true;
        for (int i = 0; i < raw.Length; i++)
        {
            if (char.IsLower(raw[i])) { allUpper = false; break; }
        }
        if (!allUpper) return raw;
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(raw.ToLowerInvariant());
    }

    private static AchievementCategory ResolveCategory(string id)
    {
        if (id != null && id.Contains(":")) id = id.Substring(id.IndexOf(':') + 1);
        switch (id)
        {
            case "M1_FIRST_HABITAT":
            case "ACH_FIRST_NATURE":
            case "ACH_HABITAT_3":
            case "ACH_HABITAT_6":
                return AchievementCategory.Building;

            case "M2_NEW_SPECIES":
            case "M3_RANK_UP":
            case "ACH_FIRST_CREATURE":
            case "ACH_CONNECTION_DANCE":
            case "ACH_FIRST_CARE":
            case "ACH_FROST_EPIC_AURORADON":
            case "ACH_FROST_EPIC_CRESSELUNE":
            case "ACH_SOLUMBRA_LEGEND_SERAPHLEO":
            case "ACH_SOLUMBRA_LEGEND_ECLIPSAR":
                return AchievementCategory.Creatures;

            case "M4_ISLAND_STORY":
            case "ACH_HARVEST_10":
                return AchievementCategory.Collection;

            default:
                return AchievementCategory.All;
        }
    }

    private static string ResolveBadgeId(string id, bool isMilestone, int fallbackIndex)
    {
        if (id != null && id.Contains(":")) id = id.Substring(id.IndexOf(':') + 1);
        switch (id)
        {
            case "M1_FIRST_HABITAT": return "A-01";
            case "M2_NEW_SPECIES": return "A-02";
            case "M3_RANK_UP": return "A-03";
            case "M4_ISLAND_STORY": return "A-04";
            case "ACH_FIRST_NATURE": return "A-05";
            case "ACH_HABITAT_3": return "A-06";
            case "ACH_HABITAT_6": return "A-07";
            case "ACH_FIRST_CREATURE": return "A-08";
            case "ACH_CONNECTION_DANCE": return "A-09";
            case "ACH_FIRST_CARE": return "A-10";
            case "ACH_HARVEST_10": return "A-11";
            case "ACH_FROST_EPIC_AURORADON": return "A-02";
            case "ACH_FROST_EPIC_CRESSELUNE": return "A-04";
            case "ACH_SOLUMBRA_LEGEND_SERAPHLEO": return "A-02";
            case "ACH_SOLUMBRA_LEGEND_ECLIPSAR": return "A-04";
            default:
                int slot = isMilestone ? Mathf.Clamp(fallbackIndex + 1, 1, 4) : Mathf.Clamp(fallbackIndex + 5, 5, 11);
                return $"A-{slot:00}";
        }
    }

    private static Sprite ResolveHarmonySprite()
    {
        return LumiWorldUITheme.Art("H-01") ?? LumiWorldUITheme.Glyph("H-01");
    }

    private static RoundedCapsuleGraphic CreateVectorBox(
        Transform parent,
        string name,
        Color fill,
        Color border,
        float radius,
        bool fullCapsule,
        float borderWidth,
        float shadowAlpha,
        float shadowDepth,
        float shadowBlur,
        bool raycastTarget)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(RoundedCapsuleGraphic));
        go.transform.SetParent(parent, false);
        RoundedCapsuleGraphic g = go.GetComponent<RoundedCapsuleGraphic>();
        g.ConfigurePill(fill, border, radius, fullCapsule, borderWidth, shadowAlpha, shadowDepth, shadowBlur);
        g.raycastTarget = raycastTarget;
        return g;
    }

    private static void CreateMiniProgressBar(RectTransform parent, float x, float y, float w, float h, float fraction)
    {
        float r = h * 0.5f;
        RoundedCapsuleGraphic track = CreateVectorBox(parent, "MiniTrack", ColWell, Color.clear, r, true, 0f, 0f, 0f, 0f, false);
        LumiWorldUITheme.PlaceTopLeft(track.rectTransform, x, y, w, h);

        float pct = Mathf.Clamp01(fraction);
        if (pct > 0.005f)
        {
            RoundedCapsuleGraphic fill = CreateVectorBox(track.transform, "MiniFill", ColSage, Color.clear, r, true, 0f, 0f, 0f, 0f, false);
            RectTransform fRt = fill.rectTransform;
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = new Vector2(Mathf.Max(pct, h / Mathf.Max(1f, w)), 1f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
        }
    }

    private static Image CreateBadgeImage(RectTransform parent, string badgeId, float x, float y, float size, float alpha)
    {
        Image img = new GameObject("Badge_" + badgeId, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        LumiWorldUITheme.PlaceTopLeft(img.rectTransform, x, y, size, size);
        img.sprite = LumiWorldUITheme.AchievementBadge(badgeId);
        img.color = alpha < 0.99f ? new Color(0.88f, 0.88f, 0.88f, alpha) : Color.white;
        img.preserveAspect = true;
        img.enabled = img.sprite != null;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI CreateText(
        Transform parent,
        string name,
        string text,
        float fontSize,
        Color color,
        TMP_FontAsset fontAsset,
        TextAlignmentOptions align,
        bool wrap = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = fontAsset != null ? fontAsset : LumiWorldUITheme.Body;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        tmp.overflowMode = wrap ? TextOverflowModes.Truncate : TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        tmp.text = text;
        return tmp;
    }

    private static void ConfigureSoftHoverTint(Button btn)
    {
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.95f, 0.94f, 0.92f, 1f);
        cb.pressedColor = new Color(0.88f, 0.86f, 0.83f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
    }

    private static void ConfigureGreenHoverTint(Button btn)
    {
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.92f, 0.97f, 0.90f, 1f);
        cb.pressedColor = new Color(0.82f, 0.90f, 0.79f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
    }

    private static void ClearChildren(RectTransform root)
    {
        if (root == null) return;
        for (int i = root.childCount - 1; i >= 0; i--)
            Destroy(root.GetChild(i).gameObject);
    }

    /// <summary>
    /// Crisp resolution-independent vector Gem diamond icon used inside reward chips.
    /// </summary>
    private sealed class GemDiamondGraphic : MaskableGraphic
    {
        public bool dimmed;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 half = rectTransform.rect.size * 0.5f;
            if (half.x < 2f || half.y < 2f) return;

            float rx = half.x * 0.85f;
            float ry = half.y * 0.95f;
            Color32 fill = dimmed
                ? new Color(0.55f, 0.65f, 0.70f, 0.60f)
                : new Color(0.306f, 0.655f, 0.788f, 1f);  // #4EA7C9
            Color32 highlight = dimmed
                ? new Color(0.68f, 0.76f, 0.80f, 0.60f)
                : new Color(0.56f, 0.84f, 0.94f, 1f);

            int vCenter = vh.currentVertCount;
            vh.AddVert(Vector2.zero, fill, Vector2.zero);
            vh.AddVert(new Vector2(0f, ry), highlight, Vector2.zero);
            vh.AddVert(new Vector2(rx, 0f), fill, Vector2.zero);
            vh.AddVert(new Vector2(0f, -ry), fill, Vector2.zero);
            vh.AddVert(new Vector2(-rx, 0f), highlight, Vector2.zero);

            vh.AddTriangle(vCenter, vCenter + 1, vCenter + 2);
            vh.AddTriangle(vCenter, vCenter + 2, vCenter + 3);
            vh.AddTriangle(vCenter, vCenter + 3, vCenter + 4);
            vh.AddTriangle(vCenter, vCenter + 4, vCenter + 1);
        }
    }
}
