using System.Collections.Generic;
using System.IO;
using LLMUnity;
using Mergifence.AI;
using Mergifence.Battle3D;
using Mergifence.Core;
using Mergifence.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Mergifence.Editor
{
    /// <summary>
    /// UI Toolkit 에셋(PanelSettings, Korean FontAsset) 및
    /// 심플 초록 잔디 3D 전장 + UTF-8 로컬 HTTP Qwen 3.5 2B Vulkan SampleScene 자동 빌더.
    /// </summary>
    public static class MergifenceSceneBuilder
    {
        private const string UiDir = "Assets/Mergifence/UI";
        private const string FontDir = "Assets/Mergifence/UI/Fonts";
        private const string PanelSettingsPath = UiDir + "/MergifencePanelSettings.asset";
        private const string TextSettingsPath = UiDir + "/MergifenceTextSettings.asset";
        private const string MainFontAssetPath = FontDir + "/MonaKorean_SDF.asset";
        private const string EmojiFontAssetPath = FontDir + "/MonaEmoji_SDF.asset";
        private const string UxmlPath = UiDir + "/Mergifence.uxml";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string BuildVersionStampPath = UiDir + "/.scene_v8_dots_graphics";

        [InitializeOnLoadMethod]
        private static void AutoBuildIfOutdated()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(PanelSettingsPath) || !File.Exists(BuildVersionStampPath) || !File.Exists(GrassMapPrefabBuilder.PrefabPath))
                {
                    BuildAllInternal();
                    File.WriteAllText(BuildVersionStampPath, "v8_dots_graphics_armies");
                    AssetDatabase.SaveAssets();
                    Debug.Log("[MergifenceSceneBuilder] DOTS 대규모 군단전 + 업그레이드 셰이더 씬 자동 구축 완료!");
                }
            };
        }

        [MenuItem("Mergifence/Rebuild Scene & UI Assets")]
        public static void BuildAllMenu()
        {
            BuildAllInternal();
            File.WriteAllText(BuildVersionStampPath, "v8_dots_graphics_armies");
            AssetDatabase.SaveAssets();
            Debug.Log("[MergifenceSceneBuilder] 3D 잔디 맵 Prefab 및 UI Toolkit 에셋 재구축 완료!");
        }

        public static void BuildAllBatch()
        {
            BuildAllInternal();
            File.WriteAllText(BuildVersionStampPath, "v8_dots_graphics_armies");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MergifenceSceneBuilder] Batch build completed successfully.");
        }

        private static void BuildAllInternal()
        {
            EnsureFolder(UiDir);
            EnsureFolder(FontDir);
            EnsureFolder("Assets/Scenes");

            GrassMapPrefabBuilder.BuildOrUpdateMapPrefab();
            PanelTextSettings textSettings = BuildTextSettings();
            BuildPanelSettings(textSettings);
            AssetDatabase.SaveAssets();
            RegisterLocalModel();
            BuildMainScene();
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            string folderName = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, folderName);
        }

        private static FontAsset CreateOrLoadFontAsset(string ttfAssetPath, string outputAssetPath, bool isColorEmoji)
        {
            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfAssetPath);
            if (sourceFont == null)
            {
                Debug.LogWarning($"[MergifenceSceneBuilder] 폰트 파일을 찾을 수 없습니다: {ttfAssetPath}");
                return null;
            }

            if (File.Exists(outputAssetPath))
            {
                AssetDatabase.DeleteAsset(outputAssetPath);
            }

            FontAsset fontAsset = FontAsset.CreateFontAsset(sourceFont);
            if (fontAsset == null) return null;

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            if (isColorEmoji) fontAsset.isMultiAtlasTexturesEnabled = true;

            AssetDatabase.CreateAsset(fontAsset, outputAssetPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = Path.GetFileNameWithoutExtension(outputAssetPath) + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = Path.GetFileNameWithoutExtension(outputAssetPath) + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            return fontAsset;
        }

        private static PanelTextSettings BuildTextSettings()
        {
            FontAsset koreanFont = CreateOrLoadFontAsset(
                "Assets/TextMesh Pro/Fonts/MonaS10x12.ttf", MainFontAssetPath, isColorEmoji: false);
            FontAsset emojiFont = CreateOrLoadFontAsset(
                "Assets/TextMesh Pro/Fonts/Mona12ColorEmoji.ttf", EmojiFontAssetPath, isColorEmoji: true);

            PanelTextSettings textSettings = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(TextSettingsPath);
            if (textSettings == null)
            {
                textSettings = ScriptableObject.CreateInstance<PanelTextSettings>();
                AssetDatabase.CreateAsset(textSettings, TextSettingsPath);
            }

            var fallbacks = new List<FontAsset>();
            if (emojiFont != null) fallbacks.Add(emojiFont);
            if (koreanFont != null)
            {
                koreanFont.fallbackFontAssetTable = new List<FontAsset>(fallbacks);
                EditorUtility.SetDirty(koreanFont);
            }

            var so = new SerializedObject(textSettings);
            var defaultFontProp = so.FindProperty("m_DefaultFontAsset");
            if (defaultFontProp != null && koreanFont != null) defaultFontProp.objectReferenceValue = koreanFont;

            var fallbackProp = so.FindProperty("m_FallbackFontAssets");
            if (fallbackProp != null)
            {
                fallbackProp.ClearArray();
                for (int i = 0; i < fallbacks.Count; i++)
                {
                    fallbackProp.InsertArrayElementAtIndex(i);
                    fallbackProp.GetArrayElementAtIndex(i).objectReferenceValue = fallbacks[i];
                }
            }

            var emojiFallbackProp = so.FindProperty("m_EmojiFallbackTextAssets");
            if (emojiFallbackProp != null && emojiFont != null)
            {
                emojiFallbackProp.ClearArray();
                emojiFallbackProp.InsertArrayElementAtIndex(0);
                emojiFallbackProp.GetArrayElementAtIndex(0).objectReferenceValue = emojiFont;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(textSettings);
            return textSettings;
        }

        private static PanelSettings BuildPanelSettings(PanelTextSettings textSettings)
        {
            PanelSettings panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelSettingsPath);
            }

            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.textSettings = textSettings;

            ThemeStyleSheet defaultTheme = FindDefaultRuntimeTheme();
            if (defaultTheme != null) panel.themeStyleSheet = defaultTheme;

            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static ThemeStyleSheet FindDefaultRuntimeTheme()
        {
            var direct = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI Toolkit/UnityThemes/UnityDefaultRuntimeTheme.tss");
            if (direct != null) return direct;

            string[] guids = AssetDatabase.FindAssets("UnityDefaultRuntimeTheme t:ThemeStyleSheet");
            foreach (string guid in guids)
            {
                var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(AssetDatabase.GUIDToAssetPath(guid));
                if (theme != null) return theme;
            }
            string[] anyGuids = AssetDatabase.FindAssets("t:ThemeStyleSheet");
            foreach (string guid in anyGuids)
            {
                var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(AssetDatabase.GUIDToAssetPath(guid));
                if (theme != null) return theme;
            }
            return null;
        }

        private static void RegisterLocalModel()
        {
            string fullModelPath = Path.Combine(Application.streamingAssetsPath, LocalAiService.RecommendedModelRelativePath);
            if (File.Exists(fullModelPath))
            {
                LLMManager.LoadModel(fullModelPath, log: true, label: "Qwen 3.5 2B (HX 370 Fast)");
            }
            else
            {
                Debug.LogWarning($"[MergifenceSceneBuilder] 모델 파일이 없습니다: {fullModelPath}");
            }
        }

        private static void BuildMainScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 중요: NewScene()이 미사용 에셋을 언로드하므로 반드시 NewScene() 호출 이후에 로드해야 null이 되지 않습니다!
            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            GameObject mapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrassMapPrefabBuilder.PrefabPath);

            // 1. 3D Perspective Camera (전장 전체가 한눈에 들어오는 Z축 후방 와이드 시점)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.68f, 0.84f, 0.88f, 1f);
            cam.orthographic = false;
            cam.fieldOfView = 42f;
            camGo.transform.position = new Vector3(0f, 23.5f, -34.5f);
            camGo.transform.LookAt(new Vector3(0f, 0f, -1.0f));
            camGo.AddComponent<AudioListener>();

            // 2. Directional Sun Light
            var lightGo = new GameObject("SunLight");
            var sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.97f, 0.90f);
            sun.intensity = 1.38f;
            sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -26f, 0f);

            // 3. 3D Battlefield + 씬 뷰에서도 바로 보이는 Map Prefab 인스턴스 연결
            var bfGo = new GameObject("TabsBattlefield3D");
            var battlefield = bfGo.AddComponent<TabsBattlefield3D>();
            if (mapPrefab != null)
            {
                var mapInst = (GameObject)PrefabUtility.InstantiatePrefab(mapPrefab, bfGo.transform);
                mapInst.name = "MergifenceGrassMap";
                Transform zoneTf = mapInst.transform.Find("BluePlacementZone");

                var bfSo = new SerializedObject(battlefield);
                bfSo.FindProperty("mapPrefabInstance").objectReferenceValue = mapInst;
                if (zoneTf != null) bfSo.FindProperty("placementZoneOverlay").objectReferenceValue = zoneTf.gameObject;
                bfSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 4. HX 370 Vulkan Local LLM (UTF-8 Local HTTP Server on 127.0.0.1:13333)
            var llmGo = new GameObject("LocalAI_Qwen35_2B_HX370");
            var llm = llmGo.AddComponent<LLM>();
            var llmSo = new SerializedObject(llm);
            llmSo.FindProperty("_model").stringValue = LocalAiService.RecommendedModelRelativePath;
            llmSo.FindProperty("_remote").boolValue = true;
            llmSo.FindProperty("_port").intValue = LocalAiService.LocalServerPort;
            llmSo.FindProperty("_numGPULayers").intValue = 99;
            llmSo.FindProperty("_flashAttention").boolValue = true;
            llmSo.FindProperty("_numThreads").intValue = 12;
            llmSo.FindProperty("_contextSize").intValue = 3072;
            llmSo.FindProperty("_batchSize").intValue = 512;
            llmSo.FindProperty("_parallelPrompts").intValue = 2;
            llmSo.FindProperty("_reasoning").boolValue = false;
            llmSo.ApplyModifiedPropertiesWithoutUndo();

            var aiService = llmGo.AddComponent<LocalAiService>();
            var aiSo = new SerializedObject(aiService);
            aiSo.FindProperty("llm").objectReferenceValue = llm;
            aiSo.ApplyModifiedPropertiesWithoutUndo();

            // 5. Game Systems
            var sysGo = new GameObject("GameSystems");
            var gameState = sysGo.AddComponent<GameStateManager>();
            var combatSim = sysGo.AddComponent<CombatSimulator>();
            var soundSvc = sysGo.AddComponent<SoundService>();
            WireAudioClips(soundSvc);

            // 6. UI Toolkit Overlay (SerializedObject로 m_PanelSettings 확실하게 직렬화!)
            var uiGo = new GameObject("MergifenceUI");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            VisualTreeAsset uxmlAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            var uiSo = new SerializedObject(uiDoc);
            var psProp = uiSo.FindProperty("m_PanelSettings");
            if (psProp != null) psProp.objectReferenceValue = panelSettings;
            var srcProp = uiSo.FindProperty("sourceAsset");
            if (srcProp != null) srcProp.objectReferenceValue = uxmlAsset;
            uiSo.ApplyModifiedPropertiesWithoutUndo();
            uiDoc.panelSettings = panelSettings;
            uiDoc.visualTreeAsset = uxmlAsset;
            EditorUtility.SetDirty(uiDoc);
            var uiController = uiGo.AddComponent<MergifenceUIController>();

            // 7. Bootstrapper
            var boot = sysGo.AddComponent<GameBootstrapper>();
            var bootSo = new SerializedObject(boot);
            bootSo.FindProperty("llm").objectReferenceValue = llm;
            bootSo.FindProperty("aiService").objectReferenceValue = aiService;
            bootSo.FindProperty("battlefield3D").objectReferenceValue = battlefield;
            bootSo.FindProperty("gameState").objectReferenceValue = gameState;
            bootSo.FindProperty("combatSimulator").objectReferenceValue = combatSim;
            bootSo.FindProperty("soundService").objectReferenceValue = soundSvc;
            bootSo.FindProperty("uiDocument").objectReferenceValue = uiDoc;
            bootSo.FindProperty("fallbackPanelSettings").objectReferenceValue = panelSettings;
            bootSo.FindProperty("uiController").objectReferenceValue = uiController;
            bootSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }

        private static void WireAudioClips(SoundService soundSvc)
        {
            var bgms = new List<AudioClip>();
            string[] bgmGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/04_Sounds/Bgm" });
            foreach (string guid in bgmGuids)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (clip != null) bgms.Add(clip);
            }

            AudioClip click = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/04_Sounds/Sfx/ClickSfxUp.mp3");
            AudioClip spawn = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/04_Sounds/Sfx/SpawnSfx.mp3");
            AudioClip hold = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/04_Sounds/Sfx/charging_[cut_1sec] (1).mp3");

            var so = new SerializedObject(soundSvc);
            var bgmProp = so.FindProperty("bgmClips");
            bgmProp.ClearArray();
            for (int i = 0; i < bgms.Count; i++)
            {
                bgmProp.InsertArrayElementAtIndex(i);
                bgmProp.GetArrayElementAtIndex(i).objectReferenceValue = bgms[i];
            }
            so.FindProperty("clickClip").objectReferenceValue = click;
            so.FindProperty("spawnClip").objectReferenceValue = spawn;
            so.FindProperty("holdClip").objectReferenceValue = hold;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
