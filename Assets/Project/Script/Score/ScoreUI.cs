using System.Collections.Generic;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Bottom-Left Harmony HUD Widget — Option 1A (Botanical Sacred Hex Medallion + Blooming Radial Hex Fan):
/// - Aligned cleanly level with the bottom Card Hand tray
/// - Resolution-independent vector pointy-top Warm Stone medallion shell (HarmonyMedallionShellGraphic)
/// - Anti-aliased pointy-top clockwise 12h Sage-to-Honey-Gold progress rim (HarmonyCrystalFx)
/// - Crisp HarmonyCore_Emblem sprite (preserveAspect, zero stretching/blur, no 3D RenderTexture glare)
/// - Resting vector indicator pips: Top-Right Land Cluster count (when charges > 0) & Top-Left Claimable Achievement count
/// - Hover-activated spring-eased radial fan of up to 6 HexCluster_Token tiles along the upper-right arc
///   (smart hover persistence bridge + grace cooldown + per-tile hover lift & cost tag + active placement halo)
/// - Hover-only sleek Warm Stone Harmony Plaque (RoundedCapsuleGraphic, Philosopher Bold) clearing the radial fan cleanly
/// </summary>
public class ScoreUI : MonoBehaviour
{
    public static ScoreUI Instance { get; private set; }

    [Header("Scene Reference")]
    [SerializeField] private TMP_Text scoreText;

    private const int MaxVisibleChargeIcons = 6;
    private const float FanRadiusNormal = 112f;
    private const float FanRadiusFull = 118f;
    private const float FanGraceDuration = 0.22f;

    // Hover plaque Y offsets above medallion center (guaranteed zero overlap with upper-right fan)
    private const float PlaqueHoverYNoCharges = 88f;
    private const float PlaqueHoverYWithCharges = 160f;
    private const float PlaqueSlideDistance = 6f;

    private const string CoreEmblemResourcePath = "UI/Production/Harmony/HarmonyCore_Emblem";
    private const string ClusterTokenResourcePath = "UI/Production/Harmony/HexCluster_Token";

    private static readonly Color SagePillFill = new Color(0.333f, 0.545f, 0.243f, 1f);        // #558B3E
    private static readonly Color WarmIvoryBorder = new Color(0.980f, 0.973f, 0.957f, 1f);     // #FAF8F4
    private static readonly Color CoralBadgeFill = new Color(0.788f, 0.337f, 0.271f, 1f);      // #C95645
    private static readonly Color CostAffordableInk = new Color(0.282f, 0.482f, 0.204f, 1f);   // #487B34
    private static readonly Color CostBlockedInk = new Color(0.722f, 0.267f, 0.227f, 1f);      // #B8443A

    private sealed class ChargeSlotView
    {
        public RectTransform SlotRect;
        public RectTransform VisualRect;
        public CanvasGroup Group;
        public Button Button;
        public Image TokenImage;
        public HarmonyChargeGlowFx GlowFx;
        public RectTransform CostPillRect;
        public CanvasGroup CostPillGroup;
        public RoundedCapsuleGraphic CostPillBg;
        public TextMeshProUGUI CostPillText;
        public Vector2 TargetOffset;
        public float HoverLift;
    }

    private RectTransform rootRect;
    private RectTransform coreClusterRect;
    private RectTransform coreVisualRect;
    private RectTransform fanBridgeRect;
    private HarmonyMedallionShellGraphic medallionShell;
    private HarmonyCrystalFx progressRimFx;
    private HarmonySparkleOverlay backHaloFx;
    private HarmonySparkleOverlay frontMotesFx;
    private Image coreEmblemImage;

    private Sprite coreEmblemSprite;
    private Sprite clusterTokenSprite;

    private readonly List<ChargeSlotView> chargeSlots = new List<ChargeSlotView>();

    // Resting top-right cluster count indicator pip (visible when availableCharges > 0)
    private RectTransform clusterPipRect;
    private TextMeshProUGUI clusterPipText;

    // Hover-only Warm Stone Harmony Plaque (vector RoundedCapsuleGraphic)
    private RectTransform plaqueRect;
    private CanvasGroup plaqueGroup;
    private TextMeshProUGUI plaqueScoreLabel;
    private RectTransform plaqueScoreRect;

    // Overflow "+N" pill at tail of radial fan when availableCharges > 6
    private RectTransform chargeOverflowPill;
    private CanvasGroup chargeOverflowGroup;
    private TextMeshProUGUI chargeOverflowText;

    // Claimable Achievement / Milestone notification badge on upper-left rim
    private RectTransform achievementBadgeRect;
    private TextMeshProUGUI achievementBadgeText;
    private int claimableAchievementCount;
    private readonly HashSet<string> knownClaimableIds = new HashSet<string>();
    private bool hasSeededClaimables;
    private AchievementManager subscribedAchievementMgr;

    // Runtime state
    private int currentScore;
    private float displayedScore;
    private int activeThreshold = 10;
    private float currentFillRatio;
    private float targetFillRatio;
    private int availableCharges;
    private bool isInPlacement;
    private int activeSlotIndex = -1;

