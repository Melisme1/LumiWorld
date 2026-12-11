using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Model thú lai là prefab trong Resources/CreatureModels (bản Remaster hybrid của Acs; trước đây là file .glb). Các thẻ thú lai đang trỏ tới object con
/// không tồn tại trong file .glb, nên trong bản build prefabToPlace bằng null và thú không hiện.
/// Trong Editor lỗi bị che vì BreedingManager tự nạp lại model bằng AssetDatabase lúc chạy.
///
/// Công cụ này gán lại đúng model gốc của file .glb cho mọi thẻ thú lai, và điền
/// Resources/CreatureModelRegistry để code chạy trong bản build tìm được model.
/// Tự chạy trước mỗi lần build; cũng chạy tay được ở Tools > LumiWorld > Liên kết model thú lai.
/// </summary>
public class HybridCreatureModelLinker : IPreprocessBuildWithReport
{
    private const string RegistryAssetPath = "Assets/Project/Resources/CreatureModelRegistry.asset";

    // cardID của thẻ -> file model
    private static readonly (string cardId, string modelPath)[] Models =
    {
        // 12 thú lai của bản Remaster hybrid (Acs, HybridRosterSetupUtility)
        ("creature_florawisp",     "Assets/Project/Resources/CreatureModels/Florawisp_anm.prefab"),
        ("creature_breezehorn",    "Assets/Project/Resources/CreatureModels/Breezehorn_anm.prefab"),
        ("creature_silenepuff",    "Assets/Project/Resources/CreatureModels/Silenepuff_anm.prefab"),
        ("creature_prismagale",    "Assets/Project/Resources/CreatureModels/Prismagale_anm.prefab"),
        ("creature_pinepang",      "Assets/Project/Resources/CreatureModels/Pinepang_anm.prefab"),
        ("creature_sylvaegis",     "Assets/Project/Resources/CreatureModels/Sylvaegis_anm.prefab"),
        ("creature_rilljay",       "Assets/Project/Resources/CreatureModels/Rilljay_anm.prefab"),
        ("creature_karstshell",    "Assets/Project/Resources/CreatureModels/Karstshell_anm.prefab"),
        ("creature_koipetal",      "Assets/Project/Resources/CreatureModels/Koipetal_anm.prefab"),
        ("creature_seraphin",      "Assets/Project/Resources/CreatureModels/Seraphin_anm.prefab"),
        ("creature_quetzalcroak",  "Assets/Project/Resources/CreatureModels/Quetzalcroak_anm.prefab"),
        ("creature_tropiflora",    "Assets/Project/Resources/CreatureModels/Tropiflora_anm.prefab"),
        ("creature_peacock",      "Assets/Project/Resources/CreatureModels/chimcong_anm.prefab"),
    };

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var missing = new List<string>();
        int fixedCards = Link(missing);
        Debug.Log($"[LumiWorld Build] Liên kết model thú lai: sửa {fixedCards} thẻ.");
        int addedCards = AddMissingCardsToCatalogs();
        if (addedCards > 0)
            Debug.Log($"[LumiWorld Build] Bổ sung {addedCards} thẻ còn thiếu vào CardCatalog.");
        if (missing.Count > 0)
        {
            Debug.LogWarning("[LumiWorld Build] Không nạp được model, thú này sẽ không hiện trong bản build:\n  " +
                             string.Join("\n  ", missing));
        }
    }

    [MenuItem("Tools/LumiWorld/Liên kết model thú lai")]
    private static void LinkFromMenu()
    {
        var missing = new List<string>();
        int fixedCards = Link(missing);
        int addedCards = AddMissingCardsToCatalogs();
        string message = $"Đã sửa {fixedCards} thẻ thú lai và cập nhật CreatureModelRegistry.\n" +
                         $"Bổ sung {addedCards} thẻ còn thiếu vào CardCatalog.";
        if (missing.Count > 0) message += "\n\nKhông nạp được:\n" + string.Join("\n", missing);
        EditorUtility.DisplayDialog("LumiWorld", message, "OK");
    }

    /// <summary>Gán model cho thẻ thú lai và điền registry. Trả về số thẻ đã sửa.</summary>
    public static int Link(List<string> missing)
    {
        var modelByCardId = new Dictionary<string, GameObject>();
        var entries = new List<CreatureModelRegistry.Entry>();

        foreach (var (cardId, modelPath) in Models)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                missing?.Add(modelPath);
                continue;
            }
            modelByCardId[cardId] = model;
            entries.Add(new CreatureModelRegistry.Entry
            {
                key = CreatureModelRegistry.ToKey(modelPath),
                model = model
            });
        }

        var registry = AssetDatabase.LoadAssetAtPath<CreatureModelRegistry>(RegistryAssetPath);
        if (registry == null)
        {
            registry = ScriptableObject.CreateInstance<CreatureModelRegistry>();
            Directory.CreateDirectory(Path.GetDirectoryName(RegistryAssetPath));
            AssetDatabase.CreateAsset(registry, RegistryAssetPath);
        }
        registry.SetEntries(entries);
        EditorUtility.SetDirty(registry);

        int fixedCards = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:CardData"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
            if (card == null || string.IsNullOrEmpty(card.cardID)) continue;
            if (!modelByCardId.TryGetValue(card.cardID.ToLowerInvariant(), out GameObject model)) continue;

            // "== null" cũng đúng với tham chiếu hỏng (Missing), đúng trường hợp cần sửa.
            // Thẻ đã trỏ tới một prefab hợp lệ khác thì giữ nguyên.
            if (card.prefabToPlace != null) continue;

            card.prefabToPlace = model;
            EditorUtility.SetDirty(card);
            fixedCards++;
            Debug.Log($"[LumiWorld] {path}: gán prefabToPlace = {AssetDatabase.GetAssetPath(model)}", card);
        }

        AssetDatabase.SaveAssets();
        return fixedCards;
    }

    /// <summary>
    /// Bản lưu chỉ nạp được thẻ có trong CardCatalog của scene. Thẻ tạo sau lần "Xây danh mục save" gần nhất
    /// làm WorldSaveSystem chặn ghi cả phiên. Thêm vào mọi CardCatalog các thẻ có cardID chưa có; không xóa
    /// và không thay thẻ nào đang có. Trả về tổng số thẻ đã thêm.
    /// </summary>
    public static int AddMissingCardsToCatalogs()
    {
        var allCards = new List<CardData>();
        foreach (string guid in AssetDatabase.FindAssets("t:CardData"))
        {
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid));
            if (card != null && !string.IsNullOrEmpty(card.cardID)) allCards.Add(card);
        }

        int added = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:CardCatalog"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            CardCatalog catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(path);
            if (catalog == null) continue;

            var cards = new List<CardData>();
            var ids = new HashSet<string>();
            foreach (CardData card in catalog.All)
            {
                if (card == null) continue;
                cards.Add(card);
                if (!string.IsNullOrEmpty(card.cardID)) ids.Add(card.cardID);
            }

            int before = cards.Count;
            foreach (CardData card in allCards)
            {
                if (ids.Add(card.cardID)) cards.Add(card);
            }
            if (cards.Count == before) continue;

            catalog.SetCards(cards);
            EditorUtility.SetDirty(catalog);
            added += cards.Count - before;
            Debug.Log($"[LumiWorld] {path}: thêm {cards.Count - before} thẻ còn thiếu.", catalog);
        }

        if (added > 0) AssetDatabase.SaveAssets();
        return added;
    }
}
