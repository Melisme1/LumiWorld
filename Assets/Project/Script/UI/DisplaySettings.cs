using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Display options shown in the Settings window: full screen, resolution, graphics quality and
/// frame rate. Quality and frame rate are saved in PlayerPrefs and applied at startup; Unity itself
/// remembers the resolution and full-screen mode between launches. Holds no UI.
/// </summary>
public static class DisplaySettings
{
    private const string QualityKey = "lumi.display.quality";
    private const string FrameRateKey = "lumi.display.frameRate";

    // 0 = follow the monitor (VSync), -1 = no limit, other values are a frame-rate cap.
    private static readonly int[] FrameRateOptions = { 0, 30, 60, 120, -1 };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedSettings()
    {
        if (PlayerPrefs.HasKey(QualityKey)) ApplyQuality(PlayerPrefs.GetInt(QualityKey));
        ApplyFrameRate(FrameRateIndex);
    }

    // ---------- full screen ----------

    public static bool IsFullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

    public static void SetFullscreen(bool fullscreen)
    {
        Screen.SetResolution(Screen.width, Screen.height,
            fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    // ---------- resolution ----------

    /// <summary>Distinct resolutions the monitor supports, smallest first, at least 1024×600.</summary>
    public static List<Vector2Int> Resolutions()
    {
        var list = new List<Vector2Int>();
        foreach (Resolution r in Screen.resolutions)
        {
            var size = new Vector2Int(r.width, r.height);
            if (size.x >= 1024 && size.y >= 600 && !list.Contains(size)) list.Add(size);
        }
        var current = new Vector2Int(Screen.width, Screen.height);
        if (!list.Contains(current)) list.Add(current);
        list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return list;
    }

    public static Vector2Int CurrentResolution => new Vector2Int(Screen.width, Screen.height);

    public static void SetResolution(Vector2Int size)
    {
        Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);
    }

    public static string ResolutionLabel(Vector2Int size) => $"{size.x} × {size.y}";

    // ---------- graphics quality ----------

    public static int QualityCount => QualitySettings.names.Length;
    public static int QualityIndex => QualitySettings.GetQualityLevel();

    public static void SetQuality(int index)
    {
        ApplyQuality(index);
        PlayerPrefs.SetInt(QualityKey, QualitySettings.GetQualityLevel());
        PlayerPrefs.Save();
    }

    /// <summary>Player-facing name of a quality level (the project's levels are named Mobile and PC).</summary>
    public static string QualityLabel(int index)
    {
        string[] names = QualitySettings.names;
        if (index < 0 || index >= names.Length) return "—";
        switch (names[index])
        {
            case "Mobile": return "Performance";
            case "PC": return "High";
            default: return names[index];
        }
    }

    private static void ApplyQuality(int index)
    {
        if (QualitySettings.names.Length == 0) return;
        QualitySettings.SetQualityLevel(Mathf.Clamp(index, 0, QualitySettings.names.Length - 1), true);
        // Changing the quality level can reset VSync, so apply the frame-rate choice again.
        ApplyFrameRate(FrameRateIndex);
    }

    // ---------- frame rate ----------

    public static int FrameRateCount => FrameRateOptions.Length;
    public static int FrameRateIndex => Mathf.Clamp(PlayerPrefs.GetInt(FrameRateKey, 0), 0, FrameRateOptions.Length - 1);

    public static void SetFrameRate(int index)
    {
        index = Mathf.Clamp(index, 0, FrameRateOptions.Length - 1);
        PlayerPrefs.SetInt(FrameRateKey, index);
        PlayerPrefs.Save();
        ApplyFrameRate(index);
    }

    public static string FrameRateLabel(int index)
    {
        int value = FrameRateOptions[Mathf.Clamp(index, 0, FrameRateOptions.Length - 1)];
        if (value == 0) return "VSync";
        if (value < 0) return "Unlimited";
        return value + " FPS";
    }

    private static void ApplyFrameRate(int index)
    {
        int value = FrameRateOptions[Mathf.Clamp(index, 0, FrameRateOptions.Length - 1)];
        QualitySettings.vSyncCount = value == 0 ? 1 : 0;
        Application.targetFrameRate = value > 0 ? value : -1;
    }
}
