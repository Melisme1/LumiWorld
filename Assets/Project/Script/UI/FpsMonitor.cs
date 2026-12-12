using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bộ đo FPS trong game (dùng làm minh chứng NFR-04: ≥ 60 FPS trên máy Windows khuyến nghị).
/// Tự tạo khi chạy game, không cần gắn vào scene.
///   F3: bật / tắt bảng FPS (FPS hiện tại, trung bình, thấp nhất, 1% low).
///   F4: bắt đầu một lần đo mới (xoá số liệu cũ).
///   F5: ghi kết quả ra file CSV trong Application.persistentDataPath (đường dẫn in ra Console).
/// Khi thoát game, nếu đã đo được ít nhất 10 giây, kết quả cũng được tự ghi ra file.
/// Số đo trong Editor (Play Mode) thường thấp hơn bản build; số dùng cho báo cáo nên đo trên bản build.
/// </summary>
public sealed class FpsMonitor : MonoBehaviour
{
    private const float SampleWindowSeconds = 0.5f;
    private const float AutoSaveMinSeconds = 10f;
    private const int TargetFps = 60;

    private static FpsMonitor instance;

    private readonly List<float> frameTimesMs = new List<float>(65536);
    private readonly List<float> perSecondFps = new List<float>(4096);
    private bool visible = true;
    private float windowTime;
    private int windowFrames;
    private float currentFps;
    private float secondTime;
    private int secondFrames;
    private float measuredSeconds;
    private string lastSavedPath;
    private GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("FpsMonitor");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<FpsMonitor>();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.f3Key.wasPressedThisFrame) visible = !visible;
            if (keyboard.f4Key.wasPressedThisFrame) ResetMeasurement();
            if (keyboard.f5Key.wasPressedThisFrame) SaveReport();
        }

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;

        frameTimesMs.Add(dt * 1000f);
        measuredSeconds += dt;

        windowTime += dt;
        windowFrames++;
        if (windowTime >= SampleWindowSeconds)
        {
            currentFps = windowFrames / windowTime;
            windowTime = 0f;
            windowFrames = 0;
        }

        secondTime += dt;
        secondFrames++;
        if (secondTime >= 1f)
        {
            perSecondFps.Add(secondFrames / secondTime);
            secondTime = 0f;
            secondFrames = 0;
        }
    }

    private void ResetMeasurement()
    {
        frameTimesMs.Clear();
        perSecondFps.Clear();
        measuredSeconds = 0f;
        windowTime = secondTime = 0f;
        windowFrames = secondFrames = 0;
        lastSavedPath = null;
        Debug.Log("[FpsMonitor] Bắt đầu lần đo mới.");
    }

    private struct Summary
    {
        public int frames;
        public float seconds, avgFps, minFps, maxFps, low1Fps, low01Fps, pctSecondsAtTarget, avgMs, worstMs;
    }

    private Summary Summarize()
    {
        var s = new Summary { frames = frameTimesMs.Count, seconds = measuredSeconds };
        if (s.frames == 0) return s;

        s.avgFps = s.frames / Mathf.Max(0.0001f, measuredSeconds);
        s.avgMs = measuredSeconds * 1000f / s.frames;

        var sorted = new List<float>(frameTimesMs);
        sorted.Sort();                         // tăng dần: khung chậm nhất ở cuối
        s.worstMs = sorted[sorted.Count - 1];
        s.low1Fps = 1000f / AverageOfSlowest(sorted, 0.01f);
        s.low01Fps = 1000f / AverageOfSlowest(sorted, 0.001f);

        if (perSecondFps.Count > 0)
        {
            s.minFps = float.MaxValue;
            int atTarget = 0;
            foreach (float fps in perSecondFps)
            {
                s.minFps = Mathf.Min(s.minFps, fps);
                s.maxFps = Mathf.Max(s.maxFps, fps);
                if (fps >= TargetFps - 0.5f) atTarget++;
            }
            s.pctSecondsAtTarget = 100f * atTarget / perSecondFps.Count;
        }
        else
        {
            s.minFps = s.maxFps = s.avgFps;
            s.pctSecondsAtTarget = s.avgFps >= TargetFps - 0.5f ? 100f : 0f;
        }
        return s;
    }

    private static float AverageOfSlowest(List<float> sortedAscendingMs, float fraction)
    {
        int count = Mathf.Max(1, Mathf.CeilToInt(sortedAscendingMs.Count * fraction));
        double sum = 0;
        for (int i = sortedAscendingMs.Count - count; i < sortedAscendingMs.Count; i++) sum += sortedAscendingMs[i];
        return (float)(sum / count);
    }

    private void SaveReport()
    {
        if (frameTimesMs.Count == 0) return;
        Summary s = Summarize();
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("metric,value");
        sb.AppendLine("measuredAtLocal," + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", inv));
        sb.AppendLine("build," + (Application.isEditor ? "Editor Play Mode" : "Standalone " + Application.version));
        sb.AppendLine("device," + SystemInfo.deviceModel.Replace(',', ' '));
        sb.AppendLine("cpu," + SystemInfo.processorType.Replace(',', ' '));
        sb.AppendLine("gpu," + SystemInfo.graphicsDeviceName.Replace(',', ' '));
        sb.AppendLine("resolution," + Screen.width + "x" + Screen.height);
        sb.AppendLine("quality," + QualitySettings.names[QualitySettings.GetQualityLevel()]);
        sb.AppendLine("vSyncCount," + QualitySettings.vSyncCount);
        sb.AppendLine("targetFrameRate," + Application.targetFrameRate);
        sb.AppendLine("durationSeconds," + s.seconds.ToString("0.0", inv));
        sb.AppendLine("frames," + s.frames);
        sb.AppendLine("avgFps," + s.avgFps.ToString("0.0", inv));
        sb.AppendLine("minFps1s," + s.minFps.ToString("0.0", inv));
        sb.AppendLine("maxFps1s," + s.maxFps.ToString("0.0", inv));
        sb.AppendLine("low1PctFps," + s.low1Fps.ToString("0.0", inv));
        sb.AppendLine("low0_1PctFps," + s.low01Fps.ToString("0.0", inv));
        sb.AppendLine("avgFrameMs," + s.avgMs.ToString("0.00", inv));
        sb.AppendLine("worstFrameMs," + s.worstMs.ToString("0.00", inv));
        sb.AppendLine("pctSecondsAtOrAbove" + TargetFps + "Fps," + s.pctSecondsAtTarget.ToString("0.0", inv));
        sb.AppendLine();
        sb.AppendLine("second,fps");
        for (int i = 0; i < perSecondFps.Count; i++)
            sb.AppendLine((i + 1) + "," + perSecondFps[i].ToString("0.0", inv));

        string file = "fps_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", inv) + ".csv";
        string path = Path.Combine(Application.persistentDataPath, file);
        try
        {
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            lastSavedPath = path;
            Debug.Log($"[FpsMonitor] Đã ghi kết quả FPS: {path}\n" +
                      $"avg {s.avgFps:0.0} · min {s.minFps:0.0} · 1% low {s.low1Fps:0.0} · {s.pctSecondsAtTarget:0}% số giây ≥ {TargetFps} FPS");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[FpsMonitor] Không ghi được file FPS: " + e.Message);
        }
    }

    private void OnApplicationQuit()
    {
        if (measuredSeconds >= AutoSaveMinSeconds && lastSavedPath == null) SaveReport();
    }

    private void OnGUI()
    {
        if (!visible) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, richText = true };
            style.padding = new RectOffset(8, 8, 6, 6);
        }

        Summary s = Summarize();
        string color = currentFps >= TargetFps - 0.5f ? "#7CFC7C" : currentFps >= 30f ? "#FFD25A" : "#FF6B6B";
        string text =
            $"<b><color={color}>{currentFps:0} FPS</color></b>  ({(currentFps > 0 ? 1000f / currentFps : 0f):0.0} ms)\n" +
            $"avg {s.avgFps:0.0} · min {s.minFps:0.0} · 1% low {s.low1Fps:0.0}\n" +
            $"{s.seconds:0}s đo · {s.pctSecondsAtTarget:0}% giây ≥ {TargetFps}\n" +
            "<size=11>F3 ẩn · F4 đo lại · F5 lưu CSV</size>" +
            (lastSavedPath != null ? "\n<size=11>Đã lưu ✓</size>" : string.Empty);

        GUI.Box(new Rect(Screen.width - 300, Screen.height - 110, 290, 100), text, style);
    }
}
