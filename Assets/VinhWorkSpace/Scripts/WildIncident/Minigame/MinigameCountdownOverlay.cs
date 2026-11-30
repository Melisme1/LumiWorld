using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>
/// Shared cozy 3-2-1-GO countdown overlay shown before creature capture minigames start,
/// preventing immediate inputs/timers until the player is ready.
/// </summary>
public static class MinigameCountdownOverlay
{
    public static IEnumerator Run(
        Transform parent,
        TMP_FontAsset fontAsset,
        AudioSource audioSource,
        string subtitle,
        Func<bool> shouldAbort,
        Action onStartGameplay)
    {
        if (parent == null)
        {
            onStartGameplay?.Invoke();
            yield break;
        }

        GameObject overlayObj = new GameObject("MinigameCountdownOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        overlayObj.transform.SetParent(parent, false);
        RectTransform ovRt = overlayObj.GetComponent<RectTransform>();
        ovRt.anchorMin = Vector2.zero;
        ovRt.anchorMax = Vector2.one;
        ovRt.sizeDelta = Vector2.zero;
        ovRt.SetAsLastSibling();

        Image scrimImg = overlayObj.GetComponent<Image>();
        scrimImg.color = new Color(0.08f, 0.07f, 0.06f, 0.36f);
        scrimImg.raycastTarget = true;

        CanvasGroup ovCg = overlayObj.GetComponent<CanvasGroup>();
        ovCg.alpha = 1f;

        // Subtle subtitle pill above the center medallion
        var subSurface = LumiWorldUITheme.CreateVectorSurface(
            ovRt,
            "ReadyPill",
            LumiWorldUITheme.Slot,
            new Color(0.86f, 0.72f, 0.34f, 1f),
            radius: 16f,
            borderThickness: 1.4f,
            shadowDepth: 6f,
            shadowAlpha: 0.22f,
            fullCapsule: true,
            raycastTarget: false);
        RectTransform subRt = subSurface.rectTransform;
        subRt.anchorMin = subRt.anchorMax = subRt.pivot = new Vector2(0.5f, 0.5f);
        subRt.anchoredPosition = new Vector2(0f, 102f);
        subRt.sizeDelta = new Vector2(236f, 34f);

        TextMeshProUGUI subLabel = LumiWorldUITheme.CreateLabel(
            subRt,
            "Subtitle",
            string.IsNullOrEmpty(subtitle) ? "GET READY!" : subtitle,
            13.5f,
            LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.Center);
        if (fontAsset != null) subLabel.font = fontAsset;
        EconomyHUD.Stretch(subLabel.rectTransform);
        subLabel.raycastTarget = false;

        // Halo pulse ring
        GameObject ringObj = new GameObject("PulseRing", typeof(RectTransform), typeof(Image));
        ringObj.transform.SetParent(ovRt, false);
        RectTransform ringRt = ringObj.GetComponent<RectTransform>();
        ringRt.anchorMin = ringRt.anchorMax = ringRt.pivot = new Vector2(0.5f, 0.5f);
        ringRt.anchoredPosition = Vector2.zero;
        ringRt.sizeDelta = new Vector2(146f, 146f);
        Image ringImg = ringObj.GetComponent<Image>();
        ringImg.sprite = EconomyHUD.CircleSprite;
        ringImg.color = new Color(1f, 0.86f, 0.38f, 0.45f);
        ringImg.raycastTarget = false;

        // Warm Stone Center Medallion
        var medSurface = LumiWorldUITheme.CreateVectorSurface(
            ovRt,
            "CountdownMedallion",
            LumiWorldUITheme.Window,
            new Color(0.88f, 0.68f, 0.24f, 1f),
            radius: 72f,
            borderThickness: 3.5f,
            shadowDepth: 10f,
            shadowAlpha: 0.30f,
            fullCapsule: true,
            raycastTarget: false);
        RectTransform medRt = medSurface.rectTransform;
        medRt.anchorMin = medRt.anchorMax = medRt.pivot = new Vector2(0.5f, 0.5f);
        medRt.anchoredPosition = Vector2.zero;
        medRt.sizeDelta = new Vector2(144f, 144f);

        TextMeshProUGUI countText = LumiWorldUITheme.CreateLabel(
            medRt,
            "CountDigit",
            "3",
            66f,
            LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.Center);
        if (fontAsset != null) countText.font = fontAsset;
        EconomyHUD.Stretch(countText.rectTransform);
        countText.raycastTarget = false;

        string[] steps = { "3", "2", "1" };
        Color[] stepColors =
        {
            LumiWorldUITheme.Text,
            LumiWorldUITheme.Text,
            new Color(0.84f, 0.42f, 0.12f, 1f)
        };

        for (int s = 0; s < steps.Length; s++)
        {
            if (shouldAbort != null && shouldAbort())
            {
                if (overlayObj != null) UnityEngine.Object.Destroy(overlayObj);
                yield break;
            }

            countText.text = steps[s];
            countText.color = stepColors[s];
            countText.fontSize = 68f;
            RhythmProceduralAudio.PlayBeatSound(audioSource, RhythmHitGrade.Great);

            const float stepDuration = 0.72f;
            float elapsed = 0f;
            while (elapsed < stepDuration)
            {
                if (shouldAbort != null && shouldAbort())
                {
                    if (overlayObj != null) UnityEngine.Object.Destroy(overlayObj);
                    yield break;
                }

                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float p = Mathf.Clamp01(elapsed / stepDuration);
                float ease = 1f - Mathf.Pow(1f - p, 3f);

                float medScale = p < 0.28f
                    ? Mathf.Lerp(1.28f, 1.0f, p / 0.28f)
                    : 1.0f;
                medRt.localScale = Vector3.one * medScale;
                ringRt.localScale = Vector3.one * Mathf.Lerp(1.0f, 1.65f, ease);
                ringImg.color = new Color(1f, 0.86f, 0.38f, (1f - ease) * 0.55f);
                yield return null;
            }
        }

        if (shouldAbort != null && shouldAbort())
        {
            if (overlayObj != null) UnityEngine.Object.Destroy(overlayObj);
            yield break;
        }

        // Trigger "GO!" and release input blocking immediately
        scrimImg.raycastTarget = false;
        scrimImg.color = Color.clear;
        subRt.gameObject.SetActive(false);

        countText.text = "GO!";
        countText.fontSize = 48f;
        countText.color = LumiWorldUITheme.Success;
        medSurface.SetStyleColors(LumiWorldUITheme.Window, LumiWorldUITheme.Success, 3.5f);
        RhythmProceduralAudio.PlayBeatSound(audioSource, RhythmHitGrade.Perfect);

        onStartGameplay?.Invoke();

        const float goDuration = 0.42f;
        float goElapsed = 0f;
        while (goElapsed < goDuration)
        {
            goElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float p = Mathf.Clamp01(goElapsed / goDuration);
            float ease = 1f - Mathf.Pow(1f - p, 2f);
            medRt.localScale = Vector3.one * Mathf.Lerp(1.0f, 1.38f, ease);
            ringRt.localScale = Vector3.one * Mathf.Lerp(1.0f, 2.0f, ease);
            ringImg.color = new Color(0.28f, 0.78f, 0.40f, (1f - ease) * 0.6f);
            ovCg.alpha = 1f - p;
            yield return null;
        }

        if (overlayObj != null)
            UnityEngine.Object.Destroy(overlayObj);
    }
}