    // Smooth hover & radial fan animation state
    private bool isCoreHovered;
    private bool isBridgeHovered;
    private bool isOverflowHovered;
    private int hoveredSlotIndex = -1;
    private float fanGraceTimer;
    private float fanReveal;
    private float plaqueReveal;
    private float coreScaleBlend;
    private float scorePunchTimer;
    private float lastAppliedScale = -1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        rootRect = (RectTransform)transform;
        BuildHarmonyBadgeUI();
    }

    private void Start()
    {
        HideLegacyCreateButton();
        SubscribeEvents();
        RefreshMilestoneData(animatePunch: false);
        RefreshAchievementBadge(notifyIfNew: false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        UnsubscribeEvents();
    }

    private void SubscribeEvents()
    {
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.OnScoreChanged += HandleScoreChanged;
            ScoreManager.Instance.OnMilestoneReached += HandleMilestoneReached;
            ScoreManager.Instance.OnEndlessRewardGranted += HandleEndlessRewardGranted;
        }

        if (HexPlacementController.Instance != null)
        {
            HexPlacementController.Instance.OnExpansionChargesChanged += HandleExpansionChargesChanged;
            HexPlacementController.Instance.OnPlacementModeChanged += HandlePlacementModeChanged;
        }

        if (CurrencyWallet.Instance != null)
        {
            CurrencyWallet.Instance.OnBalanceChanged += HandleWalletBalanceChanged;
        }

        TrySubscribeAchievementManager();
    }

    private void TrySubscribeAchievementManager()
    {
        AchievementManager current = AchievementManager.Instance;
        if (current == null || current == subscribedAchievementMgr)
            return;

        if (subscribedAchievementMgr != null)
        {
            subscribedAchievementMgr.OnMilestonesChanged -= HandleAchievementsChanged;
            subscribedAchievementMgr.OnAchievementsUpdated -= HandleAchievementsChanged;
            subscribedAchievementMgr.OnNatureCardRewarded -= HandleAchievementCardRewarded;
        }

        subscribedAchievementMgr = current;
        subscribedAchievementMgr.OnMilestonesChanged += HandleAchievementsChanged;
        subscribedAchievementMgr.OnAchievementsUpdated += HandleAchievementsChanged;
        subscribedAchievementMgr.OnNatureCardRewarded += HandleAchievementCardRewarded;
    }

    private void UnsubscribeEvents()
    {
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.OnScoreChanged -= HandleScoreChanged;
            ScoreManager.Instance.OnMilestoneReached -= HandleMilestoneReached;
            ScoreManager.Instance.OnEndlessRewardGranted -= HandleEndlessRewardGranted;
        }

        if (HexPlacementController.Instance != null)
        {
            HexPlacementController.Instance.OnExpansionChargesChanged -= HandleExpansionChargesChanged;
            HexPlacementController.Instance.OnPlacementModeChanged -= HandlePlacementModeChanged;
        }

        if (CurrencyWallet.HasInstance)
        {
            CurrencyWallet.Instance.OnBalanceChanged -= HandleWalletBalanceChanged;
        }

        if (subscribedAchievementMgr != null)
        {
            subscribedAchievementMgr.OnMilestonesChanged -= HandleAchievementsChanged;
            subscribedAchievementMgr.OnAchievementsUpdated -= HandleAchievementsChanged;
            subscribedAchievementMgr.OnNatureCardRewarded -= HandleAchievementCardRewarded;
            subscribedAchievementMgr = null;
        }
    }

    private void HandleWalletBalanceChanged(int balance, int delta, CoinReason reason)
    {
        if (availableCharges > 0)
            UpdateVisuals();
    }

    private void HideLegacyCreateButton()
    {
        if (HexPlacementController.Instance != null && HexPlacementController.Instance.CreateLandButton != null)
        {
            HexPlacementController.Instance.CreateLandButton.gameObject.SetActive(false);
        }
        else
        {
            var oldBtn = GameObject.Find("Canvas/Button");
            if (oldBtn != null) oldBtn.SetActive(false);
        }
    }

    // =========================================================
    // SCORE & MILESTONE UPDATES
    // =========================================================

    public void UpdateScore(int score)
    {
        if (progressRimFx == null || score == currentScore) return;
        currentScore = score;
        RefreshMilestoneData(animatePunch: true);
    }

    private void HandleScoreChanged(int newScore) => UpdateScore(newScore);

    private void HandleMilestoneReached(ScoreRewardMilestone milestone)
    {
        if (milestone == null) return;

        TriggerCelebration(milestone: true);

        Transform canvasParent = rootRect != null ? rootRect.parent : null;
        bool hasCards = milestone.rewardCards != null && milestone.rewardCards.Exists(c => c != null && c.cardType != CardType.Creature);
        if (hasCards)
        {
            var flyCards = milestone.rewardCards.FindAll(c => c != null && c.cardType != CardType.Creature);
            string headline = milestone.grantLandExpansion
                ? $"MILESTONE {milestone.scoreThreshold} PTS · +LAND EXPANSION!"
                : $"MILESTONE {milestone.scoreThreshold} PTS!";
            CardRewardFlyFx.Play(flyCards, headline, canvasParent);
        }
        else if (milestone.grantLandExpansion)
        {
            GameAudioManager.Instance?.PlayCard();
            CardRewardToast.Show(
                $"MILESTONE {milestone.scoreThreshold} PTS!",
                "+1 Land Expansion Unlocked",
                GetToastAnchoredPosition(),
                null,
                canvasParent);
        }
    }

    private void HandleEndlessRewardGranted(int scoreThreshold, List<CardData> grantedCards)
    {
        TriggerCelebration(milestone: true);
        Transform canvasParent = rootRect != null ? rootRect.parent : null;
        if (grantedCards != null && grantedCards.Count > 0)
        {
            CardRewardFlyFx.Play(grantedCards, $"MILESTONE {scoreThreshold} PTS · +LAND EXPANSION!", canvasParent);
        }
        else
        {
            CardRewardToast.Show(
                $"MILESTONE {scoreThreshold} PTS!",
                "+1 Land Expansion Unlocked",
                GetToastAnchoredPosition(),
                null,
                canvasParent);
        }
    }

    private void HandleAchievementCardRewarded(CardData card)
    {
        if (card == null) return;
        CardRewardFlyFx.Play(card, 1, "MILESTONE CARD REWARD!", rootRect != null ? rootRect.parent : null);
    }

    private void HandleAchievementsChanged() => RefreshAchievementBadge(notifyIfNew: true);

    private void RefreshAchievementBadge(bool notifyIfNew)
    {
        AchievementManager mgr = AchievementManager.Instance;
        if (mgr == null) return;

        bool worldReady = WorldSaveSystem.Instance == null || WorldSaveSystem.Instance.IsWorldReady;
        bool canNotify = notifyIfNew && hasSeededClaimables && worldReady;

        int totalClaimable = 0;
        bool hasNewClaimable = false;

        if (mgr.Milestones != null)
        {
            foreach (IslandMilestone m in mgr.Milestones)
            {
                if (m == null || !m.isCompleted || m.isClaimed) continue;
                totalClaimable++;
                if (knownClaimableIds.Add("M:" + m.id) && canNotify)
                    hasNewClaimable = true;
            }
        }

        if (mgr.Achievements != null)
        {
            foreach (AchievementGoal g in mgr.Achievements)
            {
                if (g == null || !g.IsCompleted || g.isClaimed) continue;
                totalClaimable++;
                if (knownClaimableIds.Add("A:" + g.id) && canNotify)
                    hasNewClaimable = true;
            }
        }

        if (worldReady)
            hasSeededClaimables = true;
        claimableAchievementCount = totalClaimable;

        if (achievementBadgeRect != null)
        {
            achievementBadgeRect.gameObject.SetActive(totalClaimable > 0);
            if (achievementBadgeText != null)
                achievementBadgeText.text = totalClaimable > 9 ? "9+" : totalClaimable.ToString();
        }

        if (hasNewClaimable)
            frontMotesFx?.TriggerBurst(7);
    }

    private Vector2 GetToastAnchoredPosition()
    {
        float scale = lastAppliedScale > 0.01f ? lastAppliedScale : 1f;
        return new Vector2(0f, 232f * scale);
    }

    private void HandleExpansionChargesChanged(int newCharges)
    {
        int prev = availableCharges;
        availableCharges = newCharges;
        if (availableCharges <= 0)
            activeSlotIndex = -1;
        if (availableCharges > prev)
            TriggerCelebration(milestone: true);
        UpdateVisuals();
    }

    private void HandlePlacementModeChanged(bool inPlacement)
    {
        isInPlacement = inPlacement;
        if (!inPlacement)
            activeSlotIndex = -1;
        UpdateVisuals();
    }

    private void TriggerCelebration(bool milestone)
    {
        progressRimFx?.Flash(milestone);
        frontMotesFx?.TriggerBurst(milestone ? 11 : 6);
        scorePunchTimer = milestone ? 0.36f : 0.24f;
    }

    private void RefreshMilestoneData(bool animatePunch)
    {
        int previousTarget = activeThreshold;
        if (ScoreManager.Instance != null)
        {
            currentScore = ScoreManager.Instance.CurrentScore;
            ScoreManager.Instance.GetLandExpansionProgress(
                out _,
                out _,
                out targetFillRatio,
                out activeThreshold
            );
        }

        if (!animatePunch)
        {
            currentFillRatio = targetFillRatio;
            displayedScore = currentScore;
        }
        else if (activeThreshold != previousTarget)
        {
            currentFillRatio = 0f;
        }

        if (HexPlacementController.Instance != null)
        {
            availableCharges = HexPlacementController.Instance.AvailableExpansionCharges;
            isInPlacement = HexPlacementController.Instance.IsInPlacementMode;
        }

        if (animatePunch)
            TriggerCelebration(milestone: activeThreshold != previousTarget);

        UpdateVisuals();
    }

    private bool IsAnyHoverActive =>
        isCoreHovered || isBridgeHovered || isOverflowHovered || hoveredSlotIndex >= 0;

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;

        if (subscribedAchievementMgr == null && AchievementManager.Instance != null)
        {
            TrySubscribeAchievementManager();
            RefreshAchievementBadge(notifyIfNew: false);
        }

        ApplyResponsiveScale();

        // Subtle breathing on indicator pips when actionable
        if (achievementBadgeRect != null && claimableAchievementCount > 0)
        {
            float pulse = 1f + Mathf.Sin(now * 4.2f) * 0.07f;
            achievementBadgeRect.localScale = Vector3.one * pulse;
        }
        if (clusterPipRect != null && availableCharges > 0)
        {
            float pulse = 1f + Mathf.Sin(now * 2.8f) * 0.045f;
            clusterPipRect.localScale = Vector3.one * pulse;
        }

        // Smooth pointy-top hexagonal progress fill
        currentFillRatio = Mathf.MoveTowards(currentFillRatio, targetFillRatio, dt * 1.65f);
        if (progressRimFx != null)
            progressRimFx.progress = currentFillRatio;

        // Smooth score roll-up & micro-punch
        if (!Mathf.Approximately(displayedScore, currentScore))
        {
            float speed = Mathf.Max(18f, Mathf.Abs(currentScore - displayedScore) * 6f);
            displayedScore = Mathf.MoveTowards(displayedScore, currentScore, dt * speed);
            RefreshPlaqueNumberText();
        }

        if (scorePunchTimer > 0f)
        {
            scorePunchTimer = Mathf.Max(0f, scorePunchTimer - dt);
            if (plaqueScoreRect != null)
            {
                float bump = 1f + Mathf.Sin((scorePunchTimer / 0.36f) * Mathf.PI) * 0.08f;
                plaqueScoreRect.localScale = Vector3.one * bump;
            }
        }
        else if (plaqueScoreRect != null && plaqueScoreRect.localScale != Vector3.one)
        {
            plaqueScoreRect.localScale = Vector3.one;
        }

        // Hover persistence with brief grace window so moving cursor to fanned tokens feels effortless
        bool rawHover = IsAnyHoverActive;
        if (rawHover)
            fanGraceTimer = FanGraceDuration;
        else if (fanGraceTimer > 0f)
            fanGraceTimer = Mathf.Max(0f, fanGraceTimer - dt);

        bool wantFanOpen = availableCharges > 0 && (rawHover || fanGraceTimer > 0f || isInPlacement);
        bool wantPlaqueVisible = rawHover || fanGraceTimer > 0f;

        if (fanBridgeRect != null)
        {
            // Keep bridge off during active placement so clicks on ocean hexes near bottom-left pass straight through to the 3D world
            bool bridgeActive = !isInPlacement && availableCharges > 0 && (fanReveal > 0.04f || rawHover);
            if (fanBridgeRect.gameObject.activeSelf != bridgeActive)
                fanBridgeRect.gameObject.SetActive(bridgeActive);
            if (!bridgeActive)
                isBridgeHovered = false;
        }

        // Core medallion organic idle breath + crisp hover scale + celebration micro-bump
        coreScaleBlend = Mathf.MoveTowards(coreScaleBlend, (isCoreHovered ? 1f : 0f), dt * 7f);
        if (coreVisualRect != null)
        {
            float idleBreath = 1f + Mathf.Sin(now * 1.85f) * 0.012f;
            float punch = scorePunchTimer > 0f ? Mathf.Sin((scorePunchTimer / 0.36f) * Mathf.PI) * 0.055f : 0f;
            float s = idleBreath + coreScaleBlend * 0.048f + punch;
            coreVisualRect.localScale = Vector3.one * s;
        }

        // Radial Hex Cluster Fan animation (spring BackOut + staggered cascade)
        float fanSpeed = wantFanOpen ? 4.8f : 6.2f;
        fanReveal = Mathf.MoveTowards(fanReveal, wantFanOpen ? 1f : 0f, dt * fanSpeed);
        AnimateRadialFan(dt);

        // Hover-only Warm Stone Harmony Plaque reveal
        plaqueReveal = Mathf.MoveTowards(plaqueReveal, wantPlaqueVisible ? 1f : 0f, dt * 7.5f);
        if (plaqueGroup != null && plaqueRect != null)
        {
            float eased = SmoothStep(plaqueReveal);
            plaqueGroup.alpha = eased;
            float baseY = availableCharges > 0 ? PlaqueHoverYWithCharges : PlaqueHoverYNoCharges;
            float offsetX = availableCharges > 0 ? 14f : 0f;
            plaqueRect.anchoredPosition = new Vector2(offsetX, baseY - (1f - eased) * PlaqueSlideDistance);
        }
    }

    private void AnimateRadialFan(float dt)
    {
        int visibleCount = Mathf.Clamp(availableCharges, 0, MaxVisibleChargeIcons);
        bool allowRaycasts = fanReveal > 0.35f;

        for (int i = 0; i < chargeSlots.Count; i++)
        {
            ChargeSlotView slot = chargeSlots[i];
            if (i >= visibleCount)
            {
                if (slot.SlotRect.gameObject.activeSelf)
                    slot.SlotRect.gameObject.SetActive(false);
                continue;
            }

            bool shouldExist = fanReveal > 0.005f;
            if (slot.SlotRect.gameObject.activeSelf != shouldExist)
                slot.SlotRect.gameObject.SetActive(shouldExist);
            if (!shouldExist)
                continue;

            // Staggered spring reveal per hex tile
            float stagger = i * 0.055f;
            float localT = Mathf.Clamp01((fanReveal - stagger) / Mathf.Max(0.25f, 1f - stagger));
            float posEase = EaseOutBack(localT, 1.38f);
            float alphaEase = SmoothStep(Mathf.Clamp01(localT * 1.45f));

            bool isHovered = hoveredSlotIndex == i;
            bool isSlotActive = isInPlacement && (activeSlotIndex == i || activeSlotIndex < 0);
            slot.HoverLift = Mathf.MoveTowards(slot.HoverLift, isHovered ? 1f : 0f, dt * 9f);
            float liftEase = SmoothStep(slot.HoverLift);

            Vector2 pos = slot.TargetOffset * posEase;
            pos.y += liftEase * 6.5f;
            slot.SlotRect.anchoredPosition = pos;

            float tileScale = Mathf.Lerp(0.36f, 1f, posEase) * (1f + liftEase * 0.13f + (isSlotActive ? 0.06f : 0f));
            slot.VisualRect.localScale = Vector3.one * tileScale;

            slot.Group.alpha = alphaEase;
            slot.Group.interactable = allowRaycasts;
            slot.Group.blocksRaycasts = allowRaycasts;

            // Crisp hover/active cost pill under the hovered or active tile
            if (slot.CostPillGroup != null)
            {
                bool showPill = (isHovered || (isInPlacement && activeSlotIndex == i)) && !string.IsNullOrEmpty(slot.CostPillText.text);
                float targetPillA = showPill ? alphaEase : 0f;
                slot.CostPillGroup.alpha = Mathf.MoveTowards(slot.CostPillGroup.alpha, targetPillA, dt * 11f);
            }
        }

        if (chargeOverflowPill != null && chargeOverflowGroup != null)
        {
            bool showOverflow = availableCharges > MaxVisibleChargeIcons && fanReveal > 0.01f;
            if (chargeOverflowPill.gameObject.activeSelf != showOverflow)
                chargeOverflowPill.gameObject.SetActive(showOverflow);
            if (showOverflow)
            {
                float t = SmoothStep(Mathf.Clamp01((fanReveal - 0.25f) / 0.75f));
                chargeOverflowGroup.alpha = t;
                chargeOverflowGroup.interactable = allowRaycasts;
                chargeOverflowGroup.blocksRaycasts = allowRaycasts;
                chargeOverflowPill.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, t);
            }
        }
    }

    private void ApplyResponsiveScale()
    {
        if (rootRect == null || rootRect.parent == null) return;
        float fit = LumiWorldUITheme.ComputeFitScale(rootRect.parent, out _);
        if (Mathf.Approximately(fit, lastAppliedScale)) return;

        lastAppliedScale = fit;
        rootRect.localScale = Vector3.one * fit;
        // Aligned cleanly level with the bottom Card Hand tray (y = 8..170 in 1280x720 design space)
        rootRect.anchoredPosition = new Vector2(96f * fit, 90f * fit);
    }

    private void UpdateVisuals()
    {
        RefreshPlaqueNumberText();

        int visibleCount = Mathf.Clamp(availableCharges, 0, MaxVisibleChargeIcons);
        bool canAffordExpansion = HexPlacementController.Instance == null || HexPlacementController.Instance.CanAffordNextExpansion();
        int nextCost = HexPlacementController.Instance != null ? HexPlacementController.Instance.GetNextExpansionCoinCost() : 0;

        // Resting top-right cluster pip
        if (clusterPipRect != null)
        {
            clusterPipRect.gameObject.SetActive(availableCharges > 0);
            if (clusterPipText != null)
                clusterPipText.text = availableCharges.ToString();
        }

        // Compute clean, mathematically non-overlapping upper-right radial arc angles
        // 0 deg = 12 o'clock (up), +90 deg = 3 o'clock (right) — never overlaps Card Deck!
        float radius = visibleCount >= 6 ? FanRadiusFull : FanRadiusNormal;
        float stepDeg = visibleCount <= 1 ? 0f : (visibleCount >= 6 ? 27.5f : 30f);
        float startDeg = visibleCount <= 1
            ? 28f
            : (visibleCount >= 6 ? -22f : Mathf.Lerp(26f, -15f, (visibleCount - 2f) / 3f));

        Color tokenTint = canAffordExpansion ? Color.white : new Color(0.96f, 0.76f, 0.74f, 0.90f);

        for (int i = 0; i < chargeSlots.Count; i++)
        {
            ChargeSlotView slot = chargeSlots[i];
            bool active = i < visibleCount;

            if (!active)
            {
                slot.GlowFx.activeCharge = false;
                slot.GlowFx.hovered = false;
                slot.GlowFx.placementMode = false;
                slot.SlotRect.gameObject.SetActive(false);
                continue;
            }

            float deg = startDeg + stepDeg * i;
            float rad = deg * Mathf.Deg2Rad;
            // Pointy-top radial outward offset: sin(deg) = X, cos(deg) = Y
            slot.TargetOffset = new Vector2(Mathf.Sin(rad) * radius, Mathf.Cos(rad) * radius);

            slot.Button.interactable = true;
            slot.GlowFx.activeCharge = true;
            slot.GlowFx.placementMode = isInPlacement && (activeSlotIndex == i || activeSlotIndex < 0);
            slot.TokenImage.color = tokenTint;

            if (slot.CostPillText != null)
            {
                if (isInPlacement && activeSlotIndex == i)
                {
                    slot.CostPillText.text = "Cancel";
                    slot.CostPillText.color = LumiWorldUITheme.Text;
                }
                else if (nextCost > 0)
                {
                    slot.CostPillText.text = $"{nextCost}c";
                    slot.CostPillText.color = canAffordExpansion ? CostAffordableInk : CostBlockedInk;
                }
                else
                {
                    slot.CostPillText.text = "Place";
                    slot.CostPillText.color = CostAffordableInk;
                }
            }
        }

        if (chargeOverflowText != null && availableCharges > MaxVisibleChargeIcons)
            chargeOverflowText.text = $"+{availableCharges - MaxVisibleChargeIcons}";
    }

    private void RefreshPlaqueNumberText()
    {
        if (plaqueScoreLabel == null) return;
        int shown = Mathf.RoundToInt(displayedScore);
        string text = $"{shown}<size=13><color=#756B60> / {activeThreshold}</color></size>";
        if (availableCharges > 0 && HexPlacementController.Instance != null)
        {
            int cost = HexPlacementController.Instance.GetNextExpansionCoinCost();
            if (cost > 0)
            {
                string costColor = HexPlacementController.Instance.CanAffordNextExpansion() ? "#487B34" : "#B8443A";
                text += $"<size=12><color={costColor}>  ·  {cost}c</color></size>";
            }
        }
        plaqueScoreLabel.text = text;
        if (plaqueRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(plaqueRect);
    }

    // =========================================================
    // SEPARATE HIT TARGETS: HARMONY MEDALLION vs HEX CLUSTERS
    // =========================================================

    private void OnHarmonyBadgeClicked()
    {
        TriggerCelebration(milestone: false);
        GameAudioManager.Instance?.PlayClick();

        if (AchievementUI.Instance != null)
        {
            AchievementUI.Instance.ToggleWindow();
        }
        else
        {
            var ach = FindAnyObjectByType<AchievementUI>(FindObjectsInactive.Include);
            if (ach != null) ach.ToggleWindow();
        }
    }

    private void OnTerrainChargeClicked(int slotIndex)
    {
        if (availableCharges <= 0) return;

        GameAudioManager.Instance?.PlayClick();
        frontMotesFx?.TriggerBurst(6);

        if (HexPlacementController.Instance != null)
        {
            if (HexPlacementController.Instance.IsInPlacementMode)
            {
                activeSlotIndex = -1;
                HexPlacementController.Instance.CancelPlacement();
            }
            else
            {
                activeSlotIndex = slotIndex;
                HexPlacementController.Instance.StartPlacement();
            }
        }

        UpdateVisuals();
    }

    // =========================================================
    // HUD CONSTRUCTION (100% VECTOR CAPSULES/HEX + CRISP SPRITES)
    // =========================================================

    private void BuildHarmonyBadgeUI()
    {
        Transform oldBg = transform.Find("Score_BG");
        if (oldBg != null) oldBg.gameObject.SetActive(false);
        if (scoreText != null) scoreText.enabled = false;
        Image legacy = GetComponent<Image>();
        if (legacy != null) legacy.enabled = false;

        for (int i = rootRect.childCount - 1; i >= 0; i--)
        {
            Transform child = rootRect.GetChild(i);
            if (child.name == "Score_BG" || (scoreText != null && child == scoreText.transform))
                continue;
            Destroy(child.gameObject);
        }

        coreEmblemSprite = LoadCrispSprite(CoreEmblemResourcePath) ?? LumiWorldUITheme.Art("H-01");
        clusterTokenSprite = LoadCrispSprite(ClusterTokenResourcePath) ?? LumiWorldUITheme.Art("H-01");

        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.zero;
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.sizeDelta = new Vector2(228f, 228f);

        // 1. Core Cluster Container centered at (0, 0)
        GameObject clusterGo = new GameObject("CoreCluster", typeof(RectTransform));
        coreClusterRect = (RectTransform)clusterGo.transform;
        coreClusterRect.SetParent(rootRect, false);
        coreClusterRect.anchorMin = coreClusterRect.anchorMax = new Vector2(0.5f, 0.5f);
        coreClusterRect.pivot = new Vector2(0.5f, 0.5f);
        coreClusterRect.anchoredPosition = Vector2.zero;
        coreClusterRect.sizeDelta = new Vector2(220f, 220f);

        // Transparent smart hover bridge covering core + upper-right fan arc (active ONLY while fan is open)
        BuildFanHoverBridge();

        // Ambient quiet warm halo behind medallion
        backHaloFx = new GameObject("AmbientHalo", typeof(RectTransform), typeof(HarmonySparkleOverlay)).GetComponent<HarmonySparkleOverlay>();
        backHaloFx.transform.SetParent(coreClusterRect, false);
        backHaloFx.rectTransform.sizeDelta = new Vector2(146f, 158f);
        backHaloFx.drawAmbientHalo = true;
        backHaloFx.raycastTarget = false;

        // 2. Six Radial Fan Hex Cluster Slots (behind core visual so they emerge cleanly from beneath!)
        BuildRadialHexFanSlots();

        // 3. Core Pointy-Top Warm Stone Medallion + Progress Rim + HarmonyCore_Emblem
        BuildCoreMedallion();

        // 4. Resting Top-Right Cluster Count Pip (Vector RoundedCapsuleGraphic)
        BuildClusterCountPip();

        // 5. Resting Top-Left Claimable Achievement Badge (Vector RoundedCapsuleGraphic)
        BuildAchievementBadge();

        // 6. Hover-Only Sleek Warm Stone Harmony Plaque (Vector RoundedCapsuleGraphic)
        BuildHoverWarmStonePlaque();

        // 7. Overflow "+N" Vector Pill at tail of fan when availableCharges > 6
        BuildOverflowPill();

        ApplyResponsiveScale();
        UpdateVisuals();
        RefreshAchievementBadge(notifyIfNew: false);
    }

    private void BuildFanHoverBridge()
    {
        GameObject bridgeGo = new GameObject("FanHoverBridge", typeof(RectTransform), typeof(Image));
        fanBridgeRect = (RectTransform)bridgeGo.transform;
        fanBridgeRect.SetParent(coreClusterRect, false);
        fanBridgeRect.anchorMin = fanBridgeRect.anchorMax = new Vector2(0.5f, 0.5f);
        fanBridgeRect.pivot = new Vector2(0.5f, 0.5f);
        // Covers the upper-right fan quadrant cleanly so moving cursor between core & tokens never collapses the fan
        fanBridgeRect.anchoredPosition = new Vector2(42f, 38f);
        fanBridgeRect.sizeDelta = new Vector2(246f, 234f);
        Image bridgeImg = bridgeGo.GetComponent<Image>();
        bridgeImg.color = Color.clear;
        bridgeImg.raycastTarget = true;

        EventTrigger trig = bridgeGo.AddComponent<EventTrigger>();
        AddTrigger(trig, EventTriggerType.PointerEnter, _ => { isBridgeHovered = true; });
        AddTrigger(trig, EventTriggerType.PointerExit, _ => { isBridgeHovered = false; });
        bridgeGo.SetActive(false);
    }

    private void BuildCoreMedallion()
    {
        GameObject coreGo = new GameObject("HarmonyMedallion", typeof(RectTransform), typeof(HarmonyMedallionShellGraphic), typeof(Button));
        coreVisualRect = (RectTransform)coreGo.transform;
        coreVisualRect.SetParent(coreClusterRect, false);
        coreVisualRect.anchorMin = coreVisualRect.anchorMax = new Vector2(0.5f, 0.5f);
        coreVisualRect.pivot = new Vector2(0.5f, 0.5f);
        coreVisualRect.anchoredPosition = Vector2.zero;
        // Exact regular pointy-top hexagon proportions: 112 / 128 = 0.875 ≈ sqrt(3)/2 (0.866)
        coreVisualRect.sizeDelta = new Vector2(114f, 128f);

        medallionShell = coreGo.GetComponent<HarmonyMedallionShellGraphic>();
        medallionShell.cornerRadius = 11f;
        medallionShell.borderWidth = 1.6f;
        medallionShell.innerInset = 11f;
        medallionShell.shadowAlpha = 0.24f;
        medallionShell.shadowDepth = 4.5f;
        medallionShell.shadowSpread = 7.5f;

        Button coreBtn = coreGo.GetComponent<Button>();
        coreBtn.targetGraphic = medallionShell;
        coreBtn.transition = Selectable.Transition.None;
        coreBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        coreBtn.onClick.AddListener(OnHarmonyBadgeClicked);

        // Pointy-top clockwise 12h Sage-to-Gold Progress Rim nestled cleanly along the bevel
        progressRimFx = new GameObject("HexProgressRim", typeof(RectTransform), typeof(HarmonyCrystalFx)).GetComponent<HarmonyCrystalFx>();
        progressRimFx.transform.SetParent(coreVisualRect, false);
        progressRimFx.rectTransform.sizeDelta = new Vector2(114f, 128f);
        progressRimFx.trackInset = 7.0f;
        progressRimFx.strokeHalfWidth = 2.5f;
        progressRimFx.cornerRadius = 9.0f;
        progressRimFx.raycastTarget = false;

        // Crisp Option 1A Botanical Sacred Hex Emblem (preserveAspect, zero stretch)
        coreEmblemImage = new GameObject("HarmonyCoreEmblem", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        coreEmblemImage.transform.SetParent(coreVisualRect, false);
        coreEmblemImage.rectTransform.anchorMin = coreEmblemImage.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        coreEmblemImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        coreEmblemImage.rectTransform.anchoredPosition = Vector2.zero;
        coreEmblemImage.rectTransform.sizeDelta = new Vector2(98f, 98f);
        coreEmblemImage.sprite = coreEmblemSprite;
        coreEmblemImage.preserveAspect = true;
        coreEmblemImage.raycastTarget = false;

        // Gentle warm sunlit pollen burst motes on Harmony gain / Milestone
        frontMotesFx = new GameObject("WarmPollenMotes", typeof(RectTransform), typeof(HarmonySparkleOverlay)).GetComponent<HarmonySparkleOverlay>();
        frontMotesFx.transform.SetParent(coreVisualRect, false);
        frontMotesFx.rectTransform.sizeDelta = new Vector2(126f, 136f);
        frontMotesFx.drawAmbientHalo = false;
        frontMotesFx.raycastTarget = false;

        EventTrigger trig = coreGo.AddComponent<EventTrigger>();
        AddTrigger(trig, EventTriggerType.PointerEnter, _ => SetCoreHovered(true));
        AddTrigger(trig, EventTriggerType.PointerExit, _ => SetCoreHovered(false));
    }

    private void BuildRadialHexFanSlots()
    {
        chargeSlots.Clear();

        for (int i = 0; i < MaxVisibleChargeIcons; i++)
        {
            int slotIdx = i;
            GameObject slotGo = new GameObject($"HexClusterSlot_{i + 1}", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button));
            RectTransform slotRt = (RectTransform)slotGo.transform;
            slotRt.SetParent(coreClusterRect, false);
            slotRt.anchorMin = slotRt.anchorMax = new Vector2(0.5f, 0.5f);
            slotRt.pivot = new Vector2(0.5f, 0.5f);
            slotRt.anchoredPosition = Vector2.zero;
            slotRt.sizeDelta = new Vector2(58f, 62f);

            CanvasGroup grp = slotGo.GetComponent<CanvasGroup>();
            grp.alpha = 0f;
            grp.interactable = false;
            grp.blocksRaycasts = false;

            Image hitImg = slotGo.GetComponent<Image>();
            hitImg.color = Color.clear;

            Button btn = slotGo.GetComponent<Button>();
            btn.targetGraphic = hitImg;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => OnTerrainChargeClicked(slotIdx));

            GameObject visualHolder = new GameObject("Visual", typeof(RectTransform));
            RectTransform visRt = (RectTransform)visualHolder.transform;
            visRt.SetParent(slotRt, false);
            visRt.anchorMin = visRt.anchorMax = new Vector2(0.5f, 0.5f);
            visRt.pivot = new Vector2(0.5f, 0.5f);
            visRt.sizeDelta = new Vector2(54f, 58f);

            HarmonyChargeGlowFx glow = new GameObject("HexShadowAndAura", typeof(RectTransform), typeof(HarmonyChargeGlowFx)).GetComponent<HarmonyChargeGlowFx>();
            glow.transform.SetParent(visRt, false);
            glow.rectTransform.sizeDelta = new Vector2(56f, 60f);
            glow.phaseOffset = 0.65f * i;
            glow.raycastTarget = false;

            Image tokenImg = new GameObject("HexClusterToken", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            tokenImg.transform.SetParent(visRt, false);
            tokenImg.rectTransform.anchorMin = tokenImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            tokenImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tokenImg.rectTransform.sizeDelta = new Vector2(52f, 52f);
            tokenImg.sprite = clusterTokenSprite;
            tokenImg.preserveAspect = true;
            tokenImg.raycastTarget = false;

            // Crisp hover/active vector price capsule floating cleanly underneath each token
            GameObject pillGo = new GameObject("CostPill", typeof(RectTransform), typeof(CanvasGroup), typeof(RoundedCapsuleGraphic));
            RectTransform pillRt = (RectTransform)pillGo.transform;
            pillRt.SetParent(slotRt, false);
            pillRt.anchorMin = pillRt.anchorMax = new Vector2(0.5f, 0.5f);
            pillRt.pivot = new Vector2(0.5f, 0.5f);
            pillRt.anchoredPosition = new Vector2(0f, -31f);
            pillRt.sizeDelta = new Vector2(48f, 20f);

            CanvasGroup pillGrp = pillGo.GetComponent<CanvasGroup>();
            pillGrp.alpha = 0f;
            pillGrp.interactable = false;
            pillGrp.blocksRaycasts = false;

            RoundedCapsuleGraphic pillBg = pillGo.GetComponent<RoundedCapsuleGraphic>();
            pillBg.ConfigurePill(LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, radius: 10f, fullCapsule: true, borderWidth: 1.1f, shadowAlpha: 0.16f, shadowDepth: 1.5f, shadowBlur: 3f);
            pillBg.raycastTarget = false;

            TextMeshProUGUI pillTxt = CreateDisplayTMP("CostText", pillRt, 10.5f, CostAffordableInk, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(pillTxt.rectTransform);
            pillTxt.text = "50c";

            EventTrigger trig = slotGo.AddComponent<EventTrigger>();
            AddTrigger(trig, EventTriggerType.PointerEnter, _ =>
            {
                if (!btn.interactable) return;
                hoveredSlotIndex = slotIdx;
                glow.hovered = true;
            });
            AddTrigger(trig, EventTriggerType.PointerExit, _ =>
            {
                if (hoveredSlotIndex == slotIdx) hoveredSlotIndex = -1;
                glow.hovered = false;
            });

            slotGo.SetActive(false);

            chargeSlots.Add(new ChargeSlotView
            {
                SlotRect = slotRt,
                VisualRect = visRt,
                Group = grp,
                Button = btn,
                TokenImage = tokenImg,
                GlowFx = glow,
                CostPillRect = pillRt,
                CostPillGroup = pillGrp,
                CostPillBg = pillBg,
                CostPillText = pillTxt
            });
        }
    }

    private void BuildClusterCountPip()
    {
        GameObject pipGo = new GameObject("ClusterCountPip", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
        clusterPipRect = (RectTransform)pipGo.transform;
        clusterPipRect.SetParent(coreVisualRect, false);
        clusterPipRect.anchorMin = clusterPipRect.anchorMax = new Vector2(0.5f, 0.5f);
        clusterPipRect.pivot = new Vector2(0.5f, 0.5f);
        clusterPipRect.sizeDelta = new Vector2(44f, 24f);
        clusterPipRect.anchoredPosition = new Vector2(42f, 44f);

        RoundedCapsuleGraphic bg = pipGo.GetComponent<RoundedCapsuleGraphic>();
        bg.ConfigurePill(SagePillFill, WarmIvoryBorder, radius: 12f, fullCapsule: true, borderWidth: 1.8f, shadowAlpha: 0.22f, shadowDepth: 2f, shadowBlur: 4f);
        bg.raycastTarget = false;

        // Crisp mini HexCluster_Token icon inside pip (avoids missing Unicode glyph □ in TMP!)
        Image miniIcon = new GameObject("MiniHexIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        miniIcon.transform.SetParent(clusterPipRect, false);
        miniIcon.rectTransform.anchorMin = miniIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        miniIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        miniIcon.rectTransform.anchoredPosition = new Vector2(13f, 0f);
        miniIcon.rectTransform.sizeDelta = new Vector2(15f, 15f);
        miniIcon.sprite = clusterTokenSprite;
        miniIcon.preserveAspect = true;
        miniIcon.raycastTarget = false;

        clusterPipText = CreateDisplayTMP("Count", clusterPipRect, 12f, Color.white, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
        RectTransform txtRt = clusterPipText.rectTransform;
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(18f, 0f);
        txtRt.offsetMax = new Vector2(-4f, 0f);
        clusterPipText.text = "1";

        clusterPipRect.gameObject.SetActive(false);
    }

    private void BuildAchievementBadge()
    {
        GameObject badgeGo = new GameObject("AchievementClaimBadge", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
        achievementBadgeRect = (RectTransform)badgeGo.transform;
        achievementBadgeRect.SetParent(coreVisualRect, false);
        achievementBadgeRect.anchorMin = achievementBadgeRect.anchorMax = new Vector2(0.5f, 0.5f);
        achievementBadgeRect.pivot = new Vector2(0.5f, 0.5f);
        achievementBadgeRect.sizeDelta = new Vector2(26f, 24f);
        achievementBadgeRect.anchoredPosition = new Vector2(-42f, 44f);

        RoundedCapsuleGraphic bg = badgeGo.GetComponent<RoundedCapsuleGraphic>();
        bg.ConfigurePill(CoralBadgeFill, WarmIvoryBorder, radius: 12f, fullCapsule: true, borderWidth: 1.8f, shadowAlpha: 0.22f, shadowDepth: 2f, shadowBlur: 4f);
        bg.raycastTarget = false;

        achievementBadgeText = CreateDisplayTMP("Count", achievementBadgeRect, 11.5f, Color.white, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(achievementBadgeText.rectTransform);
        achievementBadgeText.text = "1";
        achievementBadgeRect.gameObject.SetActive(false);
    }

    private void BuildHoverWarmStonePlaque()
    {
        // Resolution-independent vector Warm Stone capsule gliding smoothly above the medallion on hover
        GameObject plaqueGo = new GameObject("HarmonyWarmStonePlaque", typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(CanvasGroup));
        plaqueRect = (RectTransform)plaqueGo.transform;
        plaqueRect.SetParent(rootRect, false);
        plaqueRect.anchorMin = plaqueRect.anchorMax = new Vector2(0.5f, 0.5f);
        plaqueRect.pivot = new Vector2(0.5f, 0.5f);
        plaqueRect.anchoredPosition = new Vector2(0f, PlaqueHoverYNoCharges - PlaqueSlideDistance);
        plaqueRect.sizeDelta = new Vector2(160f, 36f);

        RoundedCapsuleGraphic plaqueBg = plaqueGo.GetComponent<RoundedCapsuleGraphic>();
        plaqueBg.ConfigurePill(LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, radius: 18f, fullCapsule: true, borderWidth: 1.4f, shadowAlpha: 0.18f, shadowDepth: 3f, shadowBlur: 6f);
        plaqueBg.raycastTarget = false;

        plaqueGroup = plaqueGo.GetComponent<CanvasGroup>();
        plaqueGroup.alpha = 0f;
        plaqueGroup.interactable = false;
        plaqueGroup.blocksRaycasts = false;

        HorizontalLayoutGroup hlg = plaqueGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(14, 16, 0, 0);
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        ContentSizeFitter csf = plaqueGo.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        // 1. Subtle botanical sage diamond pip
        GameObject pipWrap = new GameObject("PipWrap", typeof(RectTransform), typeof(LayoutElement));
        pipWrap.transform.SetParent(plaqueRect, false);
        LayoutElement pipLe = pipWrap.GetComponent<LayoutElement>();
        pipLe.minWidth = 8f;
        pipLe.preferredWidth = 8f;
        pipLe.preferredHeight = 20f;

        GameObject pipDot = new GameObject("HarmonyPip", typeof(RectTransform), typeof(Image));
        RectTransform pipRt = (RectTransform)pipDot.transform;
        pipRt.SetParent(pipWrap.transform, false);
        pipRt.anchorMin = pipRt.anchorMax = new Vector2(0.5f, 0.5f);
        pipRt.pivot = new Vector2(0.5f, 0.5f);
        pipRt.sizeDelta = new Vector2(7f, 7f);
        pipRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image pipImg = pipDot.GetComponent<Image>();
        pipImg.color = SagePillFill;
        pipImg.raycastTarget = false;

        // 2. Tracked uppercase HARMONY caption
        TextMeshProUGUI caption = CreateDisplayTMP(
            "Caption", plaqueRect, 10f, LumiWorldUITheme.Muted,
            LumiWorldUITheme.DisplayRegular, TextAlignmentOptions.MidlineLeft);
        caption.characterSpacing = 6.5f;
        caption.text = "HARMONY";
        caption.rectTransform.sizeDelta = new Vector2(60f, 24f);
        LayoutElement capLe = caption.gameObject.AddComponent<LayoutElement>();
        capLe.preferredHeight = 24f;

        // 3. Hairline warm-stone vertical divider
        GameObject divGo = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        divGo.transform.SetParent(plaqueRect, false);
        divGo.GetComponent<RectTransform>().sizeDelta = new Vector2(1.2f, 15f);
        Image divImg = divGo.GetComponent<Image>();
        divImg.color = LumiWorldUITheme.Edge;
        divImg.raycastTarget = false;
        LayoutElement divLe = divGo.GetComponent<LayoutElement>();
        divLe.minWidth = 1.2f;
        divLe.preferredWidth = 1.2f;
        divLe.preferredHeight = 15f;

        // 4. Sculpted Harmony Score in Philosopher Bold
        plaqueScoreLabel = CreateDisplayTMP(
            "ScoreValue", plaqueRect, 19f, LumiWorldUITheme.Text,
            LumiWorldUITheme.Display, TextAlignmentOptions.MidlineLeft);
        plaqueScoreRect = plaqueScoreLabel.rectTransform;
        plaqueScoreRect.sizeDelta = new Vector2(58f, 28f);
        LayoutElement scoreLe = plaqueScoreLabel.gameObject.AddComponent<LayoutElement>();
        scoreLe.preferredHeight = 28f;
        plaqueScoreLabel.text = "0 / 10";
    }

    private void BuildOverflowPill()
    {
        GameObject overGo = new GameObject("ChargeOverflowPill", typeof(RectTransform), typeof(CanvasGroup), typeof(RoundedCapsuleGraphic), typeof(Button));
        chargeOverflowPill = (RectTransform)overGo.transform;
        chargeOverflowPill.SetParent(coreClusterRect, false);
        chargeOverflowPill.anchorMin = chargeOverflowPill.anchorMax = new Vector2(0.5f, 0.5f);
        chargeOverflowPill.pivot = new Vector2(0.5f, 0.5f);
        chargeOverflowPill.sizeDelta = new Vector2(40f, 24f);
        chargeOverflowPill.anchoredPosition = new Vector2(88f, -76f);

        chargeOverflowGroup = overGo.GetComponent<CanvasGroup>();
        chargeOverflowGroup.alpha = 0f;
        chargeOverflowGroup.interactable = false;
        chargeOverflowGroup.blocksRaycasts = false;

        RoundedCapsuleGraphic overBg = overGo.GetComponent<RoundedCapsuleGraphic>();
        overBg.ConfigurePill(LumiWorldUITheme.Primary, WarmIvoryBorder, radius: 12f, fullCapsule: true, borderWidth: 1.5f, shadowAlpha: 0.20f, shadowDepth: 2f, shadowBlur: 4f);

        Button overBtn = overGo.GetComponent<Button>();
        overBtn.targetGraphic = overBg;
        overBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        overBtn.onClick.AddListener(() => OnTerrainChargeClicked(0));

        chargeOverflowText = CreateDisplayTMP("OverflowText", chargeOverflowPill, 11.5f, Color.white, LumiWorldUITheme.Heading, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(chargeOverflowText.rectTransform);
        chargeOverflowText.text = "+1";

        EventTrigger trig = overGo.AddComponent<EventTrigger>();
        AddTrigger(trig, EventTriggerType.PointerEnter, _ => { isOverflowHovered = true; });
        AddTrigger(trig, EventTriggerType.PointerExit, _ => { isOverflowHovered = false; });

        chargeOverflowPill.gameObject.SetActive(false);
    }

    private void SetCoreHovered(bool hovered)
    {
        isCoreHovered = hovered;
        if (progressRimFx != null) progressRimFx.hovered = hovered;
        if (backHaloFx != null) backHaloFx.hovered = hovered;
        if (frontMotesFx != null) frontMotesFx.hovered = hovered;
    }

    private static Sprite LoadCrispSprite(string resourcePath)
    {
        Sprite sprite = Resources.Load<Sprite>(resourcePath);
        if (sprite != null)
            return sprite;

        Texture2D tex = Resources.Load<Texture2D>(resourcePath);
        if (tex == null)
            return null;

        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
    }

    private static float SmoothStep(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOutBack(float t, float overshoot)
    {
        t = Mathf.Clamp01(t);
        float inv = t - 1f;
        return 1f + inv * inv * ((overshoot + 1f) * inv + overshoot);
    }

    private static void AddTrigger(EventTrigger trigger, EventTriggerType eventType, UnityEngine.Events.UnityAction<BaseEventData> callback)
    {
        var entry = new EventTrigger.Entry { eventID = eventType };
        entry.callback.AddListener(callback);
        trigger.triggers.Add(entry);
    }

    private static TextMeshProUGUI CreateDisplayTMP(
        string name,
        RectTransform parent,
        float fontSize,
        Color color,
        TMP_FontAsset fontAsset,
        TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = fontAsset != null ? fontAsset : LumiWorldUITheme.Heading;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }
}
