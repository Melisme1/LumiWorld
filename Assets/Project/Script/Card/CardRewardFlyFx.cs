using System.Collections;
using System.Collections.Generic;
using LumiWorld.Acs;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reusable "Card Reveal -> Fly to Deck" reward animation:
/// spreads granted individual cards in a centered showcase, holds briefly so the player
/// sees each card, then flies them one by one into their target slot/tab in CardDeskController.
/// Non-blocking (blocksRaycasts = false) so gameplay input is never interrupted.
/// </summary>
public class CardRewardFlyFx : MonoBehaviour
{
    private sealed class FlyingCardItem
    {
        public CardData Data;
        public RectTransform Rect;
        public CanvasGroup Group;
        public Vector2 StartAnchoredPos;
        public float BaseScale;
    }

    private const float CardWidth = 104f;
    private const float CardHeight = 142f;
    private const float CardSpacingX = 118f;
    private const float RowSpacingY = 156f;
    private const int MaxCardsPerRow = 6;

    private const float PopDuration = 0.24f;
    private const float PopStagger = 0.06f;
    private const float HoldDuration = 0.75f;
    private const float FlyDuration = 0.40f;
    private const float FlyStagger = 0.09f;

    private RectTransform rootRect;
    private Canvas rootCanvas;
    private readonly List<FlyingCardItem> items = new List<FlyingCardItem>();

    public static void Play(CardData card, int count = 1, string headline = null, Transform canvasRoot = null)
    {
        if (card == null || count <= 0) return;
        var list = new List<CardData>(count);
        for (int i = 0; i < count; i++) list.Add(card);
        Play(list, headline, canvasRoot);
    }

