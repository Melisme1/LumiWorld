using System.Collections;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full-screen loading screen used when entering the game from the Main Menu.
/// It survives the scene change, loads the scene asynchronously with a progress bar, then waits until
/// the island is rebuilt (WorldSaveSystem.IsWorldReady) before fading out, so the player never sees a
/// half-built island. Call <see cref="Show"/> before slow work (cloud sync, new world), then
/// <see cref="LoadScene"/>; call <see cref="Hide"/> if that work fails.
/// </summary>
public sealed class LoadingScreen : MonoBehaviour
{
    private const float MinVisibleSeconds = 0.8f;
    private const float WorldReadyTimeoutSeconds = 20f;
    private const float FadeSeconds = 0.35f;
    private const float TipSeconds = 4f;

    private static readonly string[] Tips =
    {
        "Water dry land with a Rain card before placing Nature.",
        "Three or more matching hexes at the same height form a habitat.",
        "Creatures keep producing while you are away.",
        "Feed hungry creatures or build a Granary Post to feed them automatically.",
        "Play Rain on a burning tile to put the fire out.",
        "Reach a Harmony milestone to buy new land for your island.",
        "Share your island on the World Map so others can visit and trade.",
    };

    private static LoadingScreen instance;

    private CanvasGroup group;
    private RectTransform spinner;
    private RectTransform barFill;
    private TextMeshProUGUI statusText;
    private TextMeshProUGUI percentText;
    private TextMeshProUGUI tipText;
    private float shownAt;
    private float displayedProgress;
    private float targetProgress;
    private float nextTipAt;
    private int tipIndex;
    private bool loading;

    public static bool IsShowing => instance != null;

    /// <summary>Shows the screen (or updates its message) without loading anything yet.</summary>
    public static void Show(string message)
    {
        if (instance == null) instance = Create();
        instance.statusText.text = message;
        instance.targetProgress = Mathf.Max(instance.targetProgress, 0.05f);
    }

    /// <summary>Loads a scene behind the screen and hides it once the island is ready.</summary>
    public static void LoadScene(string sceneName, string message = "Loading your island...")
    {
        Show(message);
        if (instance.loading) return;
        instance.loading = true;
        instance.StartCoroutine(instance.LoadRoutine(sceneName));
    }

    /// <summary>Removes the screen at once, e.g. when creating a new world failed.</summary>
    public static void Hide()
    {
        if (instance == null) return;
        Destroy(instance.gameObject);
        instance = null;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        // Ease the bar toward the real progress so it never jumps or stalls visibly.
        displayedProgress = Mathf.MoveTowards(displayedProgress, targetProgress, Time.unscaledDeltaTime * 1.2f);
        barFill.anchorMax = new Vector2(Mathf.Clamp01(displayedProgress), 1f);
        percentText.text = Mathf.RoundToInt(displayedProgress * 100f) + "%";
        spinner.Rotate(0f, 0f, -120f * Time.unscaledDeltaTime);

        if (Time.unscaledTime >= nextTipAt)
        {
            nextTipAt = Time.unscaledTime + TipSeconds;
            tipIndex = (tipIndex + 1) % Tips.Length;
            tipText.text = "Tip: " + Tips[tipIndex];
        }
    }

    private IEnumerator LoadRoutine(string sceneName)
    {
        // One frame so the screen is drawn before the scene load starts using the main thread.
        yield return null;

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            Debug.LogError($"[LumiWorld Loading] Scene '{sceneName}' could not be loaded. Is it in Build Settings?");
            Hide();
            yield break;
        }

        op.allowSceneActivation = false;
        while (op.progress < 0.9f)
        {
            targetProgress = Mathf.Lerp(0.1f, 0.7f, op.progress / 0.9f);
            yield return null;
        }

        targetProgress = 0.75f;
        statusText.text = "Building your island...";
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;

        // The new scene rebuilds the island from the save over a few frames; wait for it.
        float waitUntil = Time.unscaledTime + WorldReadyTimeoutSeconds;
        WorldSaveSystem world = null;
        float noWorldUntil = Time.unscaledTime + 1f;
        while (Time.unscaledTime < waitUntil)
        {
            if (world == null) world = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance : FindAnyObjectByType<WorldSaveSystem>();
            if (world != null && world.IsWorldReady) break;
            if (world == null && Time.unscaledTime > noWorldUntil) break;   // scene without an island
            targetProgress = Mathf.MoveTowards(targetProgress, 0.95f, Time.unscaledDeltaTime * 0.15f);
            yield return null;
        }

        targetProgress = 1f;
        statusText.text = "Ready!";
        while (displayedProgress < 0.999f || Time.unscaledTime - shownAt < MinVisibleSeconds) yield return null;
        yield return new WaitForSecondsRealtime(0.15f);

