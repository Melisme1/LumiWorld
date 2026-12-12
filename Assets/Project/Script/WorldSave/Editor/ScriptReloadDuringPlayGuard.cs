using UnityEditor;
using UnityEngine;

/// <summary>
/// Không cho Unity biên dịch lại script giữa lúc đang Play.
///
/// Mặc định Unity "Recompile And Continue Playing": sửa / pull code trong lúc đang chơi thử thì Unity nạp lại
/// toàn bộ C#, mọi trường private không được serialize trở về giá trị mặc định nhưng game vẫn chạy tiếp.
/// Với ScoreManager điều đó làm bonusScore = 0 (điểm Harmony tụt), danh sách mốc đã thưởng bị xoá và mốc Endless
/// về -1 (lần đổi điểm kế tiếp trao lại cả loạt thẻ thưởng), rồi save ghi đè số sai đó lên máy và lên server.
///
/// Cài đặt này nằm trong EditorPrefs của từng máy (Preferences > General > Script Changes While Playing),
/// nên đặt bằng code để mọi người trong nhóm đều có, mỗi lần mở Unity.
/// </summary>
[InitializeOnLoad]
internal static class ScriptReloadDuringPlayGuard
{
    // Khóa và giá trị của Unity: 0 = Recompile And Continue Playing, 1 = Recompile After Finished Playing,
    // 2 = Stop Playing And Recompile
    private const string PrefKey = "ScriptCompilationDuringPlay";
    private const int RecompileAfterFinishedPlaying = 1;

    static ScriptReloadDuringPlayGuard()
    {
        if (EditorPrefs.GetInt(PrefKey, 0) != 0) return;   // người dùng đã chọn cách an toàn thì giữ nguyên

        EditorPrefs.SetInt(PrefKey, RecompileAfterFinishedPlaying);
        Debug.Log("[LumiWorld Editor] Script Changes While Playing = Recompile After Finished Playing " +
                  "(tránh mất điểm Harmony và nhận lại thẻ thưởng khi code được biên dịch giữa lúc đang Play).");
    }
}
