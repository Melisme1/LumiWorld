using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>
/// Cozy 4-beat celebration & tension ceremony overlay for Creature Card Rank Enhancement:
/// Beat 1 (0.00-0.52s): Fodder cards arc inward & merge into the target card.
/// Beat 2 (0.52-1.12s): Charge glow, sunburst spin, diagonal sheen sweep & subtle tremor.
/// Beat 3 (1.12-1.65s): Climax reveal — 3D card flip & starburst confetti on Rank Up, or safe recoil + ash puff on Fail.
/// Beat 4 (1.65s+): Settle with clear Rank summary & Continue button (tap during charge to fast-forward to Reveal).
/// </summary>
public sealed class RankEnhancementEffectOverlay : MonoBehaviour
{
    public struct Request
    {
        public string CreatureName;
        public string SpeciesId;
        public CreatureQualityRank OldRank;
        public CreatureQualityRank NewRank;
        public float SuccessChancePct;
        public bool Succeeded;
        public Sprite CardSprite;
        public Sprite CutoutSprite;
        public List<Sprite> FodderSprites;
        public Action OnDismissed;
    }

    private sealed class ActiveParticle
    {
        public RectTransform Rect;
        public Image Img;
        public Vector2 Velocity;
        public float Gravity;
        public float Drag;
        public float SpinSpeed;
        public float Age;
        public float Lifetime;
        public float BaseScale;
        public Color BaseColor;
    }

    private sealed class FodderOrbiter
    {
        public RectTransform Rect;
        public Vector2 StartPos;
        public Vector2 ControlPos;
        public float Delay;
        public float Duration;
        public bool Impacted;
    }

    private const float AbsorptionDuration = 0.52f;
    private const float ChargeDuration = 0.60f;
    private const float RevealFlipHalf = 0.11f;
    private const float RevealSettleTime = 1.62f;

    private RectTransform rootRect;
    private Image backdropImg;
    private RectTransform stageRect;

    // Aura & rings behind target card
    private Image radialAuraImg;
    private Image sunburstImg;
    private Image chargeRingBgImg;
    private Image chargeRingFillImg;
    private Image shockwaveRingA;
    private Image shockwaveRingB;

    // Target card rig
    private RectTransform cardPivotRect;
    private RoundedCapsuleGraphic cardSurface;
    private RoundedCapsuleGraphic cardPortraitBg;
    private Image cardImageView;
    private Image cardSheenImg;
    private Image cardFlashImg;
    private TextMeshProUGUI cardNameText;
    private RoundedCapsuleGraphic cardRankBadge;
    private readonly List<Image> cardRankStars = new List<Image>(5);
    private CanvasGroup rollChanceCg;
    private TextMeshProUGUI rollChanceText;

    // Layers for particles & orbiting fodders
    private RectTransform fodderLayerRect;
    private RectTransform particleLayerRect;

    // Outcome sheet & footer controls
    private RectTransform resultBannerRect;
    private CanvasGroup resultBannerCg;
    private RoundedCapsuleGraphic resultSheetBg;
    private TextMeshProUGUI resultTitleText;
    private RoundedCapsuleGraphic resultOldStarsBg;
    private readonly List<Image> resultOldStars = new List<Image>(5);
    private Image resultArrowImg;
    private RoundedCapsuleGraphic resultNewStarsBg;
    private readonly List<Image> resultNewStars = new List<Image>(5);
    private TextMeshProUGUI resultSubText;
    private Button continueBtn;
    private CanvasGroup continueBtnCg;
    private TextMeshProUGUI tapHintText;

    private Coroutine ceremonyRoutine;
    private Request currentRequest;
    private bool skipRequested;
    private bool canSkipToReveal;
    private bool canDismiss;
    private bool closing;

    private readonly List<ActiveParticle> particles = new List<ActiveParticle>(48);
    private readonly List<GameObject> tempFodderObjs = new List<GameObject>(8);

    // Cached procedural sprites & audio clips
    private static Sprite s_GlowSprite;
    private static Sprite s_SunburstSprite;
    private static Sprite s_RingSprite;
    private static Sprite s_StarSprite;
    private static Sprite s_DiamondSprite;
    private static Sprite s_SheenSprite;

    private static AudioClip[] s_AbsorbChimes;
    private static AudioClip s_ChargeSwellClip;
    private static AudioClip s_SuccessFanfareClip;
    private static AudioClip s_FailSoftClip;

    public bool IsPlaying => gameObject.activeSelf && !closing;

