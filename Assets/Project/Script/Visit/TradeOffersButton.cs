using System.Collections;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Trade button in the top-right bar of your own island (left of the bell): opens the Trade offers window and shows a
/// red badge with the number of offers waiting for your answer. Offers can arrive while you are
/// offline, and the inbox may deliver them before the HUD exists, so the badge also asks the server
/// every <see cref="PollSeconds"/> seconds and right after the window closes.
/// </summary>
public sealed class TradeOffersButton : MonoBehaviour
{
    private const float PollSeconds = 30f;

    private Transform windowParent;
    private TradeOffersWindow window;
    private GameObject badge;
    private TextMeshProUGUI badgeText;
    private bool windowWasOpen;

    /// <summary>Adds the behaviour to an existing round HUD button.</summary>
    public static TradeOffersButton Attach(GameObject button, Transform windowParent)
    {
        var component = button.AddComponent<TradeOffersButton>();
        component.windowParent = windowParent;
        component.BuildBadge();
        button.GetComponent<Button>().onClick.AddListener(component.OpenWindow);
        return component;
    }

    private void OnEnable() => TradeSync.OfferReceived += HandleOfferReceived;
    private void OnDisable() => TradeSync.OfferReceived -= HandleOfferReceived;

    private void Start() => StartCoroutine(Poll());

    private int seenOffers;
    private void LateUpdate()
    {
        if (seenOffers != PlayerLiveUpdates.Offers && GameSession.Ready)
        {
            seenOffers = PlayerLiveUpdates.Offers;
            RefreshCount();
        }
        bool open = window != null && window.IsOpen;
        if (windowWasOpen && !open) RefreshCount();   // offers may have been answered
        windowWasOpen = open;
    }

    private void OpenWindow()
    {
        window = TradeOffersWindow.Open(window, windowParent);
    }

    private void HandleOfferReceived(string fromName)
    {
        if (window != null && window.IsOpen) window.Refresh();
        RefreshCount();
    }

    private IEnumerator Poll()
    {
        var wait = new WaitForSecondsRealtime(PollSeconds);
        while (true)
        {
            RefreshCount();
            yield return wait;
        }
    }

    private void RefreshCount()
    {
        if (!AuthSession.IsLoggedIn)
        {
            SetCount(0);
            return;
        }
        TradeSync.Incoming(list =>
        {
            if (this == null) return;
            int waiting = 0;
            if (list != null)
                foreach (TradeDto trade in list)
                    if (IsWaitingForAnswer(trade)) waiting++;
            SetCount(waiting);
        }, _ => { });
    }

    private static bool IsWaitingForAnswer(TradeDto trade)
    {
        if (trade == null) return false;
        string status = trade.status != null ? trade.status.ToLowerInvariant() : string.Empty;
        return status != "accepted" && status != "declined" && status != "cancelled" &&
               status != "canceled" && status != "expired" && status != "completed";
    }

    private void SetCount(int count)
    {
        if (badge == null) return;
        badge.SetActive(count > 0);
        badgeText.text = count > 9 ? "9+" : count.ToString();
    }

    private void BuildBadge()
    {
        badge = new GameObject("TradeCountBadge", typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(transform, false);
        RectTransform rect = badge.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(3f, 3f);
        rect.sizeDelta = new Vector2(20f, 20f);
        Image image = badge.GetComponent<Image>();
        image.sprite = EconomyHUD.CircleSprite;
        image.color = new Color(0.84f, 0.24f, 0.19f, 1f);
        image.raycastTarget = false;

        badgeText = EconomyHUD.CreateText("Count", rect, 11.5f, Color.white, TMPro.TextAlignmentOptions.Center);
        EconomyHUD.Stretch(badgeText.rectTransform);
        badge.SetActive(false);
    }
}
