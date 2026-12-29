using System.Collections;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// LumiWorld splash shown once when the game starts: real island tiles drop onto the sea and lock together, the name rises
/// letter by letter, then the picture breaks into hexes that shrink away and reveal the menu.
/// Always plays to the end; clicks are swallowed until it is gone. Only runs when the first scene is the menu or the login screen, so pressing
/// Play directly in MapBuilding while developing is not delayed.
/// </summary>
public sealed class SplashIntro : MonoBehaviour
{
    private const float LetterDelay = 0.05f;
    private const float LetterSeconds = 0.3f;
    private const float HoldAfterTitle = 1.1f;
    private const float UnitySplashTimeout = 10f;
    private static readonly Color TitleColor = new Color32(255, 246, 226, 255);
    private static readonly Color TitleShade = new Color32(16, 52, 66, 255);
    private static readonly Color NightSea = new Color32(16, 52, 96, 255);
    private const float FinishedTime = 9f;
    private static readonly Vector3 StageOrigin = new Vector3(0f, -500f, 0f); // out of sight of the menu camera

    private SplashDiorama diorama;
    private RenderTexture picture;
    private SplashHoneycomb honeycomb;
    private TextMeshProUGUI[] titles;
    private Vector3[][][] titleVertices;
    private float titleStart;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ShowOnLaunch()
    {
        if (Application.isBatchMode) return;
        string scene = SceneManager.GetActiveScene().name;
        if (scene != "MainMenu" && scene != "Login") return;
        var stage = Resources.Load<SplashStage>(SplashStage.ResourcePath);
        if (stage == null || stage.pieces.Count == 0) return;
        Create(stage);
    }

    private IEnumerator Start()
    {
        CacheTitles();
        Pose(0f, -1f);
#if !UNITY_EDITOR
        // Unity's own splash (if enabled in Player Settings) draws first; start counting only after it.
        for (float waited = 0f; !SplashScreen.isFinished && waited < UnitySplashTimeout; waited += Time.unscaledDeltaTime)
            yield return null;
#endif
        // Draw the finished island for a few frames behind a plain cover, so its meshes and shaders are loaded
        // before the first tile falls.
        for (int i = 0; i < 4; i++)
        {
            diorama.SetTime(FinishedTime);
            yield return null;
        }
        Pose(0f, -1f);
        yield return null;
        honeycomb.color = Color.white;
        honeycomb.SetPicture(picture);

        float time = 0f, revealAt = titleStart + LetterDelay * 9 + LetterSeconds + HoldAfterTitle;
        int landed = 0;
        while (time < revealAt)
        {
            time += Step();
            Pose(time, -1f);
            int now = diorama.LandedCount(time);
            if (now > landed) GameAudioManager.Instance?.PlayPlace();
            landed = now;
            yield return null;
        }

        for (float reveal = 0f; reveal < SplashHoneycomb.RevealSeconds; reveal += Step())
        {
            time += Step();
            Pose(time, reveal);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        diorama?.Dispose();
        if (picture != null)
        {
            picture.Release();
            Destroy(picture);
        }
    }

    private void Pose(float time, float reveal)
    {
        diorama.SetTime(time);
        honeycomb.SetReveal(reveal);
        PoseTitles(time, 1f - Smooth(reveal / 0.22f));
    }

    // =========================================================
    // TITLE: letters rise one after another
    // =========================================================

    private void CacheTitles()
    {
        titleVertices = new Vector3[titles.Length][][];
        for (int t = 0; t < titles.Length; t++)
        {
            titles[t].ForceMeshUpdate();
            TMP_MeshInfo[] meshes = titles[t].textInfo.meshInfo;
            titleVertices[t] = new Vector3[meshes.Length][];
            for (int i = 0; i < meshes.Length; i++) titleVertices[t][i] = (Vector3[])meshes[i].vertices.Clone();
        }
    }

    private void PoseTitles(float time, float visible)
    {
        for (int t = 0; t < titles.Length; t++)
        {
            TMP_TextInfo info = titles[t].textInfo;
            Color32 color = titles[t].color;
            byte opaque = color.a;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo letter = info.characterInfo[i];
                if (!letter.isVisible) continue;
                float k = Smooth((time - titleStart - LetterDelay * i) / LetterSeconds);
                var drop = new Vector3(0f, -46f * (1f - k), 0f);
                color.a = (byte)(opaque * k * visible);
                Vector3[] source = titleVertices[t][letter.materialReferenceIndex];
                TMP_MeshInfo mesh = info.meshInfo[letter.materialReferenceIndex];
                for (int v = 0; v < 4; v++)
                {
                    mesh.vertices[letter.vertexIndex + v] = source[letter.vertexIndex + v] + drop;
                    mesh.colors32[letter.vertexIndex + v] = color;
                }
            }
            titles[t].UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }
    }

    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    // Loading hitches must not eat the animation.
    private static float Step() => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

    private static void Create(SplashStage stage)
    {
        var root = new GameObject("SplashIntro", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(root); // the menu may switch to the login scene meanwhile
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 3000; // above LoadingScreen (2000)
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var splash = root.AddComponent<SplashIntro>();
        splash.picture = new RenderTexture(Mathf.Max(64, Screen.width), Mathf.Max(64, Screen.height), 24) { antiAliasing = 4 };
        splash.diorama = new SplashDiorama(stage, splash.picture, StageOrigin);
        DontDestroyOnLoad(splash.diorama.Root);
        splash.diorama.Activate(muteSceneLights: true);
        splash.titleStart = splash.diorama.BuiltAt + 0.05f;

        splash.honeycomb = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(SplashHoneycomb))
            .GetComponent<SplashHoneycomb>();
        splash.honeycomb.transform.SetParent(root.transform, false);
        LumiWorldUITheme.Stretch(splash.honeycomb.rectTransform);
        splash.honeycomb.raycastTarget = true; // clicks during the splash must not press a menu button
        splash.honeycomb.color = NightSea; // plain until the picture is ready

        splash.titles = new[]
        {
            CreateTitle(root.transform, "TitleShade", TitleShade, new Vector2(0f, -397f)),
            CreateTitle(root.transform, "Title", TitleColor, new Vector2(0f, -390f)),
        };
    }

    private static TextMeshProUGUI CreateTitle(Transform parent, string name, Color color, Vector2 position)
    {
        TextMeshProUGUI title = LumiWorldUITheme.CreateLabel(parent, name, "LumiWorld", 128f, color,
            headingFont: true, align: TextAlignmentOptions.Center);
        title.overflowMode = TextOverflowModes.Overflow;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.raycastTarget = false;
        RectTransform rect = title.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1200f, 170f);
        rect.anchoredPosition = position;
        return title;
    }
}
