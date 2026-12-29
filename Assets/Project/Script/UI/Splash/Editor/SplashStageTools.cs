using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Rebuilds Resources/SplashStage from the game's own prefabs and renders still previews of the splash
/// to Library/SplashPreview/ without entering Play Mode.
/// </summary>
public static class SplashStageTools
{
    private const string AssetPath = "Assets/Project/Resources/SplashStage.asset";
    private const string Folder = "Library/SplashPreview";
    private const string Env = "Assets/Acs/Art/NormalizedEnvironment/";
    private const string Kit = Env + "00_Hex_Terrain_Kit/";
    private const string Vinh = "Assets/VinhWorkSpace/Prefabs/Tiles/";
    private const string Wet = "Assets/Acs/Hex/WetIsland/Biomes/Prefabs/";
    // Height of the walkable surface above the tile's base.
    private const float Low = 1.0f, Med = 1.8f, High = 2.6f;

    [MenuItem("LumiWorld/Splash/Rebuild Stage")]
    public static void Rebuild()
    {
        var stage = AssetDatabase.LoadAssetAtPath<SplashStage>(AssetPath);
        if (stage == null)
        {
            stage = ScriptableObject.CreateInstance<SplashStage>();
            AssetDatabase.CreateAsset(stage, AssetPath);
        }
        stage.ocean = Load<Material>("Assets/VinhWorkSpace/Materials/StylizedWater_Mat.mat");
        string leaf = Env + "01_Leafwood_Pine/Prefabs/", heath = Env + "02_Windheath_Bloomfield/Prefabs/";
        string oasis = Env + "04_Island3_Savannah_Oasis/Prefabs/", dunes = Env + "03_Island3_Dunes/Prefabs/";
        string ember = Env + "05_Island3_Ember_Obstacles/Prefabs/", frost = Env + "07_Island4_Frostspire_Driftfloe/Prefabs/";
        string sol = Env + "09_Island5_Solumbra/Prefabs/";
        stage.pieces = new List<SplashStage.Piece>
        {
            Piece(0, 0, Vinh + "Tile_Leafwood_Lush.prefab",
                P(leaf + "LW-11_Ancient_Broad_Pine.prefab", -0.25f, Med, 0.30f, 20f),
                P(leaf + "LW-02_Tall_Spruce_Pine.prefab", 0.42f, Med, 0.12f, 80f),
                P(leaf + "LW-04_Young_Pine_Saplings.prefab", 0.05f, Med, -0.45f, 0f),
                P(leaf + "LW-09_Broad_Forest_Ferns_Bluebells.prefab", -0.55f, Med, -0.25f, 0f)),
            Piece(1, -1, Vinh + "Tile_Bloomfield_Lush.prefab",
                P(heath + "BF-05_Meadow_Hawthorn_Blossom_Tree.prefab", -0.28f, Low, 0.25f, 0f),
                P(heath + "BF-06_Sunflower_Golden_Daisy_Patch.prefab", 0.42f, Low, -0.05f, 30f),
                P(heath + "BF-07_Meadow_Tulip_Wildflower_Mound.prefab", 0.0f, Low, -0.55f, 0f),
                P(heath + "BF-04_Lavender_Chamomile_Mound.prefab", -0.55f, Low, -0.30f, 0f)),
            Piece(1, 0, Kit + "03_Island3_Dunes/Prefabs/IS3_Dunes_Med.prefab",
                P(oasis + "OA-01_Single_Curved_Date_Palm.prefab", -0.1f, Med, 0.30f, 40f),
                P(dunes + "DN-04_Golden_Barrel_Cactus_Trio.prefab", 0.45f, Med, -0.15f, 0f),
                P(oasis + "OA-03_Adenium_Desert_Rose_Shrub.prefab", -0.35f, Med, -0.40f, 0f)),
            Piece(0, -1, Wet + "Biome_Lilywater_1Hex.prefab"),
            Piece(-2, 1, Vinh + "Tile_Windheath_Lush.prefab",
                P(heath + "WH-03_Hero_Windswept_Juniper_Cliff.prefab", 0f, High, 0.2f, 0f),
                P(heath + "WH-04_Purple_Heather_Cushion.prefab", 0.45f, High, -0.35f, 0f),
                P(heath + "WH-06_Blueberry_Rosemary_Shrub.prefab", -0.45f, High, -0.40f, 0f)),
            Piece(-1, 1, Kit + "04_Island4_Frostveil/Prefabs/IS4_Frost_High.prefab",
                P(frost + "FS-01_Main_IceCave_Peak.prefab", 0f, High, 0.1f, 0f)),
            Piece(0, 1, Kit + "03_Island3_Savannah/Prefabs/IS3_Savannah_High.prefab",
                P(oasis + "SV-02_Leaning_Small_Acacia.prefab", 0f, High, 0.1f, 0f)),
            Piece(2, -1, Kit + "03_Island3_Ember/Prefabs/IS3_Ember_Low.prefab",
                P(ember + "EB-02_Obsidian_Crystal_Cluster.prefab", -0.2f, Low, 0.25f, 0f),
                P(ember + "EB-05_Ember_Ash_Succulent_Moss.prefab", 0.4f, Low, -0.30f, 0f)),
            Piece(-1, 0, Kit + "05_Island5_Solumbra/Prefabs/IS5_Solumbra_Med.prefab",
                P(sol + "ED-01A.prefab", 0f, Med, 0.1f, 0f)),
        };
        EditorUtility.SetDirty(stage);
        AssetDatabase.SaveAssetIfDirty(stage);
    }

