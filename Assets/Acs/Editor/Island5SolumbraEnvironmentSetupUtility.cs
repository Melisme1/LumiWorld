using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LumiWorld.Acs.Editor
{
    /// <summary>
    /// Phase 2C Environment, Terrain, Water & Isolated Shader Builder + Real-URP QA Capturer for Island 5 (Solumbra).
    /// Completely isolated to Island 5 asset folders and LumiWorld/Solumbra/* shaders — 0% mutation on Islands 1-4,
    /// global DefaultVolumeProfile, or shared HexClusterGround/HexClusterWater shaders.
    /// </summary>
    public static class Island5SolumbraEnvironmentSetupUtility
    {
        private const string HexKitRoot       = "Assets/Acs/Art/NormalizedEnvironment/00_Hex_Terrain_Kit/05_Island5_Solumbra";
        private const string HexTexturesRoot  = "Assets/Acs/Art/NormalizedEnvironment/00_Hex_Terrain_Kit/Textures";
        private const string HexMatsFolder    = HexKitRoot + "/Materials";
        private const string HexMeshesFolder  = HexKitRoot + "/ClusterMeshes";
        private const string HexPrefabsFolder = HexKitRoot + "/Prefabs";
        private const string WaterMasksFolder = HexKitRoot + "/WaterMasks";
        private const string MossMasksFolder  = HexKitRoot + "/MossMasks";

        private const string PropsRoot        = "Assets/Acs/Art/NormalizedEnvironment/09_Island5_Solumbra";
        private const string PropsTexFolder   = PropsRoot + "/Textures";
        private const string PropsMatsFolder  = PropsRoot + "/Materials";
        private const string PropsPrefFolder  = PropsRoot + "/Prefabs";
        private const string DioramasFolder   = PropsRoot + "/Dioramas";

        private const string GroundShaderName = "LumiWorld/Solumbra/HexClusterGround_Solumbra";
        private const string WaterShaderName  = "LumiWorld/Solumbra/HexClusterWater_Solumbra";
        private const string PropShaderName   = "LumiWorld/Solumbra/SolumbraProp";

        private const string SharedWaterNormalPath = "Assets/Acs/HexTilesNature/Assets/VFX/Water/Textures/Water_Normal.png";
        private const string SharedMossClump0Path  = "Assets/Acs/HexTilesNature/Assets/SecondaryMaterials/Moss/MossClumps/Meshes/SM_MossClumps0.fbx";
        private const string SharedMossClump2Path  = "Assets/Acs/HexTilesNature/Assets/SecondaryMaterials/Moss/MossClumps/Meshes/SM_MossClumps2.fbx";
        private const string SharedMossClump5Path  = "Assets/Acs/HexTilesNature/Assets/SecondaryMaterials/Moss/MossClumps/Meshes/SM_MossClumps5.fbx";

        private const string QaOutputDir = "D:/Dev/LumiWorld/docs/art/island5-solumbra-concepts/normalization-qa/unity-urp-qa";

        // Dedicated Rendering Layer bit 1 (Layer 1) for Eden Night ED-01B warm point light isolation
        private const uint SolumbraEdenLightLayerMask = 1u << 1;

        [MenuItem("Tools/LumiWorld/Island 5/Rebuild & Verify Solumbra Environment (Phase 2C)")]
        public static void RebuildAll()
        {
            var failures = new List<string>();
            EnsureFolder(HexMatsFolder);
            EnsureFolder(HexMeshesFolder);
            EnsureFolder(HexPrefabsFolder);
            EnsureFolder(PropsMatsFolder);
            EnsureFolder(PropsPrefFolder);
            EnsureFolder(DioramasFolder);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Validate all 3 isolated Solumbra shaders compile cleanly
            Shader groundShader = Shader.Find(GroundShaderName);
            Shader waterShader  = Shader.Find(WaterShaderName);
            Shader propShader   = Shader.Find(PropShaderName);
            if (groundShader == null) failures.Add($"Missing or failed shader: {GroundShaderName}");
            if (waterShader == null)  failures.Add($"Missing or failed shader: {WaterShaderName}");
            if (propShader == null)   failures.Add($"Missing or failed shader: {PropShaderName}");
            if (failures.Count > 0)
            {
                throw new InvalidOperationException("[Island5Setup] Shader failure:\n" + string.Join("\n", failures));
            }

            // 2. Configure FBX axis conversion (Blender Z-up -> Unity Y-up) & exact QA01/QA02 TextureImporters
            EnsureAllIsland5FbxAxisBaked();
            ConfigureAllIsland5TextureImporters(failures);

            // 3. Build 9 Single Hex Tile Materials & Prefabs (3 Bare + 6 Dual-Phase Biomes)
            BuildSingleHexTilePrefabs(failures);

            // 4. Build 3 Biome Cluster Ground Materials + Starwell Dual-Phase Water Material
            BuildBiomeClusterMaterials(groundShader, waterShader,
                out Material matEdenCluster,
                out Material matMothhavenCluster,
                out Material matStarwellCluster,
                out Material matStarwellWater,
                failures);

            // 5. Build 9 Watertight Cluster Surface Meshes & Prefabs (Eden/Mothhaven/Starwell x 3/6/10Hex)
            BuildClusterSurfacePrefabs(matEdenCluster, matMothhavenCluster, matStarwellCluster, matStarwellWater, failures);

            // 6. Build all 25 Environment Prop Materials & Prefabs (23 Props + ED-RimFiligree + SW-05B Aqua + MossClumps)
            var propPrefabs = BuildEnvironmentPropPrefabs(propShader, failures);

            // 7. Build 3 Complete Interactive 6-Hex Showcase Diorama Prefabs (Eden, Mothhaven, Starwell)
            BuildSixHexDioramaPrefabs(
                matEdenCluster, matMothhavenCluster, matStarwellCluster, matStarwellWater,
                propPrefabs, failures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (failures.Count > 0)
            {
                string report = string.Join("\n", failures);
                Debug.LogError($"[Island5Setup] FAILED ({failures.Count} issues):\n{report}");
                throw new InvalidOperationException($"Island5SolumbraEnvironmentSetupUtility failed with {failures.Count} issues.");
            }

            Debug.Log("[Island5Setup] PHASE 2C COMPLETE & VERIFIED 100%! 9 Hex Tiles, 9 Cluster Surfaces (3/6/10Hex), 25+ Props (incl. ED-RimFiligree & SW-05B Aqua), 3 Isolated Solumbra Shaders & 3 Interactive 6-Hex Dioramas built cleanly!");
        }

        public static void RebuildAllFromBatch()
        {
            RebuildAll();
        }

        /// <summary>
        /// Headless GPU batchmode entry point: runs RebuildAll(), then instantiates all 3 6-Hex Solumbra Dioramas
        /// in a temporary untitled URP verification scene (never modifying MapBuilding.unity!) and captures real
        /// Unity 6000.5.1f1 URP screenshots of all 6 states (Eden/Mothhaven/Starwell x Day/Night) + 1 combined 2x3 board!
        /// </summary>
        public static void RebuildAndCaptureUnityUrpQA()
        {
            RebuildAll();
            CaptureSixShotUnityUrpQA();
        }

        [MenuItem("Tools/LumiWorld/Island 5/Assemble & Verify Nature Cards + UI (Phase 2D)")]
        public static void AssembleAndVerifySolumbraCardsAndUI()
        {
            var failures = new List<string>();
            const string rawDir = "C:/Users/AcsToan/Pictures/LumiWorld/NatureArt/Island5_Solumbra";
            const string picCompDir = "C:/Users/AcsToan/Pictures/LumiWorld/NatureArt/Island5_Solumbra/Composited";
            const string docsCompDir = "D:/Dev/LumiWorld/docs/art/island5-solumbra-concepts/nature-cards-ui/04_CompositedAndUnity";
            const string envCardsDir = "Assets/Acs/UI Cards/Environment";
            Directory.CreateDirectory(picCompDir);
            Directory.CreateDirectory(docsCompDir);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Composite all 6 Nature Cards using Unity's exact CardArtCompositorUtility (top-left 240x276 Affinity Badge + soft shadow; bottom-left stays clean for interactive Flip Button!)
            var cardJobs = new (string rawFile, string affinity, string outName)[]
            {
                ("01A_Eden_Day_raw.png",        "EdenDay",        "EdenDay"),
                ("01B_Eden_Night_raw.png",      "EdenNight",      "EdenNight"),
                ("02A_Mothhaven_Day_raw.png",   "MothhavenDay",   "MothhavenDay"),
                ("02B_Mothhaven_Night_raw.png", "MothhavenNight", "MothhavenNight"),
                ("03A_Starwell_Day_raw.png",    "StarwellDay",    "StarwellDay"),
                ("03B_Starwell_Night_raw.png",  "StarwellNight",  "StarwellNight"),
            };

            foreach (var job in cardJobs)
            {
                string srcPath = Path.Combine(rawDir, job.rawFile);
                Texture2D rawTex = CardArtCompositorUtility.LoadRawImageFile(srcPath);
                if (rawTex == null)
                {
                    failures.Add($"[Island5Cards] Missing lossless raw card art: {srcPath}");
                    continue;
                }
                try
                {
                    Texture2D comp = CardArtCompositorUtility.CompositeCard(
                        rawTex,
                        new[] { job.affinity },
                        CardRarity.Common,
                        applyRarityFrame: false,
                        wetAquaHairline: false,
                        previewTerraformArrows: false);
                    try
                    {
                        byte[] png = comp.EncodeToPNG();
                        string unityAssetPath = $"{envCardsDir}/{job.outName}.png";
                        string unityFullPath = CardArtCompositorUtility.AssetPathToFullPath(unityAssetPath);
                        File.WriteAllBytes(unityFullPath, png);
                        File.WriteAllBytes(Path.Combine(picCompDir, $"{job.outName}.png"), png);
                        File.WriteAllBytes(Path.Combine(docsCompDir, $"{job.outName}.png"), png);
                        Debug.Log($"[Island5Cards] Composited {job.outName}.png ({comp.width}x{comp.height}) with {job.affinity} crest!");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(comp); }
                }
                finally { UnityEngine.Object.DestroyImmediate(rawTex); }
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Configure Sprite + Mipmap import settings cleanly across ALL Solumbra Card, Badge, Emblem, Button, Glyph & Map assets
            string[] cardSprites =
            {
                $"{envCardsDir}/EdenDay.png",
                $"{envCardsDir}/EdenNight.png",
                $"{envCardsDir}/MothhavenDay.png",
                $"{envCardsDir}/MothhavenNight.png",
                $"{envCardsDir}/StarwellDay.png",
                $"{envCardsDir}/StarwellNight.png",
                $"{envCardsDir}/SolumbraShift.png",
            };
            foreach (string p in cardSprites)
                EnsureCardOrUiSpriteImport(p, maxSize: 1024, mipMaps: true, failures: failures);

            string[] uiMipSprites =
            {
                "Assets/Acs/UI Cards/AffinityBadges/EdenDay.png",
                "Assets/Acs/UI Cards/AffinityBadges/EdenNight.png",
                "Assets/Acs/UI Cards/AffinityBadges/MothhavenDay.png",
                "Assets/Acs/UI Cards/AffinityBadges/MothhavenNight.png",
                "Assets/Acs/UI Cards/AffinityBadges/StarwellDay.png",
                "Assets/Acs/UI Cards/AffinityBadges/StarwellNight.png",
                "Assets/Project/Resources/UI_Icon_card/EdenDay.png",
                "Assets/Project/Resources/UI_Icon_card/EdenNight.png",
                "Assets/Project/Resources/UI_Icon_card/MothhavenDay.png",
                "Assets/Project/Resources/UI_Icon_card/MothhavenNight.png",
                "Assets/Project/Resources/UI_Icon_card/StarwellDay.png",
                "Assets/Project/Resources/UI_Icon_card/StarwellNight.png",
                "Assets/Project/Resources/UI_Icon_card/Icon_PhaseFlip_Day.png",
                "Assets/Project/Resources/UI_Icon_card/Icon_PhaseFlip_Night.png",
                "Assets/Project/Resources/HabitatBadges/EdenDay.png",
                "Assets/Project/Resources/HabitatBadges/EdenNight.png",
                "Assets/Project/Resources/HabitatBadges/MothhavenDay.png",
                "Assets/Project/Resources/HabitatBadges/MothhavenNight.png",
                "Assets/Project/Resources/HabitatBadges/StarwellDay.png",
                "Assets/Project/Resources/HabitatBadges/StarwellNight.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-16.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-17.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-18.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-19.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-20.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/B-21.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/Icon_PhaseFlip_Day.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/Icon_PhaseFlip_Night.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Art/I-05.png",
                "Assets/Acs/Art/UI/Resources/UI/Production/Glyphs/I-05.png",
            };
            foreach (string p in uiMipSprites)
                EnsureCardOrUiSpriteImport(p, maxSize: 512, mipMaps: true, failures: failures);

            EnsureCardOrUiSpriteImport("Assets/Acs/Art/UI/Resources/UI/Production/WorldMap/W06_island_solumbra.png", maxSize: 1024, mipMaps: true, failures: failures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 3. Verify EVERY SINGLE runtime sprite lookup in LumiWorldUITheme & Resources!
            void CheckSp(string label, Sprite s, string expectedContains = null)
            {
                if (s == null) failures.Add($"[Island5Cards] NULL Sprite: {label}");
                else if (!string.IsNullOrEmpty(expectedContains))
                {
                    string spName = s.name ?? string.Empty;
                    string texName = s.texture != null ? (s.texture.name ?? string.Empty) : string.Empty;
                    if (!spName.Contains(expectedContains) && !texName.Contains(expectedContains))
                        failures.Add($"[Island5Cards] Wrong Sprite for {label}: sprite='{spName}', tex='{texName}', expected '{expectedContains}'");
                }
            }

            foreach (string p in cardSprites)
                CheckSp(p, AssetDatabase.LoadAssetAtPath<Sprite>(p));

            CheckSp("BiomeEmblem(EdenDay)",        LumiWorldUITheme.BiomeEmblem("EdenDay"),        "B-16");
            CheckSp("BiomeEmblem(EdenNight)",      LumiWorldUITheme.BiomeEmblem("EdenNight"),      "B-17");
            CheckSp("BiomeEmblem(MothhavenDay)",   LumiWorldUITheme.BiomeEmblem("MothhavenDay"),   "B-18");
            CheckSp("BiomeEmblem(MothhavenNight)", LumiWorldUITheme.BiomeEmblem("MothhavenNight"), "B-19");
            CheckSp("BiomeEmblem(StarwellDay)",    LumiWorldUITheme.BiomeEmblem("StarwellDay"),    "B-20");
            CheckSp("BiomeEmblem(StarwellNight)",  LumiWorldUITheme.BiomeEmblem("StarwellNight"),  "B-21");
            CheckSp("PhaseFlipIcon(Day)",          LumiWorldUITheme.PhaseFlipIcon(false),          "Icon_PhaseFlip_Day");
            CheckSp("PhaseFlipIcon(Night)",        LumiWorldUITheme.PhaseFlipIcon(true),           "Icon_PhaseFlip_Night");
            CheckSp("IslandGlyph(solumbra)",       LumiWorldUITheme.IslandGlyph("solumbra"),       "I-05");
            CheckSp("WorldMap(W06)",               Resources.Load<Sprite>("UI/Production/WorldMap/W06_island_solumbra"), "W06");

            foreach (string aff in new[] { "EdenDay", "EdenNight", "MothhavenDay", "MothhavenNight", "StarwellDay", "StarwellNight" })
            {
                CheckSp($"AffinityBadges/{aff}", AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Acs/UI Cards/AffinityBadges/{aff}.png"));
                CheckSp($"UI_Icon_card/{aff}",   Resources.Load<Sprite>($"UI_Icon_card/{aff}"));
                CheckSp($"HabitatBadges/{aff}",  Resources.Load<Sprite>($"HabitatBadges/{aff}"));
            }

            if (failures.Count > 0)
            {
                string summary = string.Join("\n", failures);
                Debug.LogError($"[Island5Cards] VERIFICATION FAILED ({failures.Count}):\n{summary}");
                throw new InvalidOperationException($"AssembleAndVerifySolumbraCardsAndUI failed with {failures.Count} issues.");
            }

            Debug.Log("[Island5Cards] VERIFIED 100%! 6 Composited Nature Cards + SolumbraShift + 6 AffinityBadges + 6 BiomeEmblems (B-16..B-21) + 2 PhaseFlip Buttons + 6 HabitatBadges + I-05 Glyph + W06 WorldMap ALL WIRED & CLEAN!");
        }

        private static void EnsureCardOrUiSpriteImport(string assetPath, int maxSize, bool mipMaps, List<string> failures)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter ti))
            {
                failures.Add($"[Island5Cards] Missing sprite file at '{assetPath}'.");
                return;
            }
            bool dirty = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
            if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
            if (ti.mipmapEnabled != mipMaps) { ti.mipmapEnabled = mipMaps; dirty = true; }
            if (mipMaps && ti.mipmapFilter != TextureImporterMipFilter.KaiserFilter) { ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter; dirty = true; }
            if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; dirty = true; }
            if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }

        [MenuItem("Tools/LumiWorld/Island 5/Capture Real Unity URP 6-Shot Diorama QA")]
        public static void CaptureSixShotUnityUrpQA()
        {
            Directory.CreateDirectory(QaOutputDir);

            // Render inside a completely isolated PreviewScene so the user's active scene (MapBuilding.unity) is NEVER closed or dirtied!
            Scene tempScene = EditorSceneManager.NewPreviewScene();

            var prevAmbientMode = RenderSettings.ambientMode;
            var prevSky = RenderSettings.ambientSkyColor;
            var prevEq = RenderSettings.ambientEquatorColor;
            var prevGnd = RenderSettings.ambientGroundColor;
            var prevFog = RenderSettings.fog;

            try
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.76f, 0.84f, 0.96f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.68f, 0.70f, 0.76f, 1f);
                RenderSettings.ambientGroundColor = new Color(0.42f, 0.39f, 0.44f, 1f);
                RenderSettings.fog = false;

                var sunGo = new GameObject("QA_MainDirectionalLight");
                SceneManager.MoveGameObjectToScene(sunGo, tempScene);
                Light sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1.0f, 0.95f, 0.86f, 1f);
                sun.intensity = 1.25f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.65f;
                sunGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);

                // Match MapBuilding's DefaultVolumeProfile (Bloom + ACES) for authentic in-game look!
                VolumeProfile defaultProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/DefaultVolumeProfile.asset");
                if (defaultProfile != null)
                {
                    var volGo = new GameObject("QA_GlobalVolume");
                    SceneManager.MoveGameObjectToScene(volGo, tempScene);
                    Volume vol = volGo.AddComponent<Volume>();
                    vol.isGlobal = true;
                    vol.sharedProfile = defaultProfile;
                }

                var camGo = new GameObject("QA_IsometricCamera");
                SceneManager.MoveGameObjectToScene(camGo, tempScene);
                Camera cam = camGo.AddComponent<Camera>();
                cam.scene = tempScene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.115f, 0.335f, 0.425f, 1f); // Exact master diorama teal backdrop!
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.2f;
                cam.farClipPlane = 120f;
                cam.allowHDR = true;
                cam.allowMSAA = true;
                var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
                urpCam.renderPostProcessing = true;
                urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

                var shots = new (string key, string prefabPath, float nightBlend, float tileHeight, float camDist, float camPitch)[]
                {
                    ("01_Eden_Day",       $"{DioramasFolder}/Solumbra_Diorama_Eden_6Hex.prefab",      0.0f, 2.60f, 15.6f, 38f),
                    ("02_Eden_Night",     $"{DioramasFolder}/Solumbra_Diorama_Eden_6Hex.prefab",      1.0f, 2.60f, 15.6f, 38f),
                    ("03_Mothhaven_Day",  $"{DioramasFolder}/Solumbra_Diorama_Mothhaven_6Hex.prefab", 0.0f, 1.80f, 15.4f, 38f),
                    ("04_Mothhaven_Night",$"{DioramasFolder}/Solumbra_Diorama_Mothhaven_6Hex.prefab", 1.0f, 1.80f, 15.4f, 38f),
                    ("05_Starwell_Day",   $"{DioramasFolder}/Solumbra_Diorama_Starwell_6Hex.prefab",  0.0f, 1.00f, 13.8f, 39f),
                    ("06_Starwell_Night", $"{DioramasFolder}/Solumbra_Diorama_Starwell_6Hex.prefab",  1.0f, 1.00f, 13.8f, 39f),
                };

                const int shotW = 960;
                const int shotH = 720;
                var captured = new List<Texture2D>();

                for (int i = 0; i < shots.Length; i++)
                {
                    var s = shots[i];
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(s.prefabPath);
                    if (prefab == null)
                    {
                        Debug.LogError($"[Island5QA] Missing diorama prefab: {s.prefabPath}");
                        continue;
                    }

                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, tempScene);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.identity;

                    var ctrl = inst.GetComponent<SolumbraPhasePreviewController>();
                    if (ctrl != null)
                    {
                        ctrl.NightBlend = s.nightBlend;
                        ctrl.ApplyPhase();
                    }

                    // Keep scene lighting unchanged (Day sun stays constant!) to PROVE Solumbra shaders achieve
                    // rich Day vs Night purely via isolated per-biome shader/MPB without mutating Islands 1-4!
                    Vector3 target = new Vector3(0f, s.tileHeight * 0.72f + 0.55f, 0.15f);
                    float pitchRad = s.camPitch * Mathf.Deg2Rad;
                    camGo.transform.position = target + new Vector3(0f, Mathf.Sin(pitchRad) * s.camDist, -Mathf.Cos(pitchRad) * s.camDist);
                    camGo.transform.LookAt(target, Vector3.up);

                    RenderTexture rt = new RenderTexture(shotW, shotH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    rt.antiAliasing = 4;
                    cam.targetTexture = rt;
                    cam.Render();
                    // Render a second frame so URP opaque/depth textures populate cleanly for water refraction!
                    cam.Render();

                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(shotW, shotH, TextureFormat.RGBA32, false, false);
                    tex.ReadPixels(new Rect(0, 0, shotW, shotH), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    cam.targetTexture = null;
                    UnityEngine.Object.DestroyImmediate(rt);

                    string outPath = Path.Combine(QaOutputDir, $"URP_QA_{s.key}.png");
                    File.WriteAllBytes(outPath, tex.EncodeToPNG());
                    captured.Add(tex);
                    Debug.Log($"[Island5QA] Captured real Unity URP shot: {outPath}");

                    UnityEngine.Object.DestroyImmediate(inst);
                }

                // Compose 3-column x 2-row comparison board (Row 0 = Day: Eden / Mothhaven / Starwell; Row 1 = Night)
                if (captured.Count == 6)
                {
                    int cols = 3, rows = 2;
                    Texture2D board = new Texture2D(shotW * cols, shotH * rows, TextureFormat.RGBA32, false, false);
                    // Order in Unity Texture2D (y=0 bottom): Row 1 (Night) at bottom y=0, Row 0 (Day) at top y=shotH!
                    int[] dayIndices   = { 0, 2, 4 };
                    int[] nightIndices = { 1, 3, 5 };
                    for (int c = 0; c < 3; c++)
                    {
                        board.SetPixels(c * shotW, shotH, shotW, shotH, captured[dayIndices[c]].GetPixels());
                        board.SetPixels(c * shotW, 0,     shotW, shotH, captured[nightIndices[c]].GetPixels());
                    }
                    board.Apply();
                    string boardPath = Path.Combine(QaOutputDir, "URP_QA_Solumbra_All3Biomes_DayVsNight.png");
                    File.WriteAllBytes(boardPath, board.EncodeToPNG());
                    Debug.Log($"[Island5QA] Saved 3x2 Unity URP Verification Board: {boardPath}");
                    UnityEngine.Object.DestroyImmediate(board);
                }

                foreach (var t in captured) UnityEngine.Object.DestroyImmediate(t);
            }
            finally
            {
                RenderSettings.ambientMode = prevAmbientMode;
                RenderSettings.ambientSkyColor = prevSky;
                RenderSettings.ambientEquatorColor = prevEq;
                RenderSettings.ambientGroundColor = prevGnd;
                RenderSettings.fog = prevFog;
                if (tempScene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(tempScene);
                }
            }
        }

        // =========================================================================
        // 1. FBX AXIS BAKE & EXACT QA01/QA02 TEXTURE IMPORTERS
        // =========================================================================

        private static void EnsureAllIsland5FbxAxisBaked()
        {
            string[] folders = { HexKitRoot, PropsRoot };
            string[] guids = AssetDatabase.FindAssets("t:Model", folders);
            int reimported = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

                if (AssetImporter.GetAtPath(path) is ModelImporter mi)
                {
                    bool dirty = false;
                    if (!mi.bakeAxisConversion) { mi.bakeAxisConversion = true; dirty = true; }
                    if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                    if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                    if (dirty)
                    {
                        mi.SaveAndReimport();
                        reimported++;
                    }
                }
            }
            if (reimported > 0) Debug.Log($"[Island5Setup] Baked Unity Y-up axis conversion on {reimported} Island 5 FBX models.");
        }

        private static void ConfigureAllIsland5TextureImporters(List<string> failures)
        {
            // A. Seamless Top & Ground textures (sRGB, Repeat, 1024)
            string[] topTexs =
            {
                $"{HexTexturesRoot}/T_IS5_Eden_Day_Top.png",
                $"{HexTexturesRoot}/T_IS5_Eden_Night_Top.png",
                $"{HexTexturesRoot}/T_IS5_Mothhaven_Day_Top.png",
                $"{HexTexturesRoot}/T_IS5_Mothhaven_Night_Top.png",
                $"{HexTexturesRoot}/T_IS5_Mothhaven_Ground_Day_Top.png",
                $"{HexTexturesRoot}/T_IS5_Mothhaven_Ground_Night_Top.png",
                $"{HexTexturesRoot}/T_IS5_Starwell_Day_Top.png",
                $"{HexTexturesRoot}/T_IS5_Starwell_Night_Top.png",
            };
            foreach (string p in topTexs) ConfigureTexture(p, sRGB: true, normal: false, wrapU: TextureWrapMode.Repeat, wrapV: TextureWrapMode.Repeat, maxSize: 1024, aniso: 4, mipBias: 0f, readable: false, uncompressed: false, failures: failures);

            // B. Side Cliff Strips (sRGB, Repeat U / Clamp V, 1024)
            string[] sideTexs =
            {
                $"{HexTexturesRoot}/T_IS5_Side_CelestialMarble.png",
                $"{HexTexturesRoot}/T_IS5_Side_TwilightStone.png",
                $"{HexTexturesRoot}/T_IS5_Side_Mothhaven_Day.png",
                $"{HexTexturesRoot}/T_IS5_Side_Mothhaven_Night.png",
            };
            foreach (string p in sideTexs) ConfigureTexture(p, sRGB: true, normal: false, wrapU: TextureWrapMode.Repeat, wrapV: TextureWrapMode.Clamp, maxSize: 1024, aniso: 4, mipBias: 0f, readable: false, uncompressed: false, failures: failures);

            // C. Derived Normal Maps (Terrain Tops + Sides + Props)
            string[] normalTexs =
            {
                $"{HexTexturesRoot}/T_IS5_Eden_Day_Top_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Eden_Night_Top_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Mothhaven_Day_Top_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Mothhaven_Night_Top_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Mothhaven_Ground_Day_Top_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Mothhaven_Ground_Night_Top_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Starwell_Day_Top_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Starwell_Night_Top_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Side_CelestialMarble_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Side_TwilightStone_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Side_Mothhaven_Day_Normal.png",
                $"{HexTexturesRoot}/T_IS5_Side_Mothhaven_Night_Normal.png",
            };
            foreach (string p in normalTexs) ConfigureTexture(p, sRGB: false, normal: true, wrapU: TextureWrapMode.Repeat, wrapV: TextureWrapMode.Repeat, maxSize: 1024, aniso: 2, mipBias: 0f, readable: false, uncompressed: false, failures: failures);

            // D. WaterMasks & MossRimMasks (Linear, Clamp, Uncompressed, Readable for mesh builder!)
            foreach (string tag in new[] { "3Hex", "6Hex", "10Hex" })
            {
                ConfigureTexture($"{WaterMasksFolder}/T_WaterMask_Starwell_{tag}.png", sRGB: false, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 512, aniso: 1, mipBias: 0f, readable: true, uncompressed: true, failures: failures);
                ConfigureTexture($"{MossMasksFolder}/T_MossRimMask_Mothhaven_{tag}.png", sRGB: false, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 512, aniso: 1, mipBias: 0f, readable: true, uncompressed: true, failures: failures);
            }

            // E. Exact QA01 + QA02 Fidelity Maps (Strict Import Spec from Codex QA02 Manifest + Anti-Shimmer Compass!)
            ConfigureTexture($"{PropsTexFolder}/T_IS5_Eden_Gobo_Day_StainedGlass.png", sRGB: true, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 1024, aniso: 4, mipBias: 0f, readable: false, uncompressed: false, failures: failures);
            ConfigureTexture($"{PropsTexFolder}/T_IS5_Eden_Gobo_Night_ShadowLantern.png", sRGB: false, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 1024, aniso: 4, mipBias: 0f, readable: false, uncompressed: true, failures: failures);
            ConfigureTexture($"{PropsTexFolder}/T_IS5_Mothhaven_DappledSun_Gobo.png", sRGB: false, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 1024, aniso: 2, mipBias: 0f, readable: false, uncompressed: false, failures: failures);
            ConfigureTexture($"{PropsTexFolder}/T_IS5_Starwell_NebulaSwirl_Spiral.png", sRGB: true, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 1024, aniso: 4, mipBias: 0f, readable: false, uncompressed: false, failures: failures);
            // ShoreCompass_Mask: Linear, Clamp, Uncompressed, Max 1024, Aniso 4, MipBias -0.5 so 2px arcs stay razor-sharp!
            ConfigureTexture($"{PropsTexFolder}/T_IS5_Starwell_ShoreCompass_Mask.png", sRGB: false, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 1024, aniso: 4, mipBias: -0.5f, readable: false, uncompressed: true, failures: failures);
            ConfigureTexture($"{PropsTexFolder}/T_IS5_Starwell_SunWater_Caustic.png", sRGB: true, normal: false, wrapU: TextureWrapMode.Repeat, wrapV: TextureWrapMode.Repeat, maxSize: 1024, aniso: 2, mipBias: 0f, readable: false, uncompressed: false, failures: failures);
            ConfigureTexture($"{PropsTexFolder}/T_IS5_VFX_GoldenButterfly_Sprite.png", sRGB: true, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 512, aniso: 2, mipBias: 0f, readable: false, uncompressed: false, failures: failures, alphaIsTransp: true);
            ConfigureTexture($"{PropsTexFolder}/T_IS5_VFX_FireflyStar_Sprite.png", sRGB: true, normal: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, maxSize: 512, aniso: 2, mipBias: 0f, readable: false, uncompressed: false, failures: failures, alphaIsTransp: true);

            // F. Prop Normal Maps & MetallicSmoothness Maps in 09_Island5_Solumbra/Textures
            string[] propGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { PropsTexFolder });
            for (int i = 0; i < propGuids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(propGuids[i]);
                if (p.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase))
                {
                    ConfigureTexture(p, sRGB: false, normal: true, wrapU: TextureWrapMode.Repeat, wrapV: TextureWrapMode.Repeat, maxSize: 1024, aniso: 2, mipBias: 0f, readable: false, uncompressed: false, failures: failures);
                }
                else if (p.EndsWith("_MetallicSmoothness.png", StringComparison.OrdinalIgnoreCase))
                {
                    ConfigureTexture(p, sRGB: false, normal: false, wrapU: TextureWrapMode.Repeat, wrapV: TextureWrapMode.Repeat, maxSize: 1024, aniso: 2, mipBias: 0f, readable: false, uncompressed: false, failures: failures);
                }
            }
        }

        private static void ConfigureTexture(
            string path, bool sRGB, bool normal, TextureWrapMode wrapU, TextureWrapMode wrapV,
            int maxSize, int aniso, float mipBias, bool readable, bool uncompressed,
            List<string> failures, bool alphaIsTransp = false)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti))
            {
                failures.Add($"[Island5Setup] Missing texture at '{path}'.");
                return;
            }

            bool dirty = false;
            TextureImporterType targetType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != targetType) { ti.textureType = targetType; dirty = true; }
            if (!normal && ti.sRGBTexture != sRGB) { ti.sRGBTexture = sRGB; dirty = true; }
            if (ti.wrapModeU != wrapU) { ti.wrapModeU = wrapU; dirty = true; }
            if (ti.wrapModeV != wrapV) { ti.wrapModeV = wrapV; dirty = true; }
            if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
            if (ti.anisoLevel != aniso) { ti.anisoLevel = aniso; dirty = true; }
            if (!Mathf.Approximately(ti.mipMapBias, mipBias)) { ti.mipMapBias = mipBias; dirty = true; }
            if (ti.isReadable != readable) { ti.isReadable = readable; dirty = true; }
            if (alphaIsTransp && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
            if (uncompressed && ti.textureCompression != TextureImporterCompression.Uncompressed)
            {
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                dirty = true;
            }
            if (dirty) ti.SaveAndReimport();
        }

        // =========================================================================
        // 2. SINGLE HEX TILE PREFABS (3 BARE + 6 BIOME HEXES)
        // =========================================================================

        private static void BuildSingleHexTilePrefabs(List<string> failures)
        {
            var specs = new (string name, float expectedH, float smooth)[]
            {
                ("IS5_Solumbra_Low",        1.00f, 0.36f),
                ("IS5_Solumbra_Med",        1.80f, 0.24f),
                ("IS5_Solumbra_High",       2.60f, 0.32f),
                ("IS5_Eden_Day_Hex",        2.60f, 0.34f),
                ("IS5_Eden_Night_Hex",      2.60f, 0.34f),
                ("IS5_Mothhaven_Day_Hex",   1.80f, 0.22f),
                ("IS5_Mothhaven_Night_Hex", 1.80f, 0.24f),
                ("IS5_Starwell_Day_Hex",    1.00f, 0.36f),
                ("IS5_Starwell_Night_Hex",  1.00f, 0.36f),
            };

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var s in specs)
            {
                string fbxPath = $"{HexKitRoot}/{s.name}.fbx";
                string albPath = $"{HexTexturesRoot}/{s.name}_Albedo.png";
                string nrmPath = $"{HexTexturesRoot}/{s.name}_Normal.png";
                string matPath = $"{HexMatsFolder}/Mat_{s.name}.mat";
                string prefPath = $"{HexPrefabsFolder}/{s.name}.prefab";

                ConfigureTexture(nrmPath, false, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp, 2048, 2, 0f, false, false, failures);
                Material mat = LoadOrCreateMaterial(matPath, urpLit);
                Texture2D alb = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
                Texture2D nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
                if (alb != null) mat.SetTexture("_BaseMap", alb);
                if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 0.85f); mat.EnableKeyword("_NORMALMAP"); }
                mat.SetFloat("_Smoothness", s.smooth);
                mat.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(mat);

                Mesh mesh = LoadPrimaryMeshFromFbx(fbxPath);
                if (mesh == null) { failures.Add($"Missing mesh in '{fbxPath}'."); continue; }

                Vector3 b = mesh.bounds.size;
                if (Mathf.Abs(b.x - 2.00f) > 0.08f || Mathf.Abs(b.y - s.expectedH) > 0.14f || Mathf.Abs(b.z - 2.3094f) > 0.08f)
                {
                    failures.Add($"Hex '{s.name}' bounds mismatch: ({b.x:F2},{b.y:F2},{b.z:F2}) expected (2.00,{s.expectedH:F2},2.31)");
                }

                var temp = new GameObject(s.name);
                try
                {
                    temp.AddComponent<MeshFilter>().sharedMesh = mesh;
                    temp.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    temp.AddComponent<MeshCollider>().sharedMesh = mesh;
                    PrefabUtility.SaveAsPrefabAsset(temp, prefPath);
                }
                finally { UnityEngine.Object.DestroyImmediate(temp); }
            }
        }

        // =========================================================================
        // 3. BIOME CLUSTER GROUND & WATER MATERIALS (SOLUMBRA ISOLATED SHADERS)
        // =========================================================================

        private static void BuildBiomeClusterMaterials(
            Shader groundShader, Shader waterShader,
            out Material matEden, out Material matMothhaven, out Material matStarwell, out Material matStarwellWater,
            List<string> failures)
        {
            // --- A. EDEN CLUSTER GROUND (Mode 1: Day Stained Glass <-> Night Radial Shadow Lantern & Bird) ---
            matEden = LoadOrCreateMaterial($"{HexMatsFolder}/M_Solumbra_Eden_Ground.mat", groundShader);
            matEden.SetFloat("_SolumbraMode", 1f);
            matEden.SetFloat("_UseMossRim", 0f);
            matEden.SetFloat("_TopTiling", 0.42f);
            matEden.SetFloat("_SideTilingX", 3.00f);
            matEden.SetFloat("_TopNormalScale", 0.52f);
            matEden.SetFloat("_SideNormalScale", 0.55f);
            matEden.SetFloat("_SeamCreaseTint", 0.16f);
            matEden.SetFloat("_BevelRimHighlight", 0.08f);
            matEden.SetColor("_NightTopTint", new Color(1.18f, 1.14f, 1.14f, 1f));
            matEden.SetColor("_NightSideTint", new Color(1.22f, 1.18f, 1.24f, 1f));
            SetTex(matEden, "_DayTopTex", $"{HexTexturesRoot}/T_IS5_Eden_Day_Top.png", failures);
            SetTex(matEden, "_NightTopTex", $"{HexTexturesRoot}/T_IS5_Eden_Night_Top.png", failures);
            SetTex(matEden, "_DayTopNormal", $"{HexTexturesRoot}/T_IS5_Eden_Day_Top_Normal.png", failures);
            SetTex(matEden, "_NightTopNormal", $"{HexTexturesRoot}/T_IS5_Eden_Night_Top_Normal.png", failures);
            SetTex(matEden, "_DaySideTex", $"{HexTexturesRoot}/T_IS5_Side_CelestialMarble.png", failures);
            SetTex(matEden, "_NightSideTex", $"{HexTexturesRoot}/T_IS5_Side_TwilightStone.png", failures);
            SetTex(matEden, "_DaySideNormal", $"{HexTexturesRoot}/T_IS5_Side_CelestialMarble_Normal.png", failures);
            SetTex(matEden, "_NightSideNormal", $"{HexTexturesRoot}/T_IS5_Side_TwilightStone_Normal.png", failures);
            SetTex(matEden, "_EdenDayGoboTex", $"{PropsTexFolder}/T_IS5_Eden_Gobo_Day_StainedGlass.png", failures);
            SetTex(matEden, "_EdenNightGoboTex", $"{PropsTexFolder}/T_IS5_Eden_Gobo_Night_ShadowLantern.png", failures);
            // Stretch Day stained glass softly forward onto the front courtyard matching V3_01A sun angle!
            matEden.SetVector("_EdenDayGoboOffset", new Vector4(0.0f, -0.09f, 0f, 0f));
            matEden.SetVector("_EdenDayGoboScale", new Vector4(0.88f, 1.08f, 1f, 1f));
            matEden.SetFloat("_EdenDayGoboBoost", 1.35f);
            matEden.SetVector("_EdenNightGoboOffset", new Vector4(0.0f, -0.02f, 0f, 0f));
            matEden.SetVector("_EdenNightGoboScale", new Vector4(0.98f, 0.98f, 1f, 1f));
            matEden.SetColor("_EdenNightShadowColor", new Color(0.24f, 0.25f, 0.44f, 1f));
            matEden.SetFloat("_EdenNightShadowStrength", 0.78f);
            matEden.SetColor("_EdenNightGlowColor", new Color(1.55f, 1.02f, 0.50f, 1f));
            matEden.SetFloat("_EdenNightGlowIntensity", 1.15f);
            matEden.SetFloat("_NightDirectScale", 0.48f);
            matEden.SetColor("_NightDirectTint", new Color(0.76f, 0.78f, 0.96f, 1f));
            matEden.SetColor("_NightSkyAmbient", new Color(0.52f, 0.52f, 0.68f, 1f));
            matEden.SetColor("_NightGroundAmbient", new Color(0.28f, 0.28f, 0.42f, 1f));
            EditorUtility.SetDirty(matEden);

            // --- B. MOTHHAVEN CLUSTER GROUND (Mode 2: Sandstone/Slate Clearing + Quiet Moss Rim + DappledSun) ---
            matMothhaven = LoadOrCreateMaterial($"{HexMatsFolder}/M_Solumbra_Mothhaven_Ground.mat", groundShader);
            matMothhaven.SetFloat("_SolumbraMode", 2f);
            matMothhaven.SetFloat("_UseMossRim", 1f);
            matMothhaven.SetFloat("_TopTiling", 0.48f);
            matMothhaven.SetFloat("_MossTiling", 0.48f);
            matMothhaven.SetFloat("_SideTilingX", 3.00f);
            matMothhaven.SetFloat("_TopNormalScale", 0.50f);
            matMothhaven.SetFloat("_SideNormalScale", 0.65f);
            matMothhaven.SetFloat("_MossEdgeWobble", 0.048f);
            matMothhaven.SetFloat("_SeamCreaseTint", 0.09f);
            matMothhaven.SetFloat("_BevelRimHighlight", 0.06f);
            matMothhaven.SetColor("_NightTopTint", new Color(1.24f, 1.18f, 1.22f, 1f));
            matMothhaven.SetColor("_NightSideTint", new Color(1.30f, 1.24f, 1.32f, 1f));
            SetTex(matMothhaven, "_DayTopTex", $"{HexTexturesRoot}/T_IS5_Mothhaven_Ground_Day_Top.png", failures);
            SetTex(matMothhaven, "_NightTopTex", $"{HexTexturesRoot}/T_IS5_Mothhaven_Ground_Night_Top.png", failures);
            SetTex(matMothhaven, "_DayTopNormal", $"{HexTexturesRoot}/T_IS5_Mothhaven_Ground_Day_Top_Normal.png", failures);
            SetTex(matMothhaven, "_NightTopNormal", $"{HexTexturesRoot}/T_IS5_Mothhaven_Ground_Night_Top_Normal.png", failures);
            SetTex(matMothhaven, "_MossRimMask", $"{MossMasksFolder}/T_MossRimMask_Mothhaven_6Hex.png", failures);
            SetTex(matMothhaven, "_DayMossTex", $"{HexTexturesRoot}/T_IS5_Mothhaven_Day_Top.png", failures);
            SetTex(matMothhaven, "_NightMossTex", $"{HexTexturesRoot}/T_IS5_Mothhaven_Night_Top.png", failures);
            SetTex(matMothhaven, "_DaySideTex", $"{HexTexturesRoot}/T_IS5_Side_Mothhaven_Day.png", failures);
            SetTex(matMothhaven, "_NightSideTex", $"{HexTexturesRoot}/T_IS5_Side_Mothhaven_Night.png", failures);
            SetTex(matMothhaven, "_DaySideNormal", $"{HexTexturesRoot}/T_IS5_Side_Mothhaven_Day_Normal.png", failures);
            SetTex(matMothhaven, "_NightSideNormal", $"{HexTexturesRoot}/T_IS5_Side_Mothhaven_Night_Normal.png", failures);
            SetTex(matMothhaven, "_MothhavenSunGoboTex", $"{PropsTexFolder}/T_IS5_Mothhaven_DappledSun_Gobo.png", failures);
            matMothhaven.SetColor("_MothhavenSunColor", new Color(1.48f, 1.08f, 0.48f, 1f));
            matMothhaven.SetFloat("_MothhavenSunIntensity", 1.15f);
            matMothhaven.SetColor("_MothhavenNightMistColor", new Color(0.68f, 0.64f, 0.90f, 1f));
            matMothhaven.SetFloat("_MothhavenNightMistIntensity", 0.28f);
            matMothhaven.SetFloat("_MothhavenMossNightGlow", 0.0f); // Clean painterly blend without neon border line!
            matMothhaven.SetFloat("_NightDirectScale", 0.56f);
            matMothhaven.SetColor("_NightDirectTint", new Color(0.80f, 0.82f, 0.98f, 1f));
            matMothhaven.SetColor("_NightSkyAmbient", new Color(0.58f, 0.58f, 0.74f, 1f));
            matMothhaven.SetColor("_NightGroundAmbient", new Color(0.36f, 0.36f, 0.50f, 1f));
            EditorUtility.SetDirty(matMothhaven);

            // --- C. STARWELL CLUSTER GROUND (Mode 3: 2-Lobe Basin + Dry Shore Compass Gold/Silver Relief) ---
            matStarwell = LoadOrCreateMaterial($"{HexMatsFolder}/M_Solumbra_Starwell_Ground.mat", groundShader);
            matStarwell.SetFloat("_SolumbraMode", 3f);
            matStarwell.SetFloat("_UseMossRim", 0f);
            matStarwell.SetFloat("_TopTiling", 0.44f);
            matStarwell.SetFloat("_SideTilingX", 3.00f);
            matStarwell.SetFloat("_TopNormalScale", 0.45f);
            matStarwell.SetFloat("_SideNormalScale", 0.50f);
            matStarwell.SetFloat("_SeamCreaseTint", 0.12f);
            matStarwell.SetFloat("_BevelRimHighlight", 0.08f);
            matStarwell.SetColor("_NightTopTint", new Color(1.24f, 1.20f, 1.24f, 1f));
            matStarwell.SetColor("_NightSideTint", new Color(1.26f, 1.22f, 1.28f, 1f));
            SetTex(matStarwell, "_DayTopTex", $"{HexTexturesRoot}/T_IS5_Starwell_Day_Top.png", failures);
            SetTex(matStarwell, "_NightTopTex", $"{HexTexturesRoot}/T_IS5_Starwell_Night_Top.png", failures);
            SetTex(matStarwell, "_DayTopNormal", $"{HexTexturesRoot}/T_IS5_Starwell_Day_Top_Normal.png", failures);
            SetTex(matStarwell, "_NightTopNormal", $"{HexTexturesRoot}/T_IS5_Starwell_Night_Top_Normal.png", failures);
            SetTex(matStarwell, "_DaySideTex", $"{HexTexturesRoot}/T_IS5_Side_CelestialMarble.png", failures);
            SetTex(matStarwell, "_NightSideTex", $"{HexTexturesRoot}/T_IS5_Side_TwilightStone.png", failures);
            SetTex(matStarwell, "_DaySideNormal", $"{HexTexturesRoot}/T_IS5_Side_CelestialMarble_Normal.png", failures);
            SetTex(matStarwell, "_NightSideNormal", $"{HexTexturesRoot}/T_IS5_Side_TwilightStone_Normal.png", failures);
            SetTex(matStarwell, "_WaterMask", $"{WaterMasksFolder}/T_WaterMask_Starwell_6Hex.png", failures);
            SetTex(matStarwell, "_CausticsTex", $"{PropsTexFolder}/T_IS5_Starwell_SunWater_Caustic.png", failures);
            SetTex(matStarwell, "_StarwellCompassTex", $"{PropsTexFolder}/T_IS5_Starwell_ShoreCompass_Mask.png", failures);
            matStarwell.SetFloat("_ShoreStart", 0.04f);
            matStarwell.SetFloat("_WaterThreshold", 0.34f);
            matStarwell.SetColor("_DayBedShallowColor", new Color(0.32f, 0.72f, 0.60f, 1f));
            matStarwell.SetColor("_DayBedDeepColor", new Color(0.10f, 0.44f, 0.48f, 1f));
            matStarwell.SetColor("_NightBedColor", new Color(0.047f, 0.075f, 0.239f, 1f));
            // Burnished antique gold Day inlay (crisp rich bronze-gold contrast on warm cream stone!) <-> Luminous silver-gold Night inlay!
            matStarwell.SetColor("_CompassDayColor", new Color(0.70f, 0.43f, 0.11f, 1f));
            matStarwell.SetColor("_CompassNightColor", new Color(1.36f, 1.32f, 1.18f, 1f));
            matStarwell.SetFloat("_CompassStrength", 1.0f);
            matStarwell.SetFloat("_CompassNightEmissive", 0.42f);
            matStarwell.SetFloat("_NightDirectScale", 0.54f);
            matStarwell.SetColor("_NightDirectTint", new Color(0.78f, 0.80f, 0.96f, 1f));
            matStarwell.SetColor("_NightSkyAmbient", new Color(0.56f, 0.56f, 0.72f, 1f));
            matStarwell.SetColor("_NightGroundAmbient", new Color(0.34f, 0.34f, 0.48f, 1f));
            EditorUtility.SetDirty(matStarwell);

            // --- D. STARWELL DUAL-PHASE WATER (Astrolabe Pool Day <-> Nebula Lantern Basin Night!) ---
            matStarwellWater = LoadOrCreateMaterial($"{HexMatsFolder}/M_Solumbra_Starwell_Water.mat", waterShader);
            SetTex(matStarwellWater, "_WaterMask", $"{WaterMasksFolder}/T_WaterMask_Starwell_6Hex.png", failures);
            SetTex(matStarwellWater, "_NormalMap", SharedWaterNormalPath, failures);
            SetTex(matStarwellWater, "_SunCausticTex", $"{PropsTexFolder}/T_IS5_Starwell_SunWater_Caustic.png", failures);
            SetTex(matStarwellWater, "_NebulaSpiralTex", $"{PropsTexFolder}/T_IS5_Starwell_NebulaSwirl_Spiral.png", failures);
            matStarwellWater.SetFloat("_WaterThreshold", 0.34f);
            matStarwellWater.SetFloat("_EdgeFeather", 0.024f);
            matStarwellWater.SetFloat("_NormalScale", 0.42f);
            matStarwellWater.SetFloat("_NormalStrength", 0.32f);
            matStarwellWater.SetFloat("_DayCausticStrength", 0.98f);
            matStarwellWater.SetFloat("_DaySunPathStrength", 1.25f);
            matStarwellWater.SetColor("_DaySunPathColor", new Color(1.85f, 1.38f, 0.42f, 1f));
            matStarwellWater.SetColor("_DayShallowColor", new Color(0.18f, 0.62f, 0.52f, 0.68f));
            matStarwellWater.SetColor("_DayMidColor", new Color(0.10f, 0.48f, 0.46f, 0.84f));
            matStarwellWater.SetColor("_DayDeepColor", new Color(0.06f, 0.34f, 0.40f, 0.92f));
            matStarwellWater.SetVector("_NebulaUVCenter", new Vector4(0.50f, 0.50f, 0f, 0f));
            matStarwellWater.SetVector("_NebulaUVScale", new Vector4(0.56f, 0.48f, 0f, 0f));
            matStarwellWater.SetFloat("_NebulaIntensity", 1.32f);
            matStarwellWater.SetVector("_FloatAnchorA", new Vector4(0.37f, 0.50f, 0f, 0f));
            matStarwellWater.SetVector("_FloatAnchorB", new Vector4(0.63f, 0.50f, 0f, 0f));
            matStarwellWater.SetFloat("_LanternReflIntensity", 0.85f);
            EditorUtility.SetDirty(matStarwellWater);
        }

        // =========================================================================
        // 4. BUILD 9 WATERTIGHT CLUSTER SURFACE MESHES & PREFABS (3/6/10Hex)
        // =========================================================================

        private static void BuildClusterSurfacePrefabs(
            Material matEden, Material matMothhaven, Material matStarwell, Material matStarwellWater,
            List<string> failures)
        {
            int[] sizes = { 3, 6, 10 };
            foreach (int sz in sizes)
            {
                var hexes = HexBiomeSurfaceMeshBuilder.GetUprightTriangleHexes(sz);
                string tag = $"{sz}Hex";

                // 1) Eden Cluster (High 2.60m, dry marble courtyard)
                var edenSet = HexBiomeSurfaceSettings.CreateDefault();
                edenSet.tileHeight = 2.60f;
                edenSet.maxBasinDepth = 0f;
                edenSet.dryInteriorSeamDepth = 0.008f;
                SaveClusterSurfacePrefab($"Solumbra_Eden_{tag}", hexes, null, edenSet, matEden, null, SolumbraEdenLightLayerMask, failures);

                // 2) Mothhaven Cluster (Med 1.80m, dry sandstone/moss glade)
                var mhSet = HexBiomeSurfaceSettings.CreateDefault();
                mhSet.tileHeight = 1.80f;
                mhSet.maxBasinDepth = 0f;
                mhSet.dryInteriorSeamDepth = 0.004f;
                Material mhMatForSize = matMothhaven;
                if (sz != 6)
                {
                    mhMatForSize = LoadOrCreateMaterial($"{HexMatsFolder}/M_Solumbra_Mothhaven_Ground_{tag}.mat", matMothhaven.shader);
                    mhMatForSize.CopyPropertiesFromMaterial(matMothhaven);
                    SetTex(mhMatForSize, "_MossRimMask", $"{MossMasksFolder}/T_MossRimMask_Mothhaven_{tag}.png", failures);
                    EditorUtility.SetDirty(mhMatForSize);
                }
                SaveClusterSurfacePrefab($"Solumbra_Mothhaven_{tag}", hexes, null, mhSet, mhMatForSize, null, 1u, failures);

                // 3) Starwell Cluster (Low 1.00m, sculpted 2-lobe sunken pool + dual-phase water sheet!)
                Texture2D wm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{WaterMasksFolder}/T_WaterMask_Starwell_{tag}.png");
                var swSet = HexBiomeSurfaceSettings.CreateDefault();
                swSet.tileHeight = 1.00f;
                swSet.shoreStartMask = 0.04f;
                swSet.waterThresholdMask = 0.34f;
                swSet.maxBasinDepth = 0.36f;
                swSet.waterSurfaceDrop = 0.068f;
                swSet.dryInteriorSeamDepth = 0.006f;
                swSet.radialSubdivisions = 24;

                Material swGMat = matStarwell;
                Material swWMat = matStarwellWater;
                if (sz != 6)
                {
                    swGMat = LoadOrCreateMaterial($"{HexMatsFolder}/M_Solumbra_Starwell_Ground_{tag}.mat", matStarwell.shader);
                    swGMat.CopyPropertiesFromMaterial(matStarwell);
                    swGMat.SetTexture("_WaterMask", wm);
                    EditorUtility.SetDirty(swGMat);

                    swWMat = LoadOrCreateMaterial($"{HexMatsFolder}/M_Solumbra_Starwell_Water_{tag}.mat", matStarwellWater.shader);
                    swWMat.CopyPropertiesFromMaterial(matStarwellWater);
                    swWMat.SetTexture("_WaterMask", wm);
                    EditorUtility.SetDirty(swWMat);
                }
                SaveClusterSurfacePrefab($"Solumbra_Starwell_{tag}", hexes, wm, swSet, swGMat, swWMat, 1u, failures);
            }
        }

        private static void SaveClusterSurfacePrefab(
            string baseName, IReadOnlyList<HexCoordinates> hexes, Texture2D waterMask,
            HexBiomeSurfaceSettings settings, Material groundMat, Material waterMat,
            uint renderingLayerMask, List<string> failures)
        {
            Mesh gMesh = HexBiomeSurfaceMeshBuilder.BuildGroundClusterMesh($"{baseName}_GroundMesh", hexes, waterMask, settings);
            Mesh savedGMesh = SaveOrReplaceMeshAsset(gMesh, $"{HexMeshesFolder}/{baseName}_GroundMesh.asset");

            Mesh savedWMesh = null;
            if (waterMask != null && waterMat != null)
            {
                Mesh wMesh = HexBiomeSurfaceMeshBuilder.BuildWaterSurfaceMesh($"{baseName}_WaterMesh", hexes, waterMask, settings);
                savedWMesh = SaveOrReplaceMeshAsset(wMesh, $"{HexMeshesFolder}/{baseName}_WaterMesh.asset");
            }

            var root = new GameObject(baseName);
            try
            {
                var gGo = new GameObject("GroundSurface");
                gGo.transform.SetParent(root.transform, false);
                gGo.AddComponent<MeshFilter>().sharedMesh = savedGMesh;
                var gMr = gGo.AddComponent<MeshRenderer>();
                gMr.sharedMaterial = groundMat;
                gMr.renderingLayerMask = renderingLayerMask;
                gGo.AddComponent<MeshCollider>().sharedMesh = savedGMesh;

                if (savedWMesh != null && waterMat != null)
                {
                    var wGo = new GameObject("WaterSurface");
                    wGo.transform.SetParent(root.transform, false);
                    wGo.AddComponent<MeshFilter>().sharedMesh = savedWMesh;
                    var wMr = wGo.AddComponent<MeshRenderer>();
                    wMr.sharedMaterial = waterMat;
                    wMr.shadowCastingMode = ShadowCastingMode.Off;
                    wMr.receiveShadows = true;
                }

                string prefPath = $"{HexPrefabsFolder}/{baseName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // =========================================================================
        // 5. ALL 25 ENVIRONMENT PROP MATERIALS & PREFABS (LumiWorld_SolumbraProp)
        // =========================================================================

        private static Dictionary<string, GameObject> BuildEnvironmentPropPrefabs(Shader propShader, List<string> failures)
        {
            var prefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

            // Shared PBR SolumbraProp Materials
            Material matEd01A = MakePropMat(propShader, "Mat_ED01A_Pavilion_Day", "ED-01A_Eden_Pavilion_Day", 0.72f, 0.75f, 0.65f, 0.0f, 1.0f, new Color(1.05f, 0.94f, 0.78f), new Color(0.75f, 0.78f, 1.1f), failures);
            Material matEd01B = MakePropMat(propShader, "Mat_ED01B_Pavilion_Night", "ED-01B_Eden_Pavilion_Night", 0.75f, 0.15f, 2.60f, 0.0f, 1.0f, new Color(1.1f, 0.9f, 0.6f), new Color(1.18f, 0.88f, 0.56f), failures);
            Material matSheetC = MakePropMat(propShader, "Mat_SheetC_Eden_Flora", "SheetC_Eden_Flora_Sundial", 0.48f, 0.18f, 1.55f, 0.025f, 0.9f, new Color(1.05f, 0.95f, 0.78f), new Color(0.65f, 0.78f, 1.25f), failures);
            Material matSheetCSundial = MakePropMat(propShader, "Mat_SheetC_Eden_Sundial", "SheetC_Eden_Flora_Sundial", 0.58f, 0.12f, 0.85f, 0.0f, 0.9f, new Color(1.08f, 0.96f, 0.75f), new Color(0.68f, 0.80f, 1.18f), failures);

            // ED-RimFiligree: shifts gracefully Gold (Day) -> Luminous Antique Champagne/Silver (Night) in 1 material!
            Material matRimFiligree = MakePropMat(propShader, "Mat_ED_RimFiligree", "ED-RimFiligree", 0.76f, 0.0f, 0.0f, 0.0f, 1.0f, new Color(1.18f, 1.00f, 0.68f), new Color(1.12f, 1.08f, 1.28f), failures);
            matRimFiligree.SetColor("_BaseColor", new Color(1.04f, 0.94f, 0.74f, 1f));
            matRimFiligree.SetColor("_NightBaseTint", new Color(1.18f, 1.12f, 1.02f, 1f));
            matRimFiligree.SetFloat("_Metallic", 0.58f);
            matRimFiligree.SetColor("_NightAmbientColor", new Color(0.55f, 0.52f, 0.68f, 1f));
            matRimFiligree.SetFloat("_NightRimStrength", 0.62f);
            EditorUtility.SetDirty(matRimFiligree);

            Material matMh01 = MakePropMat(propShader, "Mat_MH01_HeroCocoonTree", "MH-01_Hero_Cocoon_Tree_Day", 0.36f, 0.42f, 0.35f, 0.032f, 0.95f, new Color(1.16f, 0.98f, 0.58f), new Color(0.85f, 0.78f, 0.52f), failures);
            matMh01.SetColor("_BaseColor", new Color(0.92f, 0.90f, 0.88f, 1f));
            EditorUtility.SetDirty(matMh01);
            Material matMh03 = MakePropMat(propShader, "Mat_MH03_HeroMothTree", "MH-03_Hero_MothWing_Tree_Night", 0.44f, 0.25f, 1.48f, 0.032f, 0.95f, new Color(0.75f, 0.88f, 1.15f), new Color(0.52f, 0.86f, 1.32f), failures);
            Material matSheetA = MakePropMat(propShader, "Mat_SheetA_Mothhaven_SmallTrees", "SheetA_Mothhaven_SmallTrees", 0.42f, 0.38f, 1.42f, 0.030f, 0.95f, new Color(1.12f, 0.94f, 0.62f), new Color(0.50f, 0.84f, 1.30f), failures);
            matSheetA.SetColor("_BaseColor", new Color(0.92f, 0.90f, 0.88f, 1f));
            EditorUtility.SetDirty(matSheetA);
            Material matSheetD = MakePropMat(propShader, "Mat_SheetD_Mothhaven_Props", "SheetD_Mothhaven_Props_Flora", 0.42f, 0.35f, 1.45f, 0.0f, 0.95f, new Color(1.08f, 0.96f, 0.74f), new Color(0.58f, 0.82f, 1.20f), failures);
            Material matSheetDFoliage = MakePropMat(propShader, "Mat_SheetD_Mothhaven_Foliage", "SheetD_Mothhaven_Props_Flora", 0.42f, 0.35f, 1.65f, 0.028f, 0.95f, new Color(1.10f, 0.98f, 0.74f), new Color(0.55f, 0.88f, 1.28f), failures);
            Material matSheetE = MakePropMat(propShader, "Mat_SheetE_Mushrooms_StarFlora", "SheetE_Mothhaven_Mushrooms_StarFlora", 0.48f, 0.35f, 2.15f, 0.022f, 0.95f, new Color(1.10f, 0.96f, 0.72f), new Color(0.55f, 0.92f, 1.42f), failures);

            Material matSheetB = MakePropMat(propShader, "Mat_SheetB_Lanterns_Boats", "SheetB_Solumbra_Lanterns_Boats", 0.72f, 0.30f, 2.35f, 0.0f, 1.0f, new Color(1.16f, 0.98f, 0.66f), new Color(1.22f, 0.92f, 0.52f), failures);
            // SW-05B Aqua Lantern (0-credit color variant reusing SW-05 mesh!)
            Material matSw05BAqua = LoadOrCreateMaterial($"{PropsMatsFolder}/Mat_SW05B_WaterLantern_Aqua.mat", propShader);
            matSw05BAqua.CopyPropertiesFromMaterial(matSheetB);
            SetTex(matSw05BAqua, "_BaseMap", $"{PropsTexFolder}/SW-05B_Celestial_Water_Lantern_Aqua_Albedo.png", failures);
            SetTex(matSw05BAqua, "_EmissionMap", $"{PropsTexFolder}/SW-05B_Celestial_Water_Lantern_Aqua_Emission.png", failures);
            matSw05BAqua.SetColor("_NightRimColor", new Color(0.45f, 1.15f, 1.38f, 1f));
            matSw05BAqua.SetFloat("_NightEmissionIntensity", 2.45f);
            EditorUtility.SetDirty(matSw05BAqua);

            Material matSw01 = MakePropMat(propShader, "Mat_SW01_SunAstrolabeArch", "SW-01_Starwell_Sun_Astrolabe_Arch", 0.80f, 0.75f, 0.45f, 0.0f, 1.0f, new Color(1.25f, 1.04f, 0.58f), new Color(0.85f, 0.82f, 0.65f), failures);
            Material matSw02 = MakePropMat(propShader, "Mat_SW02_MoonFiligreeArch", "SW-02_Starwell_Moon_Filigree_Arch", 0.82f, 0.25f, 2.30f, 0.0f, 1.0f, new Color(0.95f, 0.96f, 1.12f), new Color(0.76f, 0.88f, 1.38f), failures);

            // MH-05B Hourglass SandCore 3 sub-materials (GoldCaps, GlassBulb, ScrollingSand)
            Material matHgGold = LoadOrCreateMaterial($"{PropsMatsFolder}/Mat_MH05B_Hourglass_GoldCaps.mat", propShader);
            matHgGold.SetColor("_BaseColor", new Color(0.86f, 0.68f, 0.30f, 1f));
            matHgGold.SetFloat("_Metallic", 0.88f); matHgGold.SetFloat("_Smoothness", 0.74f);
            EditorUtility.SetDirty(matHgGold);

            Material matHgGlass = LoadOrCreateMaterial($"{PropsMatsFolder}/Mat_MH05B_Hourglass_GlassBulb.mat", Shader.Find("Universal Render Pipeline/Lit"));
            matHgGlass.SetFloat("_Surface", 1f); // Transparent
            matHgGlass.SetColor("_BaseColor", new Color(0.86f, 0.94f, 1.0f, 0.24f));
            matHgGlass.SetFloat("_Smoothness", 0.95f);
            matHgGlass.renderQueue = 3000;
            matHgGlass.SetOverrideTag("RenderType", "Transparent");
            matHgGlass.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            matHgGlass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            matHgGlass.SetInt("_ZWrite", 0);
            matHgGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(matHgGlass);

            Material matHgSand = LoadOrCreateMaterial($"{PropsMatsFolder}/Mat_MH05B_Hourglass_ScrollingSand.mat", propShader);
            SetTex(matHgSand, "_BaseMap", $"{PropsTexFolder}/MH-05B_ScrollingSand_Albedo.png", failures);
            SetTex(matHgSand, "_EmissionMap", $"{PropsTexFolder}/MH-05B_ScrollingSand_Emission.png", failures);
            matHgSand.SetFloat("_DayEmissionIntensity", 1.10f);
            matHgSand.SetFloat("_NightEmissionIntensity", 2.20f);
            matHgSand.SetColor("_NightBaseTint", new Color(0.72f, 0.56f, 1.35f, 1f));
            matHgSand.SetVector("_UVScrollSpeed", new Vector4(0f, -0.32f, 0f, 0f));
            EditorUtility.SetDirty(matHgSand);

            // Reusable Moss Clump Solumbra Material (Zero credit! Drives Quiet Moss Day -> Night cleanly on SM_MossClumps!)
            Material matMossClump = LoadOrCreateMaterial($"{PropsMatsFolder}/Mat_IS5_MossClump_DualPhase.mat", propShader);
            SetTex(matMossClump, "_BaseMap", $"{HexTexturesRoot}/T_IS5_Mothhaven_Day_Top.png", failures);
            SetTex(matMossClump, "_BumpMap", $"{HexTexturesRoot}/T_IS5_Mothhaven_Day_Top_Normal.png", failures);
            matMossClump.SetColor("_BaseColor", new Color(0.92f, 0.98f, 0.78f, 1f));
            matMossClump.SetColor("_NightBaseTint", new Color(0.32f, 0.54f, 0.68f, 1f));
            matMossClump.SetFloat("_Metallic", 0f);
            matMossClump.SetFloat("_Smoothness", 0.16f);
            matMossClump.SetColor("_NightRimColor", new Color(0.35f, 0.88f, 0.96f, 1f));
            matMossClump.SetFloat("_NightRimStrength", 0.36f);
            EditorUtility.SetDirty(matMossClump);

            // Build all single-material prop prefabs
            var map = new (string key, string fbxName, Material mat, uint layerMask)[]
            {
                ("ED-01A",         "ED-01A_Eden_Pavilion_Day.fbx",         matEd01A,        SolumbraEdenLightLayerMask),
                ("ED-01B",         "ED-01B_Eden_Pavilion_Night.fbx",       matEd01B,        SolumbraEdenLightLayerMask),
                ("ED-02",          "ED-02_Mossy_Sundial_Mound.fbx",        matSheetCSundial,SolumbraEdenLightLayerMask),
                ("ED-03",          "ED-03_Corner_Lantern_Bollard.fbx",     matSheetB,       SolumbraEdenLightLayerMask),
                ("ED-04",          "ED-04_SunRose_Bush.fbx",               matSheetC,       SolumbraEdenLightLayerMask),
                ("ED-05",          "ED-05_MoonBell_Bush.fbx",              matSheetC,       SolumbraEdenLightLayerMask),
                ("ED-RimFiligree", "ED-RimFiligree.fbx",                   matRimFiligree,  SolumbraEdenLightLayerMask),
                ("MH-01",          "MH-01_Hero_Cocoon_Tree_Day.fbx",       matMh01,         1u),
                ("MH-02",          "MH-02_Small_Cocoon_Tree_Day.fbx",      matSheetA,       1u),
                ("MH-03",          "MH-03_Hero_MothWing_Tree_Night.fbx",   matMh03,         1u),
                ("MH-04",          "MH-04_Small_MothWing_Tree_Night.fbx",  matSheetA,       1u),
                ("MH-05",          "MH-05_Hourglass_RockArch.fbx",         matSheetD,       1u),
                ("MH-06",          "MH-06_Root_Hollow_Den.fbx",            matSheetD,       1u),
                ("MH-07",          "MH-07_Fairy_Bell_Flower.fbx",          matSheetDFoliage,1u),
                ("MH-08",          "MH-08_Curled_Fern_Wildflower.fbx",     matSheetDFoliage,1u),
                ("MH-09",          "MH-09_Day_Puff_Mushrooms.fbx",         matSheetE,       1u),
                ("MH-10",          "MH-10_Night_Glow_Mushrooms.fbx",       matSheetE,       1u),
                ("SW-01",          "SW-01_Starwell_Sun_Astrolabe_Arch.fbx",matSw01,         1u),
                ("SW-02",          "SW-02_Starwell_Moon_Filigree_Arch.fbx",matSw02,         1u),
                ("SW-03",          "SW-03_Corner_Star_Pillar.fbx",         matSheetB,       1u),
                ("SW-04",          "SW-04_Golden_Origami_Boat.fbx",        matSheetB,       1u),
                ("SW-05",          "SW-05_Celestial_Water_Lantern.fbx",    matSheetB,       1u),
                ("SW-05B_Aqua",    "SW-05_Celestial_Water_Lantern.fbx",    matSw05BAqua,    1u),
                ("SW-06",          "SW-06_Corner_Star_Flora_Tuft.fbx",     matSheetE,       1u),
            };

            foreach (var item in map)
            {
                string fbxPath = $"{PropsRoot}/{item.fbxName}";
                Mesh mesh = LoadPrimaryMeshFromFbx(fbxPath);
                if (mesh == null) { failures.Add($"Missing prop mesh in '{fbxPath}'."); continue; }

                string prefPath = $"{PropsPrefFolder}/{item.key}.prefab";
                var go = new GameObject(item.key);
                try
                {
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = item.mat;
                    mr.renderingLayerMask = item.layerMask;
                    prefabs[item.key] = PrefabUtility.SaveAsPrefabAsset(go, prefPath);
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }

            // Build MH-05B Hourglass SandCore (3 submesh slots mapped accurately by submesh/material name!)
            {
                string fbxPath = $"{PropsRoot}/MH-05B_Hourglass_SandCore.fbx";
                Mesh mesh = LoadPrimaryMeshFromFbx(fbxPath);
                if (mesh != null)
                {
                    var go = new GameObject("MH-05B");
                    try
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        int sc = mesh.subMeshCount;
                        var mats = new Material[sc];
                        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                        Renderer fbxR = fbxAsset != null ? fbxAsset.GetComponentInChildren<Renderer>() : null;
                        for (int s = 0; s < sc; s++)
                        {
                            string mName = (fbxR != null && s < fbxR.sharedMaterials.Length && fbxR.sharedMaterials[s] != null)
                                ? fbxR.sharedMaterials[s].name : "";
                            if (mName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0) mats[s] = matHgGlass;
                            else if (mName.IndexOf("Sand", StringComparison.OrdinalIgnoreCase) >= 0) mats[s] = matHgSand;
                            else mats[s] = matHgGold;
                        }
                        mr.sharedMaterials = mats;
                        prefabs["MH-05B"] = PrefabUtility.SaveAsPrefabAsset(go, $"{PropsPrefFolder}/MH-05B.prefab");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(go); }
                }
                else failures.Add($"Missing mesh in '{fbxPath}'.");
            }

            // Build 3 Reusable Solumbra Moss Clump Prefabs (0-credit reuse from HexTilesNature!)
            var mossSources = new (string key, string path)[]
            {
                ("IS5_MossClumpA", SharedMossClump0Path),
                ("IS5_MossClumpB", SharedMossClump2Path),
                ("IS5_MossClumpC", SharedMossClump5Path),
            };
            foreach (var ms in mossSources)
            {
                Mesh m = LoadPrimaryMeshFromFbx(ms.path);
                if (m == null) continue;
                var go = new GameObject(ms.key);
                try
                {
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = matMossClump;
                    prefabs[ms.key] = PrefabUtility.SaveAsPrefabAsset(go, $"{PropsPrefFolder}/{ms.key}.prefab");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }

            return prefabs;
        }

        private static Material MakePropMat(
            Shader shader, string matName, string texPrefix, float smoothness,
            float dayEm, float nightEm, float windAmp, float normalScale,
            Color dayRim, Color nightRim, List<string> failures)
        {
            Material mat = LoadOrCreateMaterial($"{PropsMatsFolder}/{matName}.mat", shader);
            SetTex(mat, "_BaseMap", $"{PropsTexFolder}/{texPrefix}_Albedo.png", failures);
            SetTex(mat, "_BumpMap", $"{PropsTexFolder}/{texPrefix}_Normal.png", failures);
            SetTex(mat, "_MetallicGlossMap", $"{PropsTexFolder}/{texPrefix}_MetallicSmoothness.png", failures);

            string emPath = $"{PropsTexFolder}/{texPrefix}_Emission.png";
            Texture2D emTex = AssetDatabase.LoadAssetAtPath<Texture2D>(emPath);
            mat.SetTexture("_EmissionMap", emTex);

            mat.SetFloat("_BumpScale", normalScale);
            mat.SetFloat("_Metallic", 1.0f);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_DayEmissionIntensity", emTex != null ? dayEm : 0f);
            mat.SetFloat("_NightEmissionIntensity", emTex != null ? nightEm : 0f);
            mat.SetFloat("_WindAmplitude", windAmp);
            mat.SetColor("_DayRimColor", new Color(dayRim.r, dayRim.g, dayRim.b, 1f));
            mat.SetFloat("_DayRimStrength", 0.14f);
            mat.SetColor("_NightRimColor", new Color(nightRim.r, nightRim.g, nightRim.b, 1f));
            mat.SetFloat("_NightRimStrength", 0.36f);
            mat.SetColor("_NightAmbientColor", new Color(0.30f, 0.35f, 0.60f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =========================================================================
        // 6. 3 COMPLETE INTERACTIVE 6-HEX SHOWCASE DIORAMA PREFABS
        // =========================================================================

        private static void BuildSixHexDioramaPrefabs(
            Material matEden, Material matMothhaven, Material matStarwell, Material matStarwellWater,
            Dictionary<string, GameObject> props, List<string> failures)
        {
            var hexes = HexBiomeSurfaceMeshBuilder.GetUprightTriangleHexes(6);
            HexBiomeSurfaceMeshBuilder.ComputeClusterBoundsXZ(hexes, out Vector2 minXZ, out Vector2 maxXZ, out Vector3 centroidXZ);

            Vector3 QToLocal(float tx, float yPngTopDown, float y)
            {
                float wx = Mathf.Lerp(minXZ.x, maxXZ.x, tx) - centroidXZ.x;
                float wz = Mathf.Lerp(minXZ.y, maxXZ.y, 1f - yPngTopDown) - centroidXZ.z;
                return new Vector3(wx, y, wz);
            }

            // Build Particle Material for Golden Butterflies & Firefly Stars
            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            Material matButterflyVfx = LoadOrCreateMaterial($"{PropsMatsFolder}/Mat_IS5_VFX_GoldenButterfly.mat", partShader);
            SetTex(matButterflyVfx, "_BaseMap", $"{PropsTexFolder}/T_IS5_VFX_GoldenButterfly_Sprite.png", failures);
            matButterflyVfx.SetFloat("_Surface", 1f);
            matButterflyVfx.SetFloat("_Blend", 0f); // Alpha blend
            matButterflyVfx.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            matButterflyVfx.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            matButterflyVfx.SetInt("_ZWrite", 0);
            matButterflyVfx.renderQueue = 3100;
            EditorUtility.SetDirty(matButterflyVfx);

            Material matFireflyVfx = LoadOrCreateMaterial($"{PropsMatsFolder}/Mat_IS5_VFX_FireflyStar.mat", partShader);
            SetTex(matFireflyVfx, "_BaseMap", $"{PropsTexFolder}/T_IS5_VFX_FireflyStar_Sprite.png", failures);
            matFireflyVfx.SetFloat("_Surface", 1f);
            matFireflyVfx.SetFloat("_Blend", 2f); // Additive glow
            matFireflyVfx.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            matFireflyVfx.SetInt("_DstBlend", (int)BlendMode.One);
            matFireflyVfx.SetInt("_ZWrite", 0);
            matFireflyVfx.renderQueue = 3100;
            EditorUtility.SetDirty(matFireflyVfx);

            // --- DIORAMA 1: EDEN (Vitraux Gazebo Day <-> Nocturna Lantern Night + ED-RimFiligree + Isolated Moon-Orb Light!) ---
            {
                var root = new GameObject("Solumbra_Diorama_Eden_6Hex");
                try
                {
                    AttachClusterPrefab(root.transform, $"{HexPrefabsFolder}/Solumbra_Eden_6Hex.prefab");
                    var shared = new GameObject("SharedProps"); shared.transform.SetParent(root.transform, false);
                    var dayRoot = new GameObject("DayProps");   dayRoot.transform.SetParent(root.transform, false);
                    var ngtRoot = new GameObject("NightProps"); ngtRoot.transform.SetParent(root.transform, false);

                    float h = 2.60f;
                    // Hero Pavilions centered directly on QA02 gobo center (0.50, 0.438)!
                    PlaceProp(dayRoot.transform, props, "ED-01A", QToLocal(0.50f, 0.44f, h), 0f, 1.05f);
                    PlaceProp(ngtRoot.transform, props, "ED-01B", QToLocal(0.50f, 0.44f, h), 0f, 1.05f);

                    // Shared Sundial & Corner Lantern Bollards
                    PlaceProp(shared.transform, props, "ED-02", QToLocal(0.75f, 0.67f, h), -22f, 0.92f);
                    PlaceProp(shared.transform, props, "ED-03", QToLocal(0.16f, 0.80f, h), 18f,  0.90f);
                    PlaceProp(shared.transform, props, "ED-03", QToLocal(0.84f, 0.80f, h), -18f, 0.90f);

                    // Day SunRose Bushes vs Night MoonBell Bushes hugging gazebo flanks
                    Vector2[] bushPts = { new Vector2(0.25f, 0.55f), new Vector2(0.19f, 0.69f), new Vector2(0.76f, 0.54f), new Vector2(0.83f, 0.68f) };
                    float[] bushRots  = { 24f, -15f, -32f, 18f };
                    float[] bushScls  = { 1.05f, 0.92f, 1.02f, 0.88f };
                    for (int b = 0; b < bushPts.Length; b++)
                    {
                        PlaceProp(dayRoot.transform, props, "ED-04", QToLocal(bushPts[b].x, bushPts[b].y, h), bushRots[b], bushScls[b]);
                        PlaceProp(ngtRoot.transform, props, "ED-05", QToLocal(bushPts[b].x, bushPts[b].y, h), bushRots[b], bushScls[b]);
                    }

                    // 3 Sculpted ED-RimFiligree corner brackets snapped to the exact front 3 outer 120-deg hex vertices!
                    // Front row hexes are r=0: (-1,0), (0,0), (1,0); each bottom outer vertex is (center.x, center.z - OuterRadius)
                    for (int qh = -1; qh <= 1; qh++)
                    {
                        Vector3 hc = HexMetrics.HexToWorldPosition(new HexCoordinates(qh, 0), 0f) - centroidXZ;
                        Vector3 tip = new Vector3(hc.x, h + 0.004f, hc.z - HexMetrics.OuterRadius);
                        PlaceProp(shared.transform, props, "ED-RimFiligree", tip, 0f, 1.0f);
                    }

                    // Isolated Warm Golden Point Light inside ED-01B Moon Orb (Rendering Layer 1 ONLY -> 0 leak!)
                    var orbLightGo = new GameObject("ED01B_IsolatedMoonOrbLight");
                    orbLightGo.transform.SetParent(ngtRoot.transform, false);
                    orbLightGo.transform.localPosition = QToLocal(0.50f, 0.44f, h + 1.65f);
                    Light orbLight = orbLightGo.AddComponent<Light>();
                    orbLight.type = LightType.Point;
                    orbLight.color = new Color(1.0f, 0.76f, 0.36f, 1f);
                    orbLight.intensity = 4.5f;
                    orbLight.range = 6.2f;
                    orbLight.shadows = LightShadows.None;
                    orbLight.renderingLayerMask = (int)SolumbraEdenLightLayerMask;

                    // Golden Butterfly ambient sprites around Night Gazebo dome (matching V3_01A Right!)
                    AddAmbientVfx(ngtRoot.transform, "VFX_EdenButterflies", QToLocal(0.50f, 0.44f, h + 2.25f), matButterflyVfx, 1.55f, 0.24f, 6);

                    var ctrl = root.AddComponent<SolumbraPhasePreviewController>();
                    ctrl.Configure(dayRoot, ngtRoot, new[] { orbLight }, new[] { 4.5f }, SolumbraPhasePreviewController.CollectSolumbraRenderers(root.transform));
                    PrefabUtility.SaveAsPrefabAsset(root, $"{DioramasFolder}/Solumbra_Diorama_Eden_6Hex.prefab");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }

            // --- DIORAMA 2: MOTHHAVEN (Golden Cocoon Wood Day <-> MothWing Grove Night + Y-Clearing + MossClumps!) ---
            {
                var root = new GameObject("Solumbra_Diorama_Mothhaven_6Hex");
                try
                {
                    AttachClusterPrefab(root.transform, $"{HexPrefabsFolder}/Solumbra_Mothhaven_6Hex.prefab");
                    var shared = new GameObject("SharedProps"); shared.transform.SetParent(root.transform, false);
                    var dayRoot = new GameObject("DayProps");   dayRoot.transform.SetParent(root.transform, false);
                    var ngtRoot = new GameObject("NightProps"); ngtRoot.transform.SetParent(root.transform, false);

                    float h = 1.80f;
                    // Back-center Hero Tree (MH-01 Day / MH-03 Night) + Left/Right Small Trees (MH-02 / MH-04)
                    PlaceProp(dayRoot.transform, props, "MH-01", QToLocal(0.45f, 0.27f, h), -12f, 1.05f);
                    PlaceProp(ngtRoot.transform, props, "MH-03", QToLocal(0.45f, 0.27f, h), -12f, 1.05f);

                    PlaceProp(dayRoot.transform, props, "MH-02", QToLocal(0.24f, 0.56f, h), 18f,  0.96f);
                    PlaceProp(ngtRoot.transform, props, "MH-04", QToLocal(0.24f, 0.56f, h), 18f,  0.96f);

                    PlaceProp(dayRoot.transform, props, "MH-02", QToLocal(0.76f, 0.56f, h), -24f, 0.94f);
                    PlaceProp(ngtRoot.transform, props, "MH-04", QToLocal(0.76f, 0.56f, h), -24f, 0.94f);

                    // Hourglass Arch + Animated SandCore right behind the Y-clearing apex!
                    Vector3 hgPos = QToLocal(0.58f, 0.37f, h);
                    PlaceProp(shared.transform, props, "MH-05",  hgPos, -14f, 0.95f);
                    PlaceProp(shared.transform, props, "MH-05B", hgPos, -14f, 0.95f);

                    // Root Hollow Den nestled along front-left mossy bank
                    PlaceProp(shared.transform, props, "MH-06", QToLocal(0.32f, 0.61f, h), 28f, 0.88f);

                    // Day Puff Mushrooms vs Night Glow Mushrooms along mossy left/right flanks
                    Vector2[] mushPts = { new Vector2(0.17f, 0.77f), new Vector2(0.82f, 0.76f), new Vector2(0.67f, 0.60f) };
                    float[] mushRots  = { 15f, -20f, -35f };
                    float[] mushScls  = { 0.92f, 0.95f, 0.78f };
                    for (int m = 0; m < mushPts.Length; m++)
                    {
                        PlaceProp(dayRoot.transform, props, "MH-09", QToLocal(mushPts[m].x, mushPts[m].y, h), mushRots[m], mushScls[m]);
                        PlaceProp(ngtRoot.transform, props, "MH-10", QToLocal(mushPts[m].x, mushPts[m].y, h), mushRots[m], mushScls[m]);
                    }

                    // Fairy Bell Flowers & Curled Ferns framing mossy edges (keeping front Y-clearing 100% open!)
                    PlaceProp(shared.transform, props, "MH-07", QToLocal(0.28f, 0.45f, h), 12f,  0.86f);
                    PlaceProp(shared.transform, props, "MH-07", QToLocal(0.78f, 0.66f, h), -26f, 0.84f);
                    PlaceProp(shared.transform, props, "MH-08", QToLocal(0.12f, 0.72f, h), 32f,  0.90f);
                    PlaceProp(shared.transform, props, "MH-08", QToLocal(0.86f, 0.81f, h), -40f, 0.88f);

                    // 0-Credit Reusable 3D MossClumps hugging tree roots & outer hex rim (just like 02_GoldenCocoonWood!)
                    PlaceProp(shared.transform, props, "IS5_MossClumpA", QToLocal(0.20f, 0.66f, h - 0.02f), 20f,  0.65f);
                    PlaceProp(shared.transform, props, "IS5_MossClumpB", QToLocal(0.79f, 0.67f, h - 0.02f), -45f, 0.62f);
                    PlaceProp(shared.transform, props, "IS5_MossClumpC", QToLocal(0.49f, 0.31f, h - 0.02f), 75f,  0.58f);
                    PlaceProp(shared.transform, props, "IS5_MossClumpA", QToLocal(0.14f, 0.82f, h - 0.02f), 110f, 0.52f);
                    PlaceProp(shared.transform, props, "IS5_MossClumpB", QToLocal(0.86f, 0.82f, h - 0.02f), -90f, 0.52f);

                    AddAmbientVfx(ngtRoot.transform, "VFX_MothhavenFireflies", QToLocal(0.50f, 0.50f, h + 1.55f), matFireflyVfx, 2.2f, 0.16f, 12);

                    var ctrl = root.AddComponent<SolumbraPhasePreviewController>();
                    ctrl.Configure(dayRoot, ngtRoot, null, null, SolumbraPhasePreviewController.CollectSolumbraRenderers(root.transform));
                    PrefabUtility.SaveAsPrefabAsset(root, $"{DioramasFolder}/Solumbra_Diorama_Mothhaven_6Hex.prefab");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }

            // --- DIORAMA 3: STARWELL (Astrolabe Pool Day <-> Nebula Lantern Basin Night + 2-Lobe Water + Twin Floating Boats/Lanterns!) ---
            {
                var root = new GameObject("Solumbra_Diorama_Starwell_6Hex");
                try
                {
                    AttachClusterPrefab(root.transform, $"{HexPrefabsFolder}/Solumbra_Starwell_6Hex.prefab");
                    var shared = new GameObject("SharedProps"); shared.transform.SetParent(root.transform, false);
                    var dayRoot = new GameObject("DayProps");   dayRoot.transform.SetParent(root.transform, false);
                    var ngtRoot = new GameObject("NightProps"); ngtRoot.transform.SetParent(root.transform, false);

                    float h = 1.00f;
                    float waterY = h - 0.068f; // Exact EvaluateWaterSurfaceY!

                    // Hero Sun Astrolabe Arch (Day) / Moon Filigree Arch (Night) crowning the back alcove rim!
                    PlaceProp(dayRoot.transform, props, "SW-01", QToLocal(0.50f, 0.21f, h), 0f, 1.08f);
                    PlaceProp(ngtRoot.transform, props, "SW-02", QToLocal(0.50f, 0.21f, h), 0f, 1.08f);

                    // Flanking Corner Star Pillars + Star Flora Tufts along back shoulder terrace
                    PlaceProp(shared.transform, props, "SW-03", QToLocal(0.24f, 0.34f, h), 14f,  0.92f);
                    PlaceProp(shared.transform, props, "SW-03", QToLocal(0.76f, 0.34f, h), -14f, 0.92f);
                    PlaceProp(shared.transform, props, "SW-06", QToLocal(0.32f, 0.37f, h), 18f,  0.80f);
                    PlaceProp(shared.transform, props, "SW-06", QToLocal(0.68f, 0.37f, h), -18f, 0.80f);

                    // Floating Golden Origami Boats (Day) aligned EXACTLY on water shader _FloatAnchorA/B = (0.37, 0.50) & (0.63, 0.50) -> yPNG=0.50!
                    PlaceProp(dayRoot.transform, props, "SW-04", QToLocal(0.37f, 0.50f, waterY - 0.01f), 26f,  0.84f);
                    PlaceProp(dayRoot.transform, props, "SW-04", QToLocal(0.63f, 0.50f, waterY - 0.01f), -24f, 0.84f);

                    // Floating Twin Celestial Water Lanterns (Night: Left Gold SW-05 + Right Aqua SW-05B) aligned EXACTLY on _FloatAnchorA/B!
                    PlaceProp(ngtRoot.transform, props, "SW-05",       QToLocal(0.37f, 0.50f, waterY - 0.01f), 12f,  0.86f);
                    PlaceProp(ngtRoot.transform, props, "SW-05B_Aqua", QToLocal(0.63f, 0.50f, waterY - 0.01f), -12f, 0.86f);

                    AddAmbientVfx(ngtRoot.transform, "VFX_StarwellStardust", QToLocal(0.50f, 0.48f, h + 1.40f), matFireflyVfx, 2.0f, 0.14f, 10);

                    var ctrl = root.AddComponent<SolumbraPhasePreviewController>();
                    ctrl.Configure(dayRoot, ngtRoot, null, null, SolumbraPhasePreviewController.CollectSolumbraRenderers(root.transform));
                    PrefabUtility.SaveAsPrefabAsset(root, $"{DioramasFolder}/Solumbra_Diorama_Starwell_6Hex.prefab");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
        }

        private static void AttachClusterPrefab(Transform parent, string prefabPath)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (p == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
        }

        private static void PlaceProp(Transform parent, Dictionary<string, GameObject> dict, string key, Vector3 pos, float rotY, float scale)
        {
            if (!dict.TryGetValue(key, out GameObject prefab) || prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            inst.transform.localScale = Vector3.one * scale;
        }

        private static void AddAmbientVfx(Transform parent, string name, Vector3 pos, Material mat, float radius, float size, int count)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 4.5f;
            main.startSpeed = 0.08f;
            main.startSize = size;
            main.maxParticles = count;
            var em = ps.emission;
            em.rateOverTime = count / 3.0f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = radius;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        private static Material LoadOrCreateMaterial(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static void SetTex(Material mat, string prop, string texPath, List<string> failures)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                failures.Add($"[Island5Setup] Missing texture '{texPath}' for '{mat.name}.{prop}'.");
                return;
            }
            if (mat.HasProperty(prop)) mat.SetTexture(prop, tex);
        }

        private static Mesh LoadPrimaryMeshFromFbx(string fbxPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Mesh m) return m;
            }
            return null;
        }

        private static Mesh SaveOrReplaceMeshAsset(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
