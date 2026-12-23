using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared victory celebration overlay ("TAMED!" crest, rotating sunburst, golden flash,
/// and celebration particles) used when a creature capture minigame succeeds.
/// </summary>
public static class MinigameVictoryOverlay
{
    private sealed class ParticleData
    {
        public GameObject Obj;
        public RectTransform Rect;
        public Image Img;
        public Vector2 Velocity;
        public float RotationSpeed;
        public float Gravity;
    }

    public static IEnumerator Run(
        Transform flashRoot,
        RectTransform panelRect,
        TMP_FontAsset fontAsset,
        AudioSource audioSource,
        string speciesName,
        Image progressFillImg = null,
        TextMeshProUGUI progressLabel = null,
        float duration = 2.5f)
    {
        RhythmProceduralSprites.EnsureLoaded();
        RhythmProceduralAudio.PlayVictoryFanfare(audioSource);

        if (progressFillImg != null)
        {
            progressFillImg.fillAmount = 1f;
            progressFillImg.color = new Color(1f, 0.88f, 0.25f, 1f);
        }
        if (progressLabel != null)
        {
            progressLabel.text = "TAMED (100%)";
            progressLabel.color = new Color(0.48f, 0.22f, 0.05f, 1f);
        }

        if (panelRect == null)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, duration));
            yield break;
        }

        Transform effectiveFlashRoot = flashRoot != null ? flashRoot : panelRect;

        // Golden Euphoria Flash
        GameObject flashObj = new GameObject("VictoryFlash");
        flashObj.transform.SetParent(effectiveFlashRoot, false);
        RectTransform flashRect = flashObj.AddComponent<RectTransform>();
        flashRect.anchorMin = Vector2.zero;
        flashRect.anchorMax = Vector2.one;
        flashRect.sizeDelta = Vector2.zero;
        Image flashImg = flashObj.AddComponent<Image>();
        flashImg.sprite = RhythmProceduralSprites.White;
        flashImg.color = new Color(1f, 0.94f, 0.55f, 0.55f);
        flashImg.raycastTarget = false;

        // Victory Crest
        GameObject crestObj = new GameObject("VictoryCrest");
        crestObj.transform.SetParent(panelRect, false);
        RectTransform crestRect = crestObj.AddComponent<RectTransform>();
        crestRect.sizeDelta = new Vector2(490f, 160f);
        crestRect.anchoredPosition = new Vector2(0f, 22f);
        crestRect.localScale = Vector3.zero;
        crestRect.SetAsLastSibling();

        // Sunburst Rays
        GameObject sunburstObj = new GameObject("SunburstRays");
        sunburstObj.transform.SetParent(crestObj.transform, false);
        RectTransform sbRect = sunburstObj.AddComponent<RectTransform>();
        sbRect.sizeDelta = new Vector2(340f, 340f);
        sbRect.anchoredPosition = new Vector2(0f, 25f);
        Image sbImg = sunburstObj.AddComponent<Image>();
        sbImg.sprite = RhythmProceduralSprites.Sunburst;
        sbImg.color = new Color(1f, 0.90f, 0.40f, 0.45f);
        sbImg.raycastTarget = false;

        // Plaque
        GameObject plaqueObj = new GameObject("Plaque");
        plaqueObj.transform.SetParent(crestObj.transform, false);
        RectTransform plqRect = plaqueObj.AddComponent<RectTransform>();
        plqRect.sizeDelta = new Vector2(480f, 150f);
        plqRect.anchoredPosition = Vector2.zero;
        Image plqImg = plaqueObj.AddComponent<Image>();
        plqImg.sprite = RhythmProceduralSprites.WoodBoard;
        plqImg.type = Image.Type.Sliced;
        plqImg.color = new Color(1f, 0.98f, 0.94f, 1f);
        plqImg.raycastTarget = false;

        // Heart Badge Icon
        GameObject badgeIconObj = new GameObject("BadgeIcon");
        badgeIconObj.transform.SetParent(crestObj.transform, false);
        RectTransform biRect = badgeIconObj.AddComponent<RectTransform>();
        biRect.sizeDelta = new Vector2(64f, 64f);
        biRect.anchoredPosition = new Vector2(0f, 75f);
        Image biImg = badgeIconObj.AddComponent<Image>();
        biImg.sprite = RhythmProceduralSprites.Heart;
        biImg.color = Color.white;
        biImg.raycastTarget = false;

        // Title
        GameObject vTitleObj = new GameObject("VictoryTitle");
        vTitleObj.transform.SetParent(plaqueObj.transform, false);
        RectTransform vtRect = vTitleObj.AddComponent<RectTransform>();
        vtRect.sizeDelta = new Vector2(450f, 36f);
        vtRect.anchoredPosition = new Vector2(0f, 24f);
        var vtText = vTitleObj.AddComponent<TextMeshProUGUI>();
        if (fontAsset != null) vtText.font = fontAsset;
        vtText.text = "TAMED!";
        vtText.fontSize = 25f;
        vtText.fontStyle = FontStyles.Bold;
        vtText.alignment = TextAlignmentOptions.Center;
        vtText.color = new Color(0.68f, 0.22f, 0.12f, 1f);
        vtText.raycastTarget = false;

        var vtOutline = vTitleObj.AddComponent<Outline>();
        vtOutline.effectColor = new Color(0.45f, 0.14f, 0.08f, 0.70f);
        vtOutline.effectDistance = new Vector2(1f, -1f);

        // Subtitle
        GameObject vSubObj = new GameObject("VictorySub");
        vSubObj.transform.SetParent(plaqueObj.transform, false);
        RectTransform vsRect = vSubObj.AddComponent<RectTransform>();
        vsRect.sizeDelta = new Vector2(450f, 50f);
        vsRect.anchoredPosition = new Vector2(0f, -22f);
        var vsText = vSubObj.AddComponent<TextMeshProUGUI>();
        if (fontAsset != null) vsText.font = fontAsset;
        string displaySpecies = !string.IsNullOrEmpty(speciesName) ? speciesName : "Creature";
        vsText.color = new Color(0.26f, 0.16f, 0.10f, 1f);
        vsText.text = $"<b>{displaySpecies}</b> joined your world!";
        vsText.fontSize = 15f;
        vsText.alignment = TextAlignmentOptions.Center;
        vsText.raycastTarget = false;

        List<ParticleData> particles = SpawnCelebrationParticles(panelRect, 32);

        float elapsed = 0f;
        Vector3 boardBaseScale = panelRect.localScale;

        while (elapsed < duration)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            elapsed += dt;

            if (sbRect != null)
            {
                sbRect.localEulerAngles = new Vector3(0f, 0f, -elapsed * 35f);
            }

            if (crestRect != null)
            {
                if (elapsed < 0.5f)
                {
                    float p = elapsed / 0.5f;
                    float scale = Mathf.Sin(p * Mathf.PI * 0.5f);
                    float overshoot = 1f + 0.18f * Mathf.Sin(p * Mathf.PI);
                    crestRect.localScale = Vector3.one * (scale * overshoot);
                }
                else
                {
                    float breath = 1f + 0.03f * Mathf.Sin((elapsed - 0.5f) * 6f);
                    crestRect.localScale = Vector3.one * breath;
                }
            }

            if (panelRect != null)
            {
                if (elapsed < 0.45f)
                {
                    float bump = 1f + 0.06f * Mathf.Sin(elapsed / 0.45f * Mathf.PI);
                    panelRect.localScale = boardBaseScale * bump;
                }
                else
                {
                    panelRect.localScale = boardBaseScale;
                }
            }

            if (biRect != null)
            {
                float heartBeat = 1f + 0.12f * Mathf.Abs(Mathf.Sin(elapsed * 7f));
                biRect.localScale = Vector3.one * heartBeat;
            }

            if (flashImg != null)
            {
                float flashA = Mathf.Clamp01(1f - (elapsed / 0.5f)) * 0.55f;
                flashImg.color = new Color(1f, 0.94f, 0.55f, flashA);
            }

            UpdateCelebrationParticles(particles, dt);
            yield return null;
        }

        if (flashObj != null) Object.Destroy(flashObj);
        for (int i = 0; i < particles.Count; i++)
        {
            if (particles[i].Obj != null) Object.Destroy(particles[i].Obj);
        }
    }

    private static List<ParticleData> SpawnCelebrationParticles(Transform parent, int count)
    {
        var list = new List<ParticleData>(count);
        for (int i = 0; i < count; i++)
        {
            GameObject pObj = new GameObject($"VictoryPart_{i}");
            pObj.transform.SetParent(parent, false);
            RectTransform pRect = pObj.AddComponent<RectTransform>();
            float size = Random.Range(22f, 36f);
            pRect.sizeDelta = new Vector2(size, size);
            pRect.anchoredPosition = new Vector2(Random.Range(-30f, 30f), Random.Range(-10f, 40f));

            Image pImg = pObj.AddComponent<Image>();
            pImg.raycastTarget = false;

            int type = i % 3;
            if (type == 0)
            {
                pImg.sprite = RhythmProceduralSprites.SparkleStar;
                pImg.color = new Color(1f, 0.92f, 0.30f, 1f);
            }
            else if (type == 1)
            {
                pImg.sprite = RhythmProceduralSprites.Heart;
                pImg.color = new Color(0.98f, 0.35f, 0.45f, 1f);
            }
            else
            {
                pImg.sprite = RhythmProceduralSprites.TargetStarburst;
                pImg.color = new Color(1f, 0.85f, 0.25f, 1f);
            }

            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float speed = Random.Range(240f, 520f);
            Vector2 vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed * 0.85f + 60f);

            list.Add(new ParticleData
            {
                Obj = pObj,
                Rect = pRect,
                Img = pImg,
                Velocity = vel,
                RotationSpeed = Random.Range(-180f, 180f),
                Gravity = Random.Range(220f, 380f)
            });
        }
        return list;
    }

    private static void UpdateCelebrationParticles(List<ParticleData> particles, float dt)
    {
        for (int i = 0; i < particles.Count; i++)
        {
            var p = particles[i];
            if (p.Obj == null || p.Rect == null) continue;

            p.Velocity.y -= p.Gravity * dt;
            p.Rect.anchoredPosition += p.Velocity * dt;
            p.Rect.localEulerAngles = new Vector3(0f, 0f, p.Rect.localEulerAngles.z + p.RotationSpeed * dt);

            if (p.Img != null)
            {
                Color c = p.Img.color;
                c.a = Mathf.Clamp01(c.a - dt * 0.35f);
                p.Img.color = c;
            }
        }
    }
}