    public static void Play(IReadOnlyList<CardData> cards, string headline = null, Transform canvasRoot = null)
    {
        if (!Application.isPlaying || cards == null || cards.Count == 0) return;

        var valid = new List<CardData>(cards.Count);
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] != null) valid.Add(cards[i]);
        }
        if (valid.Count == 0) return;

        Canvas targetCanvas = ResolveTargetCanvas(canvasRoot);
        if (targetCanvas == null) return;

        GameObject fxGo = new GameObject("CardRewardFlyFx", typeof(RectTransform), typeof(CanvasGroup));
        fxGo.SetActive(false);
        fxGo.transform.SetParent(targetCanvas.transform, false);
        fxGo.transform.SetAsLastSibling();

        CardRewardFlyFx fx = fxGo.AddComponent<CardRewardFlyFx>();
        fx.Initialize(targetCanvas, valid);
        fxGo.SetActive(true);
    }

    private static Canvas ResolveTargetCanvas(Transform canvasRoot)
    {
        if (canvasRoot != null)
        {
            Canvas c = canvasRoot.GetComponentInParent<Canvas>();
            if (c != null) return c.rootCanvas != null ? c.rootCanvas : c;
        }
        if (CardDeskController.Instance != null)
        {
            Canvas c = CardDeskController.Instance.GetComponentInParent<Canvas>();
            if (c != null) return c.rootCanvas != null ? c.rootCanvas : c;
        }
        if (ScoreUI.Instance != null)
        {
            Canvas c = ScoreUI.Instance.GetComponentInParent<Canvas>();
            if (c != null) return c.rootCanvas != null ? c.rootCanvas : c;
        }
        return FindAnyObjectByType<Canvas>();
    }

    private void Initialize(Canvas targetCanvas, List<CardData> cards)
    {
        rootCanvas = targetCanvas;
        rootRect = (RectTransform)transform;
        LumiWorldUITheme.Stretch(rootRect);

        CanvasGroup rootGroup = GetComponent<CanvasGroup>();
        rootGroup.blocksRaycasts = false;
        rootGroup.interactable = false;

        float fit = LumiWorldUITheme.ComputeFitScale((RectTransform)targetCanvas.transform, out _);
        float groupScale = cards.Count > MaxCardsPerRow ? 0.88f : 1f;
        float unitScale = fit * groupScale;

        int rowCount = Mathf.CeilToInt(cards.Count / (float)MaxCardsPerRow);
        float centerY = 38f * fit;

        for (int i = 0; i < cards.Count; i++)
        {
            int row = i / MaxCardsPerRow;
            int col = i % MaxCardsPerRow;
            int cardsInThisRow = (row == rowCount - 1) ? (cards.Count - row * MaxCardsPerRow) : MaxCardsPerRow;

            float x = (col - (cardsInThisRow - 1) * 0.5f) * CardSpacingX * unitScale;
            float y = centerY + ((rowCount - 1) * 0.5f - row) * RowSpacingY * unitScale;

            items.Add(BuildCardVisual(cards[i], new Vector2(x, y), unitScale));
        }
    }

    private FlyingCardItem BuildCardVisual(CardData cardData, Vector2 pos, float unitScale)
    {
        RectTransform rt = CardUI.CreateVisualCopy(rootRect, cardData);
        float cardBaseScale = unitScale * (CardWidth / 150f);

        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos + Vector2.down * (24f * unitScale);
        rt.localScale = Vector3.one * (0.3f * cardBaseScale);

        CanvasGroup cg = rt.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        cg.interactable = false;

        return new FlyingCardItem
        {
            Data = cardData,
            Rect = rt,
            Group = cg,
            StartAnchoredPos = pos,
            BaseScale = cardBaseScale
        };
    }

    private void Start()
    {
        StartCoroutine(PlaySequenceRoutine());
    }

    private IEnumerator PlaySequenceRoutine()
    {
        // 1. Staggered reveal
        for (int i = 0; i < items.Count; i++)
        {
            StartCoroutine(PopInCardRoutine(items[i], i * PopStagger));
        }

        float totalRevealTime = (items.Count - 1) * PopStagger + PopDuration;
        yield return WaitUnscaled(totalRevealTime + HoldDuration);

        // 2. Sequential fly to deck
        int remaining = items.Count;
        for (int i = 0; i < items.Count; i++)
        {
            FlyingCardItem item = items[i];
            StartCoroutine(FlyCardToDeckRoutine(item, i * FlyStagger, () => remaining--));
        }

        while (remaining > 0)
            yield return null;

        Destroy(gameObject);
    }

    private IEnumerator PopInCardRoutine(FlyingCardItem item, float delay)
    {
        if (delay > 0f) yield return WaitUnscaled(delay);
        if (item.Rect == null) yield break;

        GameAudioManager.Instance?.PlayCard();

        Vector2 fromPos = item.StartAnchoredPos + Vector2.down * (24f * item.BaseScale);
        float elapsed = 0f;
        while (elapsed < PopDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / PopDuration);
            float ease = Mathf.SmoothStep(0f, 1f, t);
            float overshoot = t < 0.7f
                ? Mathf.Lerp(0.35f, 1.1f, t / 0.7f)
                : Mathf.Lerp(1.1f, 1f, (t - 0.7f) / 0.3f);

            item.Rect.anchoredPosition = Vector2.Lerp(fromPos, item.StartAnchoredPos, ease);
            item.Rect.localScale = Vector3.one * (overshoot * item.BaseScale);
            item.Group.alpha = ease;
            yield return null;
        }

        item.Rect.anchoredPosition = item.StartAnchoredPos;
        item.Rect.localScale = Vector3.one * item.BaseScale;
        item.Group.alpha = 1f;
    }

    private IEnumerator FlyCardToDeckRoutine(FlyingCardItem item, float delay, System.Action onComplete)
    {
        if (delay > 0f) yield return WaitUnscaled(delay);

        if (item.Rect == null)
        {
            onComplete?.Invoke();
            yield break;
        }

        Vector2 startPos = item.Rect.anchoredPosition;
        Vector2 targetPos = ResolveTargetAnchoredPos(item.Data);
        Vector2 mid = (startPos + targetPos) * 0.5f;
        float sideSign = startPos.x >= targetPos.x ? 1f : -1f;
        Vector2 control = mid + new Vector2(sideSign * 65f * item.BaseScale, 90f * item.BaseScale);

        float elapsed = 0f;
        while (elapsed < FlyDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / FlyDuration);
            float ease = t * t * (3f - 2f * t);

            float u = 1f - ease;
            Vector2 pos = u * u * startPos + 2f * u * ease * control + ease * ease * targetPos;
            item.Rect.anchoredPosition = pos;

            float scale = Mathf.Lerp(1f, 0.78f, ease) * item.BaseScale;
            item.Rect.localScale = Vector3.one * scale;
            item.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(ease * Mathf.PI) * sideSign * -10f);
            item.Group.alpha = ease > 0.78f ? Mathf.Lerp(1f, 0.15f, (ease - 0.78f) / 0.22f) : 1f;

            yield return null;
        }

        CardDeskController.Instance?.NotifyFlyCardLanded(item.Data);
        if (item.Rect != null) Destroy(item.Rect.gameObject);
        onComplete?.Invoke();
    }

    private Vector2 ResolveTargetAnchoredPos(CardData cardData)
    {
        RectTransform targetRect = CardDeskController.Instance != null
            ? CardDeskController.Instance.GetDeckLandingRect(cardData)
            : null;

        if (targetRect != null && rootRect != null)
        {
            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? rootCanvas.worldCamera
                : null;
            Vector3 worldCenter = targetRect.TransformPoint(targetRect.rect.center);
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(uiCam, worldCenter);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, screenPt, uiCam, out Vector2 localPt))
            {
                return localPt;
            }
        }

        // Fallback: bottom-center where the card tray sits
        return new Vector2(0f, -rootRect.rect.height * 0.42f);
    }

    private static IEnumerator WaitUnscaled(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }
}
