using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Model thú lai là file .glb nhập bằng glTFast. Các thẻ thú lai đang trỏ tới object con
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
        ("creature_bloomhorn",    "Assets/thulai_thuong/Animated/Bloomhorn_anm.glb"),
        ("creature_featherglide", "Assets/thulai_thuong/Animated/Featherglide_anm.glb"),
        ("creature_fernbara",     "Assets/thulai_thuong/Animated/Fernbara_anm.glb"),
        ("creature_lotriv",       "Assets/thulai_thuong/Animated/Lotriv_anm.glb"),
        ("creature_raincroak",    "Assets/thulai_thuong/Animated/Raincroak_anm.glb"),
        ("creature_breezehorn",   "Assets/model_thulai_caocap/Animated/Breezehorn_anm.glb"),
        ("creature_mossgarg",     "Assets/model_thulai_caocap/Animated/Mossgarg_anm.glb"),
        ("creature_prismagale",   "Assets/model_thulai_caocap/Animated/Prismagale_anm.glb"),
        ("creature_quetzalcroak", "Assets/model_thulai_caocap/Animated/Quetzalcroak_anm.glb"),
        ("creature_seraphin",     "Assets/model_thulai_caocap/Animated/Seraphin_anm.glb"),
        ("creature_braluff",      "Assets/conlai_laithu/Braluff.glb"),
    };

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var missing = new List<string>();
        int fixedCards = Link(missing);
        Debug.Log($"[LumiWorld Build] Liên kết model thú lai: sửa {fixedCards} thẻ.");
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
        string message = $"Đã sửa {fixedCards} thẻ thú lai và cập nhật CreatureModelRegistry.";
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
}