        for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / FadeSeconds;
            yield return null;
        }
        Destroy(gameObject);
    }

    // =========================================================
    // BUILD
    // =========================================================

    private static LoadingScreen Create()
    {
        var root = new GameObject("LoadingScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(CanvasGroup));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var screen = root.AddComponent<LoadingScreen>();
        screen.group = root.GetComponent<CanvasGroup>();
        screen.group.blocksRaycasts = true;   // nothing behind can be clicked while loading
        screen.shownAt = Time.unscaledTime;
        screen.nextTipAt = Time.unscaledTime + TipSeconds;
        screen.tipIndex = Random.Range(0, Tips.Length);
        RectTransform rt = (RectTransform)root.transform;

        // Background: deep leaf green with a lighter glow in the middle.
        Image background = NewImage("Background", rt, new Color32(32, 58, 46, 255));
        LumiWorldUITheme.Stretch(background.rectTransform);
        background.raycastTarget = true;
        Image glow = NewImage("Glow", rt, new Color32(83, 134, 95, 90));
        glow.sprite = LumiWorldUITheme.GetCircleSprite();
        glow.rectTransform.sizeDelta = new Vector2(1500f, 1500f);

        // Spinning hexagon above the title.
        Image hex = NewImage("Spinner", rt, new Color32(229, 182, 87, 255));
        hex.sprite = HexRingSprite();
        hex.rectTransform.sizeDelta = new Vector2(96f, 96f);
        hex.rectTransform.anchoredPosition = new Vector2(0f, 190f);
        screen.spinner = hex.rectTransform;

        TextMeshProUGUI title = LumiWorldUITheme.CreateLabel(rt, "Title", "LumiWorld", 84f, Color.white,
            headingFont: true, align: TextAlignmentOptions.Center);
        Center(title.rectTransform, new Vector2(900f, 110f), new Vector2(0f, 70f));

        TextMeshProUGUI subtitle = LumiWorldUITheme.CreateLabel(rt, "Subtitle", "Every island is a story of its own",
            22f, new Color32(217, 232, 200, 255), align: TextAlignmentOptions.Center);
        Center(subtitle.rectTransform, new Vector2(900f, 34f), new Vector2(0f, 0f));

        // Progress bar.
        Image track = LumiWorldUITheme.CreateRoundedSurface(rt, "BarTrack", new Color(1f, 1f, 1f, 0.16f), Color.clear,
            radius: 9, borderThickness: 0f, shadowDepth: 0f);
        Center(track.rectTransform, new Vector2(620f, 18f), new Vector2(0f, -110f));
        Image fill = LumiWorldUITheme.CreateRoundedSurface(track.transform, "BarFill", new Color32(229, 182, 87, 255), Color.clear,
            radius: 9, borderThickness: 0f, shadowDepth: 0f);
        RectTransform fillRt = fill.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
        screen.barFill = fillRt;

        screen.statusText = LumiWorldUITheme.CreateLabel(rt, "Status", "Loading...", 22f, Color.white,
            align: TextAlignmentOptions.MidlineLeft);
        Center(screen.statusText.rectTransform, new Vector2(520f, 32f), new Vector2(-50f, -150f));
        screen.percentText = LumiWorldUITheme.CreateLabel(rt, "Percent", "0%", 22f, new Color32(229, 182, 87, 255),
            headingFont: true, align: TextAlignmentOptions.MidlineRight);
        Center(screen.percentText.rectTransform, new Vector2(100f, 32f), new Vector2(260f, -150f));

        screen.tipText = LumiWorldUITheme.CreateLabel(rt, "Tip", "Tip: " + Tips[screen.tipIndex], 19f,
            new Color32(217, 232, 200, 230), align: TextAlignmentOptions.Center, wrap: true);
        RectTransform tipRt = screen.tipText.rectTransform;
        tipRt.anchorMin = tipRt.anchorMax = new Vector2(0.5f, 0f);
        tipRt.pivot = new Vector2(0.5f, 0f);
        tipRt.sizeDelta = new Vector2(1100f, 60f);
        tipRt.anchoredPosition = new Vector2(0f, 60f);
        return screen;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Center(RectTransform rt, Vector2 size, Vector2 position)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    private static Sprite hexRing;

    /// <summary>Pointy-top hexagon outline drawn once into a small texture.</summary>
    private static Sprite HexRingSprite()
    {
        if (hexRing != null) return hexRing;
        const int size = 128;
        const float outer = 52f, thickness = 9f;   // apothem; corners reach 52 / cos30 = 60 px
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        Vector2 center = new Vector2(size / 2f, size / 2f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = HexDistance(new Vector2(x + 0.5f, y + 0.5f) - center);
                // Signed distance to the ring band, softened over one pixel for smooth edges.
                float band = Mathf.Abs(d - (outer - thickness / 2f)) - thickness / 2f;
                byte a = (byte)(Mathf.Clamp01(0.5f - band) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        texture.SetPixels32(pixels);
        texture.Apply();
        hexRing = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return hexRing;
    }

    /// <summary>
    /// Distance from the centre to the hexagon's sides (apothem units) for a pointy-top hexagon:
    /// flat sides left and right, corners at the top and bottom.
    /// </summary>
    private static float HexDistance(Vector2 p)
    {
        float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
        return Mathf.Max(x, 0.5f * x + 0.8660254f * y);
    }
}
