using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bảng xếp hạng (nút Leaderboard ở hàng trên bên phải, chỉ trên đảo của mình).
/// Hai bảng "mọi thời đại", gộp chung mọi loại đảo, do server tính (GET /api/v1/leaderboards/{board}):
/// Harmony (totalHarmony trong save) và Achievements (số thành tựu, cột mốc đã nhận).
/// Hiện top 50; nếu mình ở ngoài top thì thêm "…" và 3 người trên, 3 người dưới mình. Dòng của mình được tô sáng.
/// Bấm "Visit" ở một dòng để thăm đảo người đó (cần người đó đã chia sẻ đảo lên World Map).
/// EconomyHUD tự tạo. Chữ hiện ra là tiếng Anh.
/// </summary>
public class LeaderboardUI : MonoBehaviour
{
    private const float PanelWidth = 640f;
    private const float PanelHeight = 640f;
    private const float RowHeight = 46f;
    private const int TopCount = 50;

    private static readonly (string Id, string Label)[] Boards = { ("harmony", "Harmony"), ("achievements", "Achievements") };

    private static readonly Color MeRowColor = new Color(1f, 0.93f, 0.74f, 1f);
    private static readonly Color RowColor = LumiWorldUITheme.Surface;
    private static readonly Color TabIdle = LumiWorldUITheme.Well;
    private static readonly Color Gold = new Color(0.89f, 0.66f, 0.13f, 1f);
    private static readonly Color Silver = new Color(0.62f, 0.64f, 0.68f, 1f);
    private static readonly Color Bronze = new Color(0.72f, 0.45f, 0.24f, 1f);

    public static LeaderboardUI Instance { get; private set; }

    private GameObject window;
    private RectTransform tabRow;
    private RectTransform content;
    private ScrollRect scroll;
    private TextMeshProUGUI headerText;
    private TextMeshProUGUI meText;
    private TextMeshProUGUI statusText;

    private string board = "harmony";
    private int loadVersion;
    private bool visiting;

    public bool IsOpen => window != null && window.activeSelf;

    private void Awake() => Instance = this;