    [MenuItem("LumiWorld/Splash/Render Previews")]
    public static void RenderPreviews()
    {
        Directory.CreateDirectory(Folder);
        var stage = AssetDatabase.LoadAssetAtPath<SplashStage>(AssetPath);
        Scene scene = EditorSceneManager.NewPreviewScene();
        var target = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
        bool overridden = Unsupported.SetOverrideLightingSettings(scene); // leaves the open scene's lighting alone
        SplashDiorama diorama = null;
        try
        {
            diorama = new SplashDiorama(stage, target, Vector3.zero);
            SceneManager.MoveGameObjectToScene(diorama.Root, scene);
            diorama.Camera.scene = scene;
            diorama.Activate(muteSceneLights: false);
            diorama.SetTime(9f);
            diorama.Camera.Render(); // compiles the shaders of the whole island
            diorama.Camera.Render();
            foreach (float time in new[] { 0.8f, 1.25f, 1.9f, 3.6f })
            {
                diorama.SetTime(time);
                diorama.Camera.Render();
                Save(target, $"{Folder}/t{time:0.00}.png");
            }
        }
        finally
        {
            diorama?.Dispose();
            if (overridden) Unsupported.RestoreOverrideLightingSettings();
            EditorSceneManager.ClosePreviewScene(scene);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }
    }

    private static void Save(RenderTexture source, string path)
    {
        RenderTexture flat = RenderTexture.GetTemporary(source.width, source.height, 0);
        Graphics.Blit(source, flat);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = flat;
        var image = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(flat);
        File.WriteAllBytes(path, image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);
    }

    private static SplashStage.Piece Piece(int q, int r, string tile, params SplashStage.Prop[] props) =>
        new SplashStage.Piece { q = q, r = r, tile = Load<GameObject>(tile), props = new List<SplashStage.Prop>(props) };

    private static SplashStage.Prop P(string path, float x, float y, float z, float yaw, float scale = 1f) =>
        new SplashStage.Prop { prefab = Load<GameObject>(path), position = new Vector3(x, y, z), yaw = yaw, scale = scale };

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) Debug.LogError("[Splash] Missing asset: " + path);
        return asset;
    }
}
