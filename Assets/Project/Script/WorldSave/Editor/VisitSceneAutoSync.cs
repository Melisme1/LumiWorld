#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// VisitWorld là bản sao của MapBuilding. Mỗi lần MapBuilding đổi (lưu scene, pull code mới) mà quên chạy
/// "Làm mới scene VisitWorld", người thăm đảo sẽ thiếu hệ thống của các đảo mới (IslandRuntimeManager,
/// WetBiomePresentation, DisasterRuntimeManager...) nên đảo Wet / Ember Dune / Frostveil không hiện model.
/// Lớp này tự làm mới VisitWorld khi MapBuilding mới hơn. Tắt được bằng menu Tools/LumiWorld.
/// </summary>
[InitializeOnLoad]
public static class VisitSceneAutoSync
{
    private const string PrefKey = "LumiWorld.VisitSceneAutoSync.Disabled";
    private const string MenuPath = "Tools/LumiWorld/Tự đồng bộ VisitWorld từ MapBuilding";
    private const string MapScene = "Assets/Scenes/MapBuilding.unity";
    private const string VisitScene = "Assets/Scenes/VisitWorld.unity";
    private static bool scheduled;

    static VisitSceneAutoSync()
    {
        EditorSceneManager.sceneSaved += OnSceneSaved;
        Schedule();
    }

    private static bool Enabled => !EditorPrefs.GetBool(PrefKey, false);

    [MenuItem(MenuPath, false, 200)]
    private static void Toggle() => EditorPrefs.SetBool(PrefKey, Enabled);

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    private static void OnSceneSaved(Scene scene)
    {
        if (scene.path == MapScene) Schedule();
    }

    private static void Schedule()
    {
        if (scheduled || !Enabled) return;
        scheduled = true;
        EditorApplication.delayCall += TrySync;
    }

    private static void TrySync()
    {
        scheduled = false;
        if (!Enabled || !File.Exists(MapScene) || !File.Exists(VisitScene)) return;
        if (File.GetLastWriteTimeUtc(VisitScene) >= File.GetLastWriteTimeUtc(MapScene)) return;

        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            // Thử lại sau khi thoát Play Mode / compile xong.
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            return;
        }

        if (WorldSaveTools.RefreshVisitScene(false))
            Debug.Log("[LumiWorld Save] VisitWorld cũ hơn MapBuilding nên đã tự làm mới. Nhớ commit Assets/Scenes/VisitWorld.unity.");
        else
            Debug.LogWarning("[LumiWorld Save] VisitWorld cũ hơn MapBuilding (người thăm đảo sẽ thiếu model đảo Wet/Ember Dune/Frostveil). " +
                             "Lưu scene đang mở rồi chạy Tools > LumiWorld > Làm mới scene VisitWorld từ MapBuilding.");
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        Schedule();
    }
}
#endif