    private void Start() => BuildWindow();

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (window != null) EconomyHUD.UnregisterWindow(window);
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (window == null || IsOpen) return;
        transform.SetAsLastSibling();
        window.SetActive(true);
        EconomyHUD.BringWindowToFront(window);
        // Điểm Harmony trên server lấy từ save: ghi save trước để bảng thấy số mới nhất của mình
        if (ScoreManager.Instance != null && AchievementManager.HasInstance)
            AchievementManager.Instance.SyncHarmonyFromIslandScore(ScoreManager.Instance.CurrentScore);
        if (EconomySaveSystem.Instance != null) EconomySaveSystem.Instance.SaveNow();
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        window.SetActive(false);
        EconomyHUD.MarkWindowClosed();
    }

    private void SelectBoard(string id)
    {
        if (board == id) return;
        board = id;
        Load();
    }

    private void Load()
    {
        RenderTabs();
        EconomyHUD.ClearChildren(content);
        meText.text = string.Empty;
        SetStatus(AuthSession.IsLoggedIn ? "Loading…" : "Log in to see the leaderboard.", false);
        if (AuthSession.IsLoggedIn) StartCoroutine(LoadRoutine(board, ++loadVersion));
    }

    private IEnumerator LoadRoutine(string id, int version)
    {
        // Harmony trên bảng đọc từ save đã lên server: gửi ngay save vừa ghi (Open → SaveNow) rồi mới tải bảng,
        // không thì bảng hiện số của lần gửi trước (save chỉ tự gửi sau 10 giây yên tĩnh).
        yield return SaveSync.FlushPendingUpload();
        if (version != loadVersion || !IsOpen) yield break;

        LeaderboardResponse result = null;
        ApiError failure = null;
        yield return ApiClient.Get<LeaderboardResponse>($"/api/v1/leaderboards/{id}?limit={TopCount}", true,
            r => result = r, e => failure = e);
        // Đã đổi tab hoặc mở lại trong lúc chờ: bỏ kết quả cũ
        if (version != loadVersion || !IsOpen) yield break;

        if (result == null)
        {
            SetStatus(MarketSync.Describe(failure), true);
            yield break;
        }
        Render(result);
    }

    // =========================================================
    // HIỆN DANH SÁCH
    // =========================================================

    private void Render(LeaderboardResponse data)
    {
        EconomyHUD.ClearChildren(content);
        string label = string.IsNullOrEmpty(data.scoreLabel) ? data.name : data.scoreLabel;
        headerText.text = label;

        var rows = new List<LeaderboardEntryDto>(data.items);
        // Không đồng hạng: server trả top đã sắp theo điểm, bằng điểm thì ai đạt trước đứng trên,
        // nên hạng hiển thị = vị trí trong danh sách (1, 2, 3…), kể cả khi server còn gửi hạng trùng (rank()).
        for (int i = 0; i < rows.Count; i++) rows[i].rank = i + 1;
        bool meInTop = data.HasMe && rows.Exists(r => r.isMe);
        if (meInTop) data.me.rank = rows.Find(r => r.isMe).rank;
        int y = 0;
        foreach (LeaderboardEntryDto entry in rows) AddRow(entry, ref y);

        // Mình ở ngoài top: thêm dấu "…" rồi những người quanh mình
        if (data.HasMe && !meInTop && data.around.Count > 0)
        {
            AddGap(ref y);
            foreach (LeaderboardEntryDto entry in data.around) AddRow(entry, ref y);
        }
        content.sizeDelta = new Vector2(0f, -y);
        scroll.verticalNormalizedPosition = 1f;

        meText.text = data.HasMe
            ? $"Your rank: #{Format(data.me.rank)} of {Format(data.total)}   ·   {Format(data.me.score)} {label}"
            : data.board == "achievements"
                ? "You are not ranked yet: claim an achievement to join."
                : "You are not ranked yet: grow your Harmony to join.";
        SetStatus(rows.Count == 0 ? "No players on this leaderboard yet." : string.Empty, false);
    }

    private void AddRow(LeaderboardEntryDto entry, ref int y)
    {
        RectTransform row = EconomyHUD.CreateRect("Row_" + entry.rank, content);
        SetTopStretch(row, y, RowHeight - 4f);
        y -= (int)RowHeight;
        EconomyHUD.CreatePanel(row, entry.isMe ? MeRowColor : RowColor);

        // Hạng: 1-3 có huy hiệu màu, còn lại là số
        if (entry.rank >= 1 && entry.rank <= 3)
        {
            Image medal = EconomyHUD.CreateIcon("Medal", row, LumiWorldUITheme.RankGlyph((int)entry.rank), 28f, 14f);
            medal.color = entry.rank == 1 ? Gold : entry.rank == 2 ? Silver : Bronze;
        }
        TextMeshProUGUI rank = EconomyHUD.CreateText("Rank", row, 17f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
        Place(rank.rectTransform, entry.rank <= 3 ? 46f : 8f, entry.rank <= 3 ? 34f : 72f);
        rank.text = entry.rank <= 3 ? string.Empty : "#" + Format(entry.rank);

        TextMeshProUGUI name = EconomyHUD.CreateText("Name", row, 17f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
        Place(name.rectTransform, 88f, 280f);
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Ellipsis;
        name.text = entry.isMe ? entry.displayName + "  (you)" : entry.displayName;

        TextMeshProUGUI score = EconomyHUD.CreateText("Score", row, 18f, LumiWorldUITheme.Text, TextAlignmentOptions.Right);
        Place(score.rectTransform, 372f, 110f);
        score.text = Format(entry.score);

        if (!entry.isMe && !WorldLaunch.IsVisit && !VisitSession.Active)
        {
            RectTransform visit = EconomyHUD.CreateRect("Visit", row);
            visit.anchorMin = visit.anchorMax = visit.pivot = new Vector2(1f, 0.5f);
            visit.anchoredPosition = new Vector2(-10f, 0f);
            visit.sizeDelta = new Vector2(78f, 32f);
            string playerId = entry.playerId;
            string displayName = entry.displayName;
            EconomyHUD.AddButton(visit, LumiWorldUITheme.Primary).onClick.AddListener(() => VisitIsland(playerId, displayName));
            TextMeshProUGUI visitLabel = EconomyHUD.CreateText("Label", visit, 14f, Color.white, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(visitLabel.rectTransform);
            visitLabel.text = "Visit";
        }
    }

    private void AddGap(ref int y)
    {
        TextMeshProUGUI dots = EconomyHUD.CreateText("Gap", content, 20f, LumiWorldUITheme.Muted, TextAlignmentOptions.Center);
        SetTopStretch(dots.rectTransform, y, 26f);
        dots.text = "…";
        y -= 30;
    }

    private void VisitIsland(string playerId, string displayName)
    {
        if (visiting || string.IsNullOrEmpty(playerId)) return;
        visiting = true;
        SetStatus($"Opening {displayName}'s island…", false);
        StartCoroutine(VisitRoutine(playerId, displayName));
    }

    private IEnumerator VisitRoutine(string playerId, string displayName)
    {
        string failure = null;
        yield return WorldShareService.Visit(playerId, message => failure = message);
        visiting = false;
        // Thành công thì scene đổi sang VisitWorld; chỉ còn ở đây khi không thăm được (thường là chưa chia sẻ đảo)
        if (failure != null && this != null)
            SetStatus($"Can't visit {displayName}'s island: {failure}", true);
    }

    // =========================================================
    // DỰNG UI
    // =========================================================

    private void BuildWindow()
    {
        RectTransform windowRect = EconomyHUD.CreateRect("LeaderboardWindow", transform);
        EconomyHUD.Stretch(windowRect);
        window = windowRect.gameObject;

        RectTransform backdrop = EconomyHUD.CreateRect("Backdrop", windowRect);
        EconomyHUD.Stretch(backdrop);
        EconomyHUD.AddButton(backdrop, LumiWorldUITheme.Backdrop).onClick.AddListener(Close);

        RectTransform panel = EconomyHUD.CreateRect("Panel", windowRect);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        EconomyHUD.CreatePanel(panel, LumiWorldUITheme.Window).raycastTarget = true;
        LumiWorldUITheme.AddSoftElevation(panel.gameObject, 4f, 0.18f);

        TextMeshProUGUI title = EconomyHUD.CreateText("Title", panel, 26f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
        if (LumiWorldUITheme.Heading != null) title.font = LumiWorldUITheme.Heading;
        SetTopLeft(title.rectTransform, new Vector2(24f, -18f), new Vector2(PanelWidth - 160f, 36f));
        title.text = "Leaderboard";

        RectTransform close = EconomyHUD.CreateRect("Close", panel);
        SetTopLeft(close, new Vector2(PanelWidth - 112f, -16f), new Vector2(92f, 38f));
        EconomyHUD.AddButton(close, LumiWorldUITheme.Well).onClick.AddListener(Close);
        TextMeshProUGUI closeLabel = EconomyHUD.CreateText("Label", close, 17f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(closeLabel.rectTransform);
        closeLabel.text = "Close";

        TextMeshProUGUI note = EconomyHUD.CreateText("Note", panel, 14f, LumiWorldUITheme.Muted, TextAlignmentOptions.Left);
        SetTopLeft(note.rectTransform, new Vector2(24f, -56f), new Vector2(PanelWidth - 48f, 22f));
        note.text = "All-time ranking across every island.";

        tabRow = EconomyHUD.CreateRect("Tabs", panel);
        SetTopLeft(tabRow, new Vector2(24f, -86f), new Vector2(PanelWidth - 48f, 40f));

        headerText = EconomyHUD.CreateText("ScoreHeader", panel, 14f, LumiWorldUITheme.Muted, TextAlignmentOptions.Right);
        SetTopLeft(headerText.rectTransform, new Vector2(24f, -134f), new Vector2(482f, 20f)); // mép phải thẳng cột điểm

        // Danh sách cuộn
        RectTransform viewport = EconomyHUD.CreateRect("Viewport", panel);
        SetTopLeft(viewport, new Vector2(24f, -158f), new Vector2(PanelWidth - 48f, 380f));
        viewport.gameObject.AddComponent<RectMask2D>();
        Image hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f); // để cuộn bằng chuột ở khoảng trống

        content = EconomyHUD.CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        meText = EconomyHUD.CreateText("Me", panel, 17f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
        SetTopLeft(meText.rectTransform, new Vector2(24f, -548f), new Vector2(PanelWidth - 48f, 26f));

        statusText = EconomyHUD.CreateText("Status", panel, 14f, LumiWorldUITheme.Muted, TextAlignmentOptions.TopLeft);
        SetTopLeft(statusText.rectTransform, new Vector2(24f, -580f), new Vector2(PanelWidth - 48f, 44f));
        statusText.textWrappingMode = TextWrappingModes.Normal;

        EconomyHUD.RegisterWindow(window, Close);
        window.SetActive(false);
    }

    private void RenderTabs()
    {
        EconomyHUD.ClearChildren(tabRow);
        for (int i = 0; i < Boards.Length; i++)
        {
            (string id, string label) = Boards[i];
            bool active = id == board;
            RectTransform tab = EconomyHUD.CreateRect("Tab_" + id, tabRow);
            SetTopLeft(tab, new Vector2(i * 196f, 0f), new Vector2(184f, 40f));
            EconomyHUD.AddButton(tab, active ? LumiWorldUITheme.Primary : TabIdle).onClick.AddListener(() => SelectBoard(id));
            TextMeshProUGUI text = EconomyHUD.CreateText("Label", tab, 16f, active ? Color.white : LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(text.rectTransform);
            text.text = label;
        }
    }

    private void SetStatus(string message, bool warning)
    {
        if (statusText == null) return;
        statusText.text = message;
        statusText.color = warning ? LumiWorldUITheme.Error : LumiWorldUITheme.Muted;
    }

    // Cột trong một dòng: neo trái, cao hết dòng
    private static void Place(RectTransform rect, float x, float width)
    {
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.sizeDelta = new Vector2(width, 0f);
    }

    private static void SetTopStretch(RectTransform rect, float y, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(0f, height);
    }

    private static void SetTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static string Format(long value) => value.ToString("#,0", CultureInfo.InvariantCulture);
}