    public static RankEnhancementEffectOverlay Create(RectTransform parent)
    {
        GameObject go = new GameObject("P06_EnhanceCeremonyOverlay", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var overlay = go.AddComponent<RankEnhancementEffectOverlay>();
        overlay.BuildVisualTree(rt);
        go.SetActive(false);
        return overlay;
    }

    public void Play(Request request)
    {
        if (rootRect == null) return;

        StopCeremonyCleanup();
        currentRequest = request;
        skipRequested = false;
        canSkipToReveal = false;
        canDismiss = false;
        closing = false;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        ceremonyRoutine = StartCoroutine(RunCeremonyRoutine());
    }

    public void DismissImmediate()
    {
        StopCeremonyCleanup();
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        StopCeremonyCleanup();
    }

    private void BuildVisualTree(RectTransform root)
    {
        rootRect = root;
        EnsureProceduralAssets();

        // Dim clickable backdrop (tap to speed up or dismiss once settled)
        GameObject bdObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        bdObj.transform.SetParent(root, false);
        RectTransform bdRect = bdObj.GetComponent<RectTransform>();
        Stretch(bdRect);
        backdropImg = bdObj.GetComponent<Image>();
        backdropImg.color = new Color(0.08f, 0.07f, 0.06f, 0f);
        Button bdBtn = bdObj.GetComponent<Button>();
        bdBtn.transition = Selectable.Transition.None;
        bdBtn.onClick.AddListener(OnBackdropOrContinueClicked);

        // Centered stage box (keeps geometry predictable across 16:9 / ultra-wide)
        GameObject stageObj = new GameObject("CeremonyStage", typeof(RectTransform));
        stageObj.transform.SetParent(root, false);
        stageRect = stageObj.GetComponent<RectTransform>();
        stageRect.anchorMin = stageRect.anchorMax = stageRect.pivot = new Vector2(0.5f, 0.5f);
        stageRect.anchoredPosition = new Vector2(0f, 10f);
        stageRect.sizeDelta = new Vector2(560f, 560f);

        // Soft radial glow behind card
        radialAuraImg = CreateFxImage(stageRect, "RadialAura", s_GlowSprite, new Vector2(0f, 82f), new Vector2(490f, 490f), Color.clear);

        // Rotating sunburst rays behind card
        sunburstImg = CreateFxImage(stageRect, "SunburstRays", s_SunburstSprite, new Vector2(0f, 82f), new Vector2(460f, 460f), Color.clear);

        // Charge halo progress ring
        chargeRingBgImg = CreateFxImage(stageRect, "ChargeRingBg", s_RingSprite, new Vector2(0f, 82f), new Vector2(326f, 326f), Color.clear);
        chargeRingFillImg = CreateFxImage(stageRect, "ChargeRingFill", s_RingSprite, new Vector2(0f, 82f), new Vector2(326f, 326f), Color.clear);
        chargeRingFillImg.type = Image.Type.Filled;
        chargeRingFillImg.fillMethod = Image.FillMethod.Radial360;
        chargeRingFillImg.fillOrigin = (int)Image.Origin360.Top;
        chargeRingFillImg.fillClockwise = true;
        chargeRingFillImg.fillAmount = 0f;

        // Expanding reveal shockwave rings
        shockwaveRingA = CreateFxImage(stageRect, "ShockwaveA", s_RingSprite, new Vector2(0f, 82f), new Vector2(214f, 214f), Color.clear);
        shockwaveRingB = CreateFxImage(stageRect, "ShockwaveB", s_RingSprite, new Vector2(0f, 82f), new Vector2(214f, 214f), Color.clear);

        // Particle layer (under & around sheet)
        GameObject pLayerObj = new GameObject("ParticleLayer", typeof(RectTransform));
        pLayerObj.transform.SetParent(stageRect, false);
        particleLayerRect = pLayerObj.GetComponent<RectTransform>();
        Stretch(particleLayerRect);

        // Main Creature Card Pivot
        GameObject pivotObj = new GameObject("CardPivot", typeof(RectTransform));
        pivotObj.transform.SetParent(stageRect, false);
        cardPivotRect = pivotObj.GetComponent<RectTransform>();
        cardPivotRect.anchorMin = cardPivotRect.anchorMax = cardPivotRect.pivot = new Vector2(0.5f, 0.5f);
        cardPivotRect.anchoredPosition = new Vector2(0f, 82f);
        cardPivotRect.sizeDelta = new Vector2(212f, 282f);

        cardSurface = LumiWorldUITheme.CreateVectorSurface(
            cardPivotRect,
            "CardBody",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 20f,
            borderThickness: 2f,
            shadowDepth: 6f,
            shadowAlpha: 0.22f,
            fullCapsule: false,
            raycastTarget: false);
        Stretch(cardSurface.rectTransform);

        // Inner art well
        var artWell = LumiWorldUITheme.CreateVectorSurface(
            cardSurface.rectTransform,
            "ArtWell",
            LumiWorldUITheme.Well,
            LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: false);
        artWell.rectTransform.anchorMin = artWell.rectTransform.anchorMax = artWell.rectTransform.pivot = new Vector2(0.5f, 1f);
        artWell.rectTransform.anchoredPosition = new Vector2(0f, -14f);
        artWell.rectTransform.sizeDelta = new Vector2(182f, 182f);
        cardPortraitBg = artWell;

        // Clip sheen & art nicely inside well with RectMask2D
        artWell.gameObject.AddComponent<RectMask2D>();

        GameObject artImgObj = new GameObject("CreatureArt", typeof(RectTransform), typeof(Image));
        artImgObj.transform.SetParent(artWell.rectTransform, false);
        RectTransform artRt = artImgObj.GetComponent<RectTransform>();
        artRt.anchorMin = new Vector2(0.08f, 0.08f);
        artRt.anchorMax = new Vector2(0.92f, 0.92f);
        artRt.offsetMin = Vector2.zero;
        artRt.offsetMax = Vector2.zero;
        cardImageView = artImgObj.GetComponent<Image>();
        cardImageView.preserveAspect = true;
        cardImageView.raycastTarget = false;

        // Diagonal light sweep over card well
        cardSheenImg = CreateFxImage(artWell.rectTransform, "SheenBar", s_SheenSprite, new Vector2(-200f, 0f), new Vector2(96f, 260f), new Color(1f, 0.98f, 0.88f, 0f));
        cardSheenImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, -24f);

        // Card Name (consistent Nunito-ExtraBold Heading font — no mixed Display serif)
        cardNameText = LumiWorldUITheme.CreateLabel(
            cardSurface.rectTransform,
            "CardName",
            "Creature",
            17.5f,
            LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.Center);
        cardNameText.rectTransform.anchorMin = cardNameText.rectTransform.anchorMax = cardNameText.rectTransform.pivot = new Vector2(0.5f, 0f);
        cardNameText.rectTransform.anchoredPosition = new Vector2(0f, 48f);
        cardNameText.rectTransform.sizeDelta = new Vector2(186f, 24f);

        // 5-Star Rank Pill inside card
        cardRankBadge = LumiWorldUITheme.CreateVectorSurface(
            cardSurface.rectTransform,
            "CardRankBadge",
            LumiWorldUITheme.Well,
            LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        cardRankBadge.rectTransform.anchorMin = cardRankBadge.rectTransform.anchorMax = cardRankBadge.rectTransform.pivot = new Vector2(0.5f, 0f);
        cardRankBadge.rectTransform.anchoredPosition = new Vector2(0f, 15f);
        cardRankBadge.rectTransform.sizeDelta = new Vector2(126f, 28f);
        PopulateStarRow(cardRankBadge.rectTransform, cardRankStars, starSize: 15f, spacing: 4f);

        // Card impact flash overlay (clipped cleanly inside card bounds)
        GameObject flashObj = new GameObject("CardFlash", typeof(RectTransform), typeof(Image));
        flashObj.transform.SetParent(cardSurface.rectTransform, false);
        Stretch(flashObj.GetComponent<RectTransform>());
        cardFlashImg = flashObj.GetComponent<Image>();
        cardFlashImg.sprite = s_GlowSprite;
        cardFlashImg.color = Color.clear;
        cardFlashImg.raycastTarget = false;

        // Cozy Warm Stone Pill above card during charge
        var chanceBg = LumiWorldUITheme.CreateVectorSurface(
            stageRect,
            "RollChancePill",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.3f,
            shadowDepth: 2f,
            shadowAlpha: 0.14f,
            fullCapsule: true,
            raycastTarget: false);
        chanceBg.rectTransform.anchorMin = chanceBg.rectTransform.anchorMax = chanceBg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        chanceBg.rectTransform.anchoredPosition = new Vector2(0f, 248f);
        chanceBg.rectTransform.sizeDelta = new Vector2(180f, 28f);
        rollChanceCg = chanceBg.gameObject.AddComponent<CanvasGroup>();
        rollChanceCg.alpha = 0f;

        rollChanceText = LumiWorldUITheme.CreateLabel(
            chanceBg.rectTransform,
            "RollChanceText",
            "Chance: 50%",
            12.5f,
            LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.Center);
        Stretch(rollChanceText.rectTransform);

        // Orbiting fodder cards layer (above card during Beat 1)
        GameObject fLayerObj = new GameObject("FodderLayer", typeof(RectTransform));
        fLayerObj.transform.SetParent(stageRect, false);
        fodderLayerRect = fLayerObj.GetComponent<RectTransform>();
        Stretch(fodderLayerRect);

        // Cozy Warm Stone Result Sheet below card (matches LumiWorld card language)
        resultSheetBg = LumiWorldUITheme.CreateVectorSurface(
            stageRect,
            "ResultBanner",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: 20f,
            borderThickness: 1.6f,
            shadowDepth: 5f,
            shadowAlpha: 0.22f,
            fullCapsule: false,
            raycastTarget: false);
        resultBannerRect = resultSheetBg.rectTransform;
        resultBannerRect.anchorMin = resultBannerRect.anchorMax = resultBannerRect.pivot = new Vector2(0.5f, 0.5f);
        resultBannerRect.anchoredPosition = new Vector2(0f, -148f);
        resultBannerRect.sizeDelta = new Vector2(368f, 124f);
        resultBannerCg = resultSheetBg.gameObject.AddComponent<CanvasGroup>();
        resultBannerCg.alpha = 0f;

        resultTitleText = LumiWorldUITheme.CreateLabel(
            resultBannerRect,
            "ResultTitle",
            "Rank Enhanced",
            18.5f,
            LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.Center);
        resultTitleText.rectTransform.anchorMin = resultTitleText.rectTransform.anchorMax = resultTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
        resultTitleText.rectTransform.anchoredPosition = new Vector2(0f, -12f);
        resultTitleText.rectTransform.sizeDelta = new Vector2(336f, 26f);

        // Star Transition Row inside Result Sheet
        GameObject starRowObj = new GameObject("StarTransitionRow", typeof(RectTransform));
        starRowObj.transform.SetParent(resultBannerRect, false);
        RectTransform starRowRt = starRowObj.GetComponent<RectTransform>();
        starRowRt.anchorMin = starRowRt.anchorMax = starRowRt.pivot = new Vector2(0.5f, 1f);
        starRowRt.anchoredPosition = new Vector2(0f, -44f);
        starRowRt.sizeDelta = new Vector2(320f, 32f);

        resultOldStarsBg = LumiWorldUITheme.CreateVectorSurface(
            starRowRt,
            "OldStarsPill",
            LumiWorldUITheme.Surface,
            LumiWorldUITheme.Edge,
            radius: 15f,
            borderThickness: 1.3f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        resultOldStarsBg.rectTransform.anchorMin = resultOldStarsBg.rectTransform.anchorMax = resultOldStarsBg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        resultOldStarsBg.rectTransform.anchoredPosition = new Vector2(-74f, 0f);
        resultOldStarsBg.rectTransform.sizeDelta = new Vector2(114f, 30f);
        PopulateStarRow(resultOldStarsBg.rectTransform, resultOldStars, starSize: 13.5f, spacing: 3.5f);

        GameObject arrowObj = new GameObject("TransitionArrow", typeof(RectTransform), typeof(Image));
        arrowObj.transform.SetParent(starRowRt, false);
        RectTransform arrowRt = arrowObj.GetComponent<RectTransform>();
        arrowRt.anchorMin = arrowRt.anchorMax = arrowRt.pivot = new Vector2(0.5f, 0.5f);
        arrowRt.anchoredPosition = Vector2.zero;
        arrowRt.sizeDelta = new Vector2(18f, 18f);
        resultArrowImg = arrowObj.GetComponent<Image>();
        resultArrowImg.sprite = LumiWorldUITheme.GetRightArrowSprite();
        resultArrowImg.preserveAspect = true;
        resultArrowImg.color = new Color(0.84f, 0.54f, 0.14f, 1f);
        resultArrowImg.raycastTarget = false;

        resultNewStarsBg = LumiWorldUITheme.CreateVectorSurface(
            starRowRt,
            "NewStarsPill",
            new Color(1f, 0.98f, 0.92f, 1f),
            new Color(0.86f, 0.62f, 0.20f, 1f),
            radius: 15f,
            borderThickness: 1.6f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        resultNewStarsBg.rectTransform.anchorMin = resultNewStarsBg.rectTransform.anchorMax = resultNewStarsBg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        resultNewStarsBg.rectTransform.anchoredPosition = new Vector2(74f, 0f);
        resultNewStarsBg.rectTransform.sizeDelta = new Vector2(114f, 30f);
        PopulateStarRow(resultNewStarsBg.rectTransform, resultNewStars, starSize: 13.5f, spacing: 3.5f);

        resultSubText = LumiWorldUITheme.CreateLabel(
            resultBannerRect,
            "ResultSub",
            "Care reset to 0",
            12.2f,
            LumiWorldUITheme.Muted,
            headingFont: false,
            align: TextAlignmentOptions.Center);
        resultSubText.fontStyle = FontStyles.Normal;
        resultSubText.rectTransform.anchorMin = resultSubText.rectTransform.anchorMax = resultSubText.rectTransform.pivot = new Vector2(0.5f, 1f);
        resultSubText.rectTransform.anchoredPosition = new Vector2(0f, -86f);
        resultSubText.rectTransform.sizeDelta = new Vector2(336f, 22f);

        // Continue Button
        continueBtn = LumiWorldUITheme.CreatePillButton(
            stageRect,
            "CeremonyContinueBtn",
            "Continue",
            null,
            primary: true,
            fontSize: 15f,
            onClick: OnBackdropOrContinueClicked,
            out _,
            out _,
            out _,
            radius: 22);
        RectTransform cbRt = continueBtn.GetComponent<RectTransform>();
        cbRt.anchorMin = cbRt.anchorMax = cbRt.pivot = new Vector2(0.5f, 0.5f);
        cbRt.anchoredPosition = new Vector2(0f, -242f);
        cbRt.sizeDelta = new Vector2(188f, 42f);
        LumiWorldUITheme.SetPillButtonColors(continueBtn, LumiWorldUITheme.Primary, LumiWorldUITheme.Edge, Color.white, 22);
        continueBtn.gameObject.AddComponent<DialogButtonJuice>();
        continueBtnCg = continueBtn.gameObject.AddComponent<CanvasGroup>();
        continueBtnCg.alpha = 0f;
        continueBtn.interactable = false;

        tapHintText = LumiWorldUITheme.CreateLabel(
            stageRect,
            "TapHint",
            "Tap anywhere to skip",
            11.5f,
            new Color(0.95f, 0.92f, 0.87f, 0.80f),
            headingFont: false,
            align: TextAlignmentOptions.Center);
        tapHintText.rectTransform.anchorMin = tapHintText.rectTransform.anchorMax = tapHintText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        tapHintText.rectTransform.anchoredPosition = new Vector2(0f, -242f);
        tapHintText.rectTransform.sizeDelta = new Vector2(280f, 22f);
    }

    private IEnumerator RunCeremonyRoutine()
    {
        // Configure initial visual state (old rank before reveal)
        ApplyCardAppearance(currentRequest.OldRank, isPostReveal: false);
        cardNameText.text = string.IsNullOrEmpty(currentRequest.CreatureName) ? "Creature" : currentRequest.CreatureName;
        rollChanceText.text = $"Chance · {currentRequest.SuccessChancePct:0.#}%";
        rollChanceCg.alpha = 0f;

        Sprite heroSprite = currentRequest.CutoutSprite != null ? currentRequest.CutoutSprite : currentRequest.CardSprite;
        cardImageView.sprite = heroSprite;
        cardImageView.enabled = heroSprite != null;
        cardImageView.color = Color.white;

        cardPivotRect.anchoredPosition = new Vector2(0f, 82f);
        cardPivotRect.localScale = Vector3.one * 0.78f;
        cardPivotRect.localRotation = Quaternion.identity;

        radialAuraImg.color = Color.clear;
        sunburstImg.color = Color.clear;
        sunburstImg.rectTransform.localRotation = Quaternion.identity;
        chargeRingBgImg.color = Color.clear;
        chargeRingFillImg.color = Color.clear;
        chargeRingFillImg.fillAmount = 0f;
        shockwaveRingA.color = Color.clear;
        shockwaveRingB.color = Color.clear;
        cardFlashImg.color = Color.clear;
        cardSheenImg.color = Color.clear;

        resultBannerCg.alpha = 0f;
        resultBannerRect.anchoredPosition = new Vector2(0f, -148f);
        continueBtnCg.alpha = 0f;
        continueBtn.interactable = false;
        tapHintText.gameObject.SetActive(true);
        tapHintText.text = "Tap anywhere to skip";

        // Spawn fodder miniature cards for Beat 1 convergence
        List<FodderOrbiter> orbiters = SpawnFodderOrbiters(currentRequest.FodderSprites);

        // Backdrop fade-in + card pop-in + Beat 1 & Beat 2
        float elapsed = 0f;
        float punchDecay = 0f;
        bool chargeSfxPlayed = false;
        bool sheenTriggered = false;
        float preRevealEnd = AbsorptionDuration + ChargeDuration;

        while (elapsed < preRevealEnd)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            if (elapsed > 0.25f) canSkipToReveal = true;

            if (skipRequested)
            {
                // Snap remaining orbiters cleanly & jump straight to Beat 3 Reveal
                for (int i = 0; i < tempFodderObjs.Count; i++)
                {
                    if (tempFodderObjs[i] != null) tempFodderObjs[i].SetActive(false);
                }
                break;
            }

            float introT = Mathf.Clamp01(elapsed / 0.22f);
            backdropImg.color = new Color(0.16f, 0.14f, 0.12f, Mathf.Lerp(0f, 0.72f, introT));
            rollChanceCg.alpha = Mathf.Clamp01(elapsed / 0.24f);

            // Beat 1: Fodder convergence (0 -> 0.52s)
            Vector2 cardCenter = new Vector2(0f, 82f);
            for (int i = 0; i < orbiters.Count; i++)
            {
                FodderOrbiter orb = orbiters[i];
                if (orb.Impacted || orb.Rect == null) continue;

                float localT = (elapsed - orb.Delay) / orb.Duration;
                if (localT < 0f)
                {
                    orb.Rect.anchoredPosition = orb.StartPos;
                    orb.Rect.localScale = Vector3.one * Mathf.Clamp01(elapsed / 0.14f);
                }
                else if (localT < 1f)
                {
                    float ease = localT * localT * (2.2f - 1.2f * localT);
                    Vector2 p = EvalQuadraticBezier(orb.StartPos, orb.ControlPos, cardCenter, ease);
                    orb.Rect.anchoredPosition = p;
                    orb.Rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.32f, ease);
                    orb.Rect.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, 18f, ease));
                }
                else
                {
                    orb.Impacted = true;
                    orb.Rect.gameObject.SetActive(false);
                    punchDecay = 1f;
                    SpawnBurstParticles(cardCenter, 3, new Color(1f, 0.84f, 0.42f, 1f), 75f, 140f, 0.35f, 0.55f);
                    PlayAbsorbNote(i);
                }
            }

            punchDecay = Mathf.Max(0f, punchDecay - dt * 5.2f);
            float chargeElapsed = Mathf.Max(0f, elapsed - AbsorptionDuration);
            float chargeNorm = Mathf.Clamp01(chargeElapsed / ChargeDuration);

            if (chargeElapsed > 0.02f && !chargeSfxPlayed)
            {
                chargeSfxPlayed = true;
                GameAudioManager.Instance?.PlayOneShotClip(GetOrCreateChargeSwellClip(), 0.7f);
            }

            // Diagonal sheen glide during charge
            if (chargeNorm > 0.15f && !sheenTriggered)
            {
                sheenTriggered = true;
            }
            if (sheenTriggered)
            {
                float sT = Mathf.Clamp01((chargeNorm - 0.15f) / 0.75f);
                cardSheenImg.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-160f, 160f, sT), 0f);
                cardSheenImg.color = new Color(1f, 0.97f, 0.86f, Mathf.Sin(sT * Mathf.PI) * 0.65f);
            }

            // Card scale, charge aura & anticipation shake
            float baseScale = Mathf.Lerp(0.78f, 1.0f, EaseOutBack(introT));
            float chargeScale = 1f + chargeNorm * 0.075f + punchDecay * 0.06f;
            cardPivotRect.localScale = Vector3.one * (baseScale * chargeScale);

            float shakeAmp = chargeNorm > 0f ? Mathf.Pow(chargeNorm, 1.6f) * 3.4f : 0f;
            Vector2 shakeOffset = new Vector2(
                Mathf.Sin(elapsed * 58f) * shakeAmp,
                Mathf.Cos(elapsed * 71f) * shakeAmp * 0.7f);
            cardPivotRect.anchoredPosition = cardCenter + shakeOffset;

            // Sunburst & Ring
            float spinSpeed = Mathf.Lerp(16f, 68f, chargeNorm);
            sunburstImg.rectTransform.Rotate(0f, 0f, -spinSpeed * dt);
            Color warmAmber = new Color(1f, 0.82f, 0.38f, 1f);
            radialAuraImg.color = new Color(warmAmber.r, warmAmber.g, warmAmber.b, 0.12f + chargeNorm * 0.34f);
            sunburstImg.color = new Color(1f, 0.92f, 0.66f, 0.08f + chargeNorm * 0.32f);

            chargeRingBgImg.color = new Color(1f, 1f, 1f, 0.12f * Mathf.Clamp01(elapsed / 0.35f));
            chargeRingFillImg.color = new Color(warmAmber.r, warmAmber.g, warmAmber.b, 0.88f);
            chargeRingFillImg.fillAmount = Mathf.Clamp01((elapsed / preRevealEnd));

            StepParticles(dt);
            yield return null;
        }

        // Beat 3: Climax Reveal!
        canSkipToReveal = false;
        skipRequested = false;
        backdropImg.color = new Color(0.16f, 0.14f, 0.12f, 0.74f);
        cardPivotRect.anchoredPosition = new Vector2(0f, 82f);
        cardSheenImg.color = Color.clear;
        chargeRingBgImg.color = Color.clear;
        chargeRingFillImg.color = Color.clear;
        rollChanceCg.alpha = 0f;
        tapHintText.gameObject.SetActive(false);

        if (currentRequest.Succeeded)
        {
            yield return PlaySuccessRevealRoutine();
        }
        else
        {
            yield return PlayFailRevealRoutine();
        }
    }

    private IEnumerator PlaySuccessRevealRoutine()
    {
        GameAudioManager.Instance?.PlayOneShotClip(GetOrCreateSuccessFanfareClip(), 0.95f);

        // Card Flash + radial starburst confetti
        Color goldAura = new Color(0.98f, 0.82f, 0.36f, 1f);
        Color rankAccent = GetRankAccentColor(currentRequest.NewRank);
        SpawnRankUpConfetti(new Vector2(0f, 82f), rankAccent);

        resultTitleText.text = currentRequest.NewRank == CreatureQualityRank.RankV ? "Max 5 Stars Reached" : "Rank Enhanced";
        resultTitleText.color = new Color(0.46f, 0.27f, 0.06f, 1f);
        resultSheetBg.SetStyleColors(LumiWorldUITheme.Window, new Color(0.84f, 0.65f, 0.26f, 1f), 1.8f);

        resultOldStarsBg.rectTransform.anchoredPosition = new Vector2(-74f, 0f);
        resultOldStarsBg.SetStyleColors(LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, 1.3f);
        ApplyStarRowState(resultOldStars, (int)currentRequest.OldRank, new Color(0.94f, 0.68f, 0.14f, 1f));
        resultArrowImg.gameObject.SetActive(true);
        resultArrowImg.color = new Color(0.84f, 0.54f, 0.14f, 1f);
        resultNewStarsBg.gameObject.SetActive(true);
        resultNewStarsBg.SetStyleColors(new Color(1f, 0.98f, 0.92f, 1f), new Color(0.86f, 0.62f, 0.20f, 1f), 1.7f);
        ApplyStarRowState(resultNewStars, (int)currentRequest.NewRank, new Color(0.96f, 0.66f, 0.10f, 1f));
        resultSubText.text = $"{currentRequest.SuccessChancePct:0.#}% chance succeeded · Care reset to 0";

        // First half of Y-flip (scaleX: 1.07 -> 0)
        float t = 0f;
        while (t < RevealFlipHalf)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float n = Mathf.Clamp01(t / RevealFlipHalf);
            cardPivotRect.localScale = new Vector3(Mathf.Lerp(1.07f, 0.02f, n), Mathf.Lerp(1.07f, 1.14f, n), 1f);
            cardFlashImg.color = new Color(1f, 0.97f, 0.82f, n * 0.85f);
            sunburstImg.rectTransform.Rotate(0f, 0f, -24f * dt);
            StepParticles(dt);
            yield return null;
        }

        // Swap rank badge & card border right at 90° midpoint!
        ApplyCardAppearance(currentRequest.NewRank, isPostReveal: true);

        // Second half: spring back with Back.Out overshoot + dual shockwaves + banner reveal
        float settleDur = 0.65f;
        t = 0f;
        while (t < settleDur)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float n = Mathf.Clamp01(t / settleDur);

            float sx = n < 0.38f
                ? EaseOutBack(n / 0.38f) * 1.14f
                : Mathf.Lerp(1.14f, 1.02f, (n - 0.38f) / 0.62f);
            float sy = n < 0.38f
                ? Mathf.Lerp(1.14f, 1.14f, n / 0.38f)
                : Mathf.Lerp(1.14f, 1.02f, (n - 0.38f) / 0.62f);
            cardPivotRect.localScale = new Vector3(sx, sy, 1f);

            cardFlashImg.color = new Color(1f, 0.97f, 0.82f, Mathf.Clamp01(1f - n / 0.42f) * 0.85f);

            // Shockwaves
            UpdateShockwave(shockwaveRingA, n, 200f, 470f, goldAura, 0.85f);
            UpdateShockwave(shockwaveRingB, Mathf.Clamp01((n - 0.08f) / 0.92f), 200f, 420f, Color.white, 0.55f);

            // Sunburst glow (softer storybook halo)
            radialAuraImg.color = new Color(goldAura.r, goldAura.g, goldAura.b, Mathf.Lerp(0.55f, 0.36f, n));
            sunburstImg.color = new Color(1f, 0.94f, 0.68f, Mathf.Lerp(0.50f, 0.32f, n));
            sunburstImg.rectTransform.Rotate(0f, 0f, -20f * dt);

            // Result sheet pop-in
            float bT = Mathf.Clamp01((n - 0.18f) / 0.45f);
            resultBannerCg.alpha = bT;
            resultBannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-166f, -148f, EaseOutBack(bT)));

            if (n > 0.55f)
            {
                float cT = Mathf.Clamp01((n - 0.55f) / 0.35f);
                continueBtnCg.alpha = cT;
                continueBtn.interactable = true;
                canDismiss = true;
            }

            StepParticles(dt);
            yield return null;
        }

        continueBtnCg.alpha = 1f;
        continueBtn.interactable = true;
        canDismiss = true;

        // Idle celebration loop until user taps Continue / backdrop
        float sparkleTimer = 0f;
        while (!closing)
        {
            float dt = Time.unscaledDeltaTime;
            sunburstImg.rectTransform.Rotate(0f, 0f, -14f * dt);
            float pulse = 1.02f + Mathf.Sin(Time.unscaledTime * 2.6f) * 0.014f;
            cardPivotRect.localScale = Vector3.one * pulse;

            sparkleTimer += dt;
            if (sparkleTimer >= 0.18f)
            {
                sparkleTimer = 0f;
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                Vector2 pos = new Vector2(0f, 82f) + new Vector2(Mathf.Cos(a) * UnityEngine.Random.Range(95f, 155f), Mathf.Sin(a) * UnityEngine.Random.Range(110f, 165f));
                SpawnParticle(
                    pos,
                    new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(18f, 45f),
                    s_StarSprite,
                    new Color(1f, 0.92f, 0.60f, 0.95f),
                    UnityEngine.Random.Range(10f, 18f),
                    0.85f,
                    gravity: -15f,
                    drag: 1.5f,
                    spinSpeed: 90f);
            }
            StepParticles(dt);
            yield return null;
        }
    }

    private IEnumerator PlayFailRevealRoutine()
    {
        GameAudioManager.Instance?.PlayOneShotClip(GetOrCreateFailSoftClip(), 0.78f);

        Color warmMuted = new Color(0.74f, 0.67f, 0.59f, 1f);
        SpawnBurstParticles(new Vector2(0f, 82f), 14, warmMuted, 60f, 155f, 0.55f, 0.90f, gravity: 180f);

        resultTitleText.text = "Enhancement Missed";
        resultTitleText.color = LumiWorldUITheme.Text;
        resultSheetBg.SetStyleColors(LumiWorldUITheme.Window, LumiWorldUITheme.Edge, 1.6f);

        resultOldStarsBg.rectTransform.anchoredPosition = Vector2.zero;
        resultOldStarsBg.SetStyleColors(LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, 1.3f);
        ApplyStarRowState(resultOldStars, (int)currentRequest.OldRank, new Color(0.94f, 0.68f, 0.14f, 1f));
        resultArrowImg.gameObject.SetActive(false);
        resultNewStarsBg.gameObject.SetActive(false);
        resultSubText.text = $"{currentRequest.SuccessChancePct:0.#}% chance missed · Stars kept safe, Care reset to 0";

        float t = 0f;
        const float failDur = 0.58f;
        while (t < failDur)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float n = Mathf.Clamp01(t / failDur);

            float wobble = Mathf.Sin(n * Mathf.PI * 3.5f) * 5.5f * (1f - n);
            float s = n < 0.25f
                ? Mathf.Lerp(1.07f, 0.93f, n / 0.25f)
                : Mathf.Lerp(0.93f, 1.00f, (n - 0.25f) / 0.75f);
            cardPivotRect.localScale = Vector3.one * s;
            cardPivotRect.localEulerAngles = new Vector3(0f, 0f, wobble);

            cardFlashImg.color = new Color(0.86f, 0.82f, 0.77f, Mathf.Clamp01(1f - n / 0.35f) * 0.40f);
            radialAuraImg.color = new Color(0.75f, 0.68f, 0.60f, Mathf.Lerp(0.28f, 0.10f, n));
            sunburstImg.color = new Color(0.75f, 0.68f, 0.60f, Mathf.Lerp(0.20f, 0f, n));
            UpdateShockwave(shockwaveRingA, n, 200f, 340f, warmMuted, 0.42f);

            float bT = Mathf.Clamp01((n - 0.16f) / 0.48f);
            resultBannerCg.alpha = bT;
            resultBannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-166f, -148f, EaseOutBack(bT)));

            if (n > 0.55f)
            {
                float cT = Mathf.Clamp01((n - 0.55f) / 0.35f);
                continueBtnCg.alpha = cT;
                continueBtn.interactable = true;
                canDismiss = true;
            }

            StepParticles(dt);
            yield return null;
        }

        cardPivotRect.localRotation = Quaternion.identity;
        cardPivotRect.localScale = Vector3.one;
        continueBtnCg.alpha = 1f;
        continueBtn.interactable = true;
        canDismiss = true;

        while (!closing)
        {
            StepParticles(Time.unscaledDeltaTime);
            yield return null;
        }
    }

    private void OnBackdropOrContinueClicked()
    {
        if (closing) return;

        if (canSkipToReveal && !canDismiss)
        {
            skipRequested = true;
            return;
        }

        if (canDismiss)
        {
            GameAudioManager.Instance?.PlayClick();
            closing = true;
            var callback = currentRequest.OnDismissed;
            StopCeremonyCleanup();
            gameObject.SetActive(false);
            callback?.Invoke();
        }
    }

    private void ApplyCardAppearance(CreatureQualityRank rank, bool isPostReveal)
    {
        GetRankBadgePalette(rank, out Color pillFill, out Color pillBorder, out _);
        cardRankBadge.SetStyleColors(pillFill, pillBorder, 1.4f);
        ApplyStarRowState(cardRankStars, (int)rank, new Color(0.94f, 0.68f, 0.14f, 1f));

        Color cardBorder = isPostReveal && (int)rank >= 2 ? pillBorder : LumiWorldUITheme.Edge;
        cardSurface.SetStyleColors(LumiWorldUITheme.Surface, cardBorder, (int)rank >= 3 && isPostReveal ? 2.4f : 2.0f);
        cardPortraitBg.SetStyleColors(LumiWorldUITheme.Well, LumiWorldUITheme.Edge, 1.2f);
    }

    private static void PopulateStarRow(RectTransform parent, List<Image> outStars, float starSize, float spacing)
    {
        outStars.Clear();
        float totalW = 5 * starSize + 4 * spacing;
        float startX = -totalW * 0.5f + starSize * 0.5f;
        for (int i = 0; i < 5; i++)
        {
            GameObject sObj = new GameObject($"Star_{i + 1}", typeof(RectTransform), typeof(Image));
            sObj.transform.SetParent(parent, false);
            RectTransform rt = sObj.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(startX + i * (starSize + spacing), 0f);
            rt.sizeDelta = new Vector2(starSize, starSize);
            Image img = sObj.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            outStars.Add(img);
        }
    }

    private static void ApplyStarRowState(List<Image> stars, int litCount, Color litColor)
    {
        int clamped = Mathf.Clamp(litCount, 0, stars.Count);
        Color unlitColor = new Color(0.76f, 0.72f, 0.66f, 0.45f);
        for (int i = 0; i < stars.Count; i++)
        {
            Image s = stars[i];
            if (s == null) continue;
            bool lit = i < clamped;
            s.sprite = lit
                ? LumiWorldUITheme.GetOrCreateLitFivePointStarSprite()
                : LumiWorldUITheme.GetOrCreateUnlitFivePointStarSprite();
            s.color = lit ? litColor : unlitColor;
        }
    }

    private List<FodderOrbiter> SpawnFodderOrbiters(List<Sprite> sprites)
    {
        var list = new List<FodderOrbiter>();
        if (sprites == null || sprites.Count == 0) return list;

        int count = Mathf.Min(5, sprites.Count);
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float angleDeg = Mathf.Lerp(-54f, 54f, t);
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 start = new Vector2(Mathf.Sin(rad) * 190f, -110f + Mathf.Cos(rad) * 32f);
            Vector2 mid = Vector2.Lerp(start, new Vector2(0f, 82f), 0.45f) + new Vector2(-start.x * 0.25f, 45f);

            var cardTile = LumiWorldUITheme.CreateVectorSurface(
                fodderLayerRect,
                $"FodderOrb_{i}",
                LumiWorldUITheme.Surface,
                new Color(0.86f, 0.72f, 0.42f, 1f),
                radius: 10f,
                borderThickness: 1.5f,
                shadowDepth: 2f,
                shadowAlpha: 0.16f,
                fullCapsule: false,
                raycastTarget: false);
            cardTile.rectTransform.anchorMin = cardTile.rectTransform.anchorMax = cardTile.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            cardTile.rectTransform.anchoredPosition = start;
            cardTile.rectTransform.sizeDelta = new Vector2(54f, 68f);

            if (sprites[i] != null)
            {
                GameObject imgObj = new GameObject("Thumb", typeof(RectTransform), typeof(Image));
                imgObj.transform.SetParent(cardTile.rectTransform, false);
                RectTransform iRt = imgObj.GetComponent<RectTransform>();
                iRt.anchorMin = new Vector2(0.10f, 0.10f);
                iRt.anchorMax = new Vector2(0.90f, 0.90f);
                iRt.offsetMin = Vector2.zero;
                iRt.offsetMax = Vector2.zero;
                Image img = imgObj.GetComponent<Image>();
                img.sprite = sprites[i];
                img.preserveAspect = true;
                img.raycastTarget = false;
            }

            tempFodderObjs.Add(cardTile.gameObject);
            list.Add(new FodderOrbiter
            {
                Rect = cardTile.rectTransform,
                StartPos = start,
                ControlPos = mid,
                Delay = 0.05f + i * 0.055f,
                Duration = 0.28f,
                Impacted = false
            });
        }
        return list;
    }

    private void SpawnRankUpConfetti(Vector2 origin, Color rankAccent)
    {
        Color[] palette =
        {
            new Color(1f, 0.84f, 0.34f, 1f),
            new Color(1f, 0.96f, 0.82f, 1f),
            new Color(0.46f, 0.80f, 0.54f, 1f),
            new Color(0.96f, 0.58f, 0.42f, 1f),
            rankAccent
        };

        for (int i = 0; i < 30; i++)
        {
            float angle = (i / 30f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f);
            float speed = UnityEngine.Random.Range(190f, 430f);
            Sprite sp = (i % 3 == 0) ? s_StarSprite : (i % 3 == 1 ? s_DiamondSprite : s_GlowSprite);
            Color c = palette[i % palette.Length];
            SpawnParticle(
                origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * UnityEngine.Random.Range(10f, 38f),
                new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                sp,
                c,
                UnityEngine.Random.Range(10f, 20f),
                UnityEngine.Random.Range(0.65f, 1.15f),
                gravity: 210f,
                drag: 2.3f,
                spinSpeed: UnityEngine.Random.Range(-220f, 220f));
        }
    }

    private void SpawnBurstParticles(
        Vector2 origin,
        int count,
        Color color,
        float minSpeed,
        float maxSpeed,
        float minLife,
        float maxLife,
        float gravity = 90f)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float spd = UnityEngine.Random.Range(minSpeed, maxSpeed);
            SpawnParticle(
                origin,
                new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spd,
                (i % 2 == 0) ? s_StarSprite : s_GlowSprite,
                color,
                UnityEngine.Random.Range(8f, 15f),
                UnityEngine.Random.Range(minLife, maxLife),
                gravity: gravity,
                drag: 2.8f,
                spinSpeed: UnityEngine.Random.Range(-160f, 160f));
        }
    }

    private void SpawnParticle(
        Vector2 pos,
        Vector2 velocity,
        Sprite sprite,
        Color color,
        float size,
        float lifetime,
        float gravity,
        float drag,
        float spinSpeed)
    {
        GameObject pObj = new GameObject("FxP", typeof(RectTransform), typeof(Image));
        pObj.transform.SetParent(particleLayerRect, false);
        RectTransform pRt = pObj.GetComponent<RectTransform>();
        pRt.anchorMin = pRt.anchorMax = pRt.pivot = new Vector2(0.5f, 0.5f);
        pRt.anchoredPosition = pos;
        pRt.sizeDelta = new Vector2(size, size);

        Image img = pObj.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;

        particles.Add(new ActiveParticle
        {
            Rect = pRt,
            Img = img,
            Velocity = velocity,
            Gravity = gravity,
            Drag = drag,
            SpinSpeed = spinSpeed,
            Age = 0f,
            Lifetime = lifetime,
            BaseScale = 1f,
            BaseColor = color
        });
    }

    private void StepParticles(float dt)
    {
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            ActiveParticle p = particles[i];
            if (p.Rect == null)
            {
                particles.RemoveAt(i);
                continue;
            }

            p.Age += dt;
            if (p.Age >= p.Lifetime)
            {
                Destroy(p.Rect.gameObject);
                particles.RemoveAt(i);
                continue;
            }

            p.Velocity *= Mathf.Exp(-p.Drag * dt);
            p.Velocity.y -= p.Gravity * dt;
            p.Rect.anchoredPosition += p.Velocity * dt;
            p.Rect.Rotate(0f, 0f, p.SpinSpeed * dt);

            float lifeNorm = p.Age / p.Lifetime;
            float fade = lifeNorm < 0.2f ? (lifeNorm / 0.2f) : Mathf.Clamp01(1f - (lifeNorm - 0.2f) / 0.8f);
            p.Rect.localScale = Vector3.one * (p.BaseScale * Mathf.Lerp(1.05f, 0.35f, lifeNorm));
            Color c = p.BaseColor;
            c.a *= fade;
            p.Img.color = c;
        }
    }

    private void StopCeremonyCleanup()
    {
        if (ceremonyRoutine != null)
        {
            StopCoroutine(ceremonyRoutine);
            ceremonyRoutine = null;
        }
        for (int i = 0; i < particles.Count; i++)
        {
            if (particles[i].Rect != null) Destroy(particles[i].Rect.gameObject);
        }
        particles.Clear();
        for (int i = 0; i < tempFodderObjs.Count; i++)
        {
            if (tempFodderObjs[i] != null) Destroy(tempFodderObjs[i]);
        }
        tempFodderObjs.Clear();
    }

    private static void UpdateShockwave(Image ring, float norm, float startSize, float endSize, Color color, float maxAlpha)
    {
        if (ring == null) return;
        if (norm <= 0f || norm >= 1f)
        {
            ring.color = Color.clear;
            return;
        }
        float ease = 1f - Mathf.Pow(1f - norm, 3f);
        float s = Mathf.Lerp(startSize, endSize, ease);
        ring.rectTransform.sizeDelta = new Vector2(s, s);
        Color c = color;
        c.a = maxAlpha * (1f - ease);
        ring.color = c;
    }

    private static void GetRankBadgePalette(CreatureQualityRank rank, out Color fill, out Color border, out Color fg)
    {
        int n = Mathf.Clamp((int)rank, 1, 5);
        if (n == 1)
        {
            fill = LumiWorldUITheme.Surface;
            border = new Color(0.79f, 0.75f, 0.69f, 1f);
            fg = LumiWorldUITheme.Text;
        }
        else if (n == 2)
        {
            fill = new Color(0.93f, 0.95f, 0.96f, 1f);
            border = new Color(0.55f, 0.62f, 0.67f, 1f);
            fg = new Color(0.20f, 0.25f, 0.30f, 1f);
        }
        else if (n == 3)
        {
            fill = new Color(0.97f, 0.94f, 0.87f, 1f);
            border = new Color(0.73f, 0.61f, 0.38f, 1f);
            fg = new Color(0.36f, 0.27f, 0.11f, 1f);
        }
        else if (n == 4)
        {
            fill = new Color(0.95f, 0.92f, 0.98f, 1f);
            border = new Color(0.54f, 0.39f, 0.72f, 1f);
            fg = new Color(0.27f, 0.14f, 0.43f, 1f);
        }
        else
        {
            fill = new Color(0.99f, 0.95f, 0.86f, 1f);
            border = new Color(0.84f, 0.49f, 0.17f, 1f);
            fg = new Color(0.46f, 0.20f, 0.03f, 1f);
        }
    }

    private static Color GetRankAccentColor(CreatureQualityRank rank)
    {
        switch (rank)
        {
            case CreatureQualityRank.RankII: return new Color(0.58f, 0.76f, 0.86f, 1f);
            case CreatureQualityRank.RankIII: return new Color(0.95f, 0.78f, 0.36f, 1f);
            case CreatureQualityRank.RankIV: return new Color(0.76f, 0.56f, 0.94f, 1f);
            case CreatureQualityRank.RankV: return new Color(0.98f, 0.64f, 0.24f, 1f);
            default: return new Color(0.92f, 0.82f, 0.56f, 1f);
        }
    }

    private static Image CreateFxImage(RectTransform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Vector2 EvalQuadraticBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float u = 1f - t;
        return (u * u * p0) + (2f * u * t * p1) + (t * t * p2);
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float t = Mathf.Clamp01(x) - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }

    // ─────────────────────────────────────────────────────────────────────
    // Procedural Sprites & Cozy Audio Clips (cached once per session)
    // ─────────────────────────────────────────────────────────────────────

    private static void EnsureProceduralAssets()
    {
        if (s_GlowSprite == null) s_GlowSprite = CreateRadialGlowSprite(96);
        if (s_SunburstSprite == null) s_SunburstSprite = CreateSunburstSprite(160, 12);
        if (s_RingSprite == null) s_RingSprite = CreateRingSprite(128, 0.80f, 0.96f);
        if (s_StarSprite == null) s_StarSprite = CreateStarSprite(48);
        if (s_DiamondSprite == null) s_DiamondSprite = CreateDiamondSprite(32);
        if (s_SheenSprite == null) s_SheenSprite = CreateSheenSprite(64);
    }

    private static Sprite CreateRadialGlowSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateSunburstSprite(int size, int rayCount)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float radialFade = Mathf.Clamp01(1f - r);
                float innerFade = Mathf.Clamp01((r - 0.12f) / 0.22f);
                float angle = Mathf.Atan2(dy, dx);
                float wave = 0.5f + 0.5f * Mathf.Cos(angle * rayCount);
                float rayAlpha = Mathf.Pow(wave, 2.2f) * radialFade * radialFade * innerFade;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, rayAlpha));
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateRingSprite(int size, float innerRadius, float outerRadius)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        float half = size * 0.5f;
        float mid = (innerRadius + outerRadius) * 0.5f;
        float halfThickness = Mathf.Max(0.02f, (outerRadius - innerRadius) * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float dist = Mathf.Abs(r - mid) / halfThickness;
                float a = Mathf.Clamp01(1f - dist);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateStarSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((x + 0.5f - half) / half);
                float dy = Mathf.Abs((y + 0.5f - half) / half);
                float spike = Mathf.Max(0f, 1f - (Mathf.Sqrt(dx) + Mathf.Sqrt(dy)));
                float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.2f);
                float a = Mathf.Clamp01(spike * 1.6f + core * 0.6f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateDiamondSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((x + 0.5f - half) / half);
                float dy = Mathf.Abs((y + 0.5f - half) / half);
                float a = Mathf.Clamp01((1f - (dx * 1.15f + dy * 0.85f)) * 4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateSheenSprite(int size)
    {
        Texture2D tex = new Texture2D(size, 4, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1);
                float a = Mathf.Sin(u * Mathf.PI);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, 4), new Vector2(0.5f, 0.5f), 100f);
    }

    private static void PlayAbsorbNote(int index)
    {
        if (GameAudioManager.Instance == null) return;
        if (s_AbsorbChimes == null)
        {
            float[] freqs = { 783.99f, 880f, 1046.50f, 1174.66f, 1318.51f };
            s_AbsorbChimes = new AudioClip[freqs.Length];
            for (int i = 0; i < freqs.Length; i++)
                s_AbsorbChimes[i] = CreateToneClip($"EnhAbsorb_{i}", freqs[i], 0.11f, 0.35f);
        }
        AudioClip clip = s_AbsorbChimes[Mathf.Clamp(index, 0, s_AbsorbChimes.Length - 1)];
        GameAudioManager.Instance.PlayOneShotClip(clip, 0.65f);
    }

    private static AudioClip GetOrCreateChargeSwellClip()
    {
        if (s_ChargeSwellClip != null) return s_ChargeSwellClip;
        const int rate = 44100;
        const float dur = 0.52f;
        int n = Mathf.CeilToInt(rate * dur);
        float[] data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float u = t / dur;
            float f = Mathf.Lerp(330f, 659.25f, u * u);
            phase += 2f * Mathf.PI * f / rate;
            float env = Mathf.Sin(u * Mathf.PI) * 0.24f;
            data[i] = (Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 2f)) * env;
        }
        s_ChargeSwellClip = AudioClip.Create("EnhChargeSwell", n, 1, rate, false);
        s_ChargeSwellClip.SetData(data, 0);
        return s_ChargeSwellClip;
    }

    private static AudioClip GetOrCreateSuccessFanfareClip()
    {
        if (s_SuccessFanfareClip != null) return s_SuccessFanfareClip;
        const int rate = 44100;
        const float dur = 0.72f;
        int n = Mathf.CeilToInt(rate * dur);
        float[] data = new float[n];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5 - E5 - G5 - C6
        float[] starts = { 0.00f, 0.08f, 0.16f, 0.25f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float sum = 0f;
            for (int k = 0; k < notes.Length; k++)
            {
                float nt = t - starts[k];
                if (nt < 0f) continue;
                float env = Mathf.Clamp01(nt / 0.008f) * Mathf.Exp(-nt * (k == 3 ? 4.8f : 8.5f));
                sum += (Mathf.Sin(2f * Mathf.PI * notes[k] * nt) + 0.22f * Mathf.Sin(4f * Mathf.PI * notes[k] * nt)) * env;
            }
            data[i] = Mathf.Clamp(sum * 0.26f, -0.95f, 0.95f);
        }
        s_SuccessFanfareClip = AudioClip.Create("EnhSuccessFanfare", n, 1, rate, false);
        s_SuccessFanfareClip.SetData(data, 0);
        return s_SuccessFanfareClip;
    }

    private static AudioClip GetOrCreateFailSoftClip()
    {
        if (s_FailSoftClip != null) return s_FailSoftClip;
        const int rate = 44100;
        const float dur = 0.36f;
        int n = Mathf.CeilToInt(rate * dur);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float n1 = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 10f) * Mathf.Sin(2f * Mathf.PI * 392f * t);
            float t2 = t - 0.12f;
            float n2 = t2 >= 0f ? Mathf.Clamp01(t2 / 0.01f) * Mathf.Exp(-t2 * 9f) * Mathf.Sin(2f * Mathf.PI * 293.66f * t2) : 0f;
            data[i] = (n1 + n2) * 0.28f;
        }
        s_FailSoftClip = AudioClip.Create("EnhFailSoft", n, 1, rate, false);
        s_FailSoftClip.SetData(data, 0);
        return s_FailSoftClip;
    }

    private static AudioClip CreateToneClip(string name, float freq, float dur, float gain)
    {
        const int rate = 44100;
        int n = Mathf.CeilToInt(rate * dur);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t / 0.005f) * Mathf.Exp(-t * 24f);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * gain;
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
