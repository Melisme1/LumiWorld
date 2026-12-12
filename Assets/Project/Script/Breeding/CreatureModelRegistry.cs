using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Danh sách model thú (file .glb) để nạp được trong bản build, nơi không có AssetDatabase.
/// Asset nằm ở Resources/CreatureModelRegistry. Không điền tay: Tools > LumiWorld > Liên kết model thú lai
/// tự điền, và việc này cũng tự chạy trước mỗi lần build.
/// </summary>
public class CreatureModelRegistry : ScriptableObject
{
    public const string ResourcePath = "CreatureModelRegistry";

    [Serializable]
    public class Entry
    {
        [Tooltip("Tên file model, viết thường, không có đuôi. Ví dụ: florawisp_anm, chimcong_anm.")]
        public string key;
        public GameObject model;
    }

    [SerializeField] private List<Entry> entries = new List<Entry>();

    private Dictionary<string, GameObject> byKey;

    private static CreatureModelRegistry cached;
    private static bool searched;

    public IReadOnlyList<Entry> Entries => entries;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Khi tắt Domain Reload, biến static không tự xóa: đặt lại lúc vào Play Mode
        cached = null;
        searched = false;
    }

    /// <summary>
    /// Tìm model theo tên file hoặc đường dẫn, ví dụ "Florawisp_anm" hoặc
    /// "Assets/Project/Resources/CreatureModels/Florawisp_anm.prefab". Trả về null nếu không có.
    /// </summary>
    public static GameObject Find(string nameOrPath)
    {
        string key = ToKey(nameOrPath);
        if (string.IsNullOrEmpty(key)) return null;

        if (!searched)
        {
            searched = true;
            cached = Resources.Load<CreatureModelRegistry>(ResourcePath);
        }
        return cached != null ? cached.Get(key) : null;
    }

    public static string ToKey(string nameOrPath)
    {
        if (string.IsNullOrEmpty(nameOrPath)) return null;
        string clean = nameOrPath.Replace('\\', '/');
        int slash = clean.LastIndexOf('/');
        if (slash >= 0) clean = clean.Substring(slash + 1);
        int dot = clean.LastIndexOf('.');
        if (dot > 0) clean = clean.Substring(0, dot);
        return clean.Trim().ToLowerInvariant();
    }

    public GameObject Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (byKey == null) Build();
        return byKey.TryGetValue(key, out GameObject model) ? model : null;
    }

    public void SetEntries(List<Entry> list)
    {
        entries = list ?? new List<Entry>();
        byKey = null;
    }

    private void Build()
    {
        byKey = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        foreach (Entry entry in entries)
        {
            if (entry == null || entry.model == null || string.IsNullOrEmpty(entry.key)) continue;
            byKey[entry.key] = entry.model;
        }
    }
}
