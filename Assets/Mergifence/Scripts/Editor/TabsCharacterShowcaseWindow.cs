using Mergifence.AI;
using Mergifence.Battle3D;
using Mergifence.Data;
using UnityEditor;
using UnityEngine;

namespace Mergifence.Editor
{
    /// <summary>
    /// Unity 에디터에서 Blender TABS 모듈형 캐릭터 커스터마이징과 로컬 AI(Qwen 3.5 2B)
    /// 결과물(타노스, 스폰지밥, 아이언맨 또는 직접 입력 프롬프트)을 씬에 즉시 소환·검증하는 윈도우.
    /// 메뉴: Mergifence / AI Character Customizer & Showcase
    /// </summary>
    public class TabsCharacterShowcaseWindow : EditorWindow
    {
        private string _customPrompt = "타노스 만들어줘";
        private string _lastLog = "Play 모드에서 로컬 Qwen 3.5 2B로 실시간 커스텀 생성하거나, 아래 버튼으로 씬에 3D 프리뷰를 소환하세요.";
        private bool _busy;

        [MenuItem("Mergifence/AI Character Customizer & Showcase")]
        public static void Open()
        {
            var win = GetWindow<TabsCharacterShowcaseWindow>("TABS AI Customizer");
            win.minSize = new Vector2(420, 340);
        }

        [MenuItem("Mergifence/Spawn TABS Showcase Lineup (Thanos, SpongeBob, Iron Man)")]
        public static void SpawnShowcaseLineupMenu()
        {
            SpawnShowcaseLineup();
        }

        private void OnGUI()
        {
            GUILayout.Label("TABS Blender 모듈형 캐릭터 + 로컬 AI 커스터마이징 검증", EditorStyles.boldLabel);
            EditorGUILayout.Space(6);

            EditorGUILayout.HelpBox(
                $"Blender FBX 모듈 키트 상태: {(TabsBlenderMeshKit.IsLoaded ? $"로드 완료 ({TabsBlenderMeshKit.MeshCount}개 메시)" : "임포트 대기 중 (Assets/Resources/TabsModular/TabsCharacterKit.fbx)")}",
                TabsBlenderMeshKit.IsLoaded ? MessageType.Info : MessageType.Warning);

            EditorGUILayout.Space(6);
            GUILayout.Label("1. 씬에 기본 쇼케이스 4종 소환 (TABS 기본 / 타노스 / 스폰지밥 / 아이언맨)", EditorStyles.boldLabel);
            if (GUILayout.Button("쇼케이스 4종 씬에 생성", GUILayout.Height(30)))
            {
                SpawnShowcaseLineup();
                _lastLog = "씬에 TABS_AI_Showcase 오브젝트(기본형, 타노스, 스폰지밥, 아이언맨)를 생성했습니다!";
            }

            EditorGUILayout.Space(10);
            GUILayout.Label("2. 로컬 AI (Qwen 3.5 2B) 직접 프롬프트 테스트 (Play 모드 권장)", EditorStyles.boldLabel);
            _customPrompt = EditorGUILayout.TextField("캐릭터 요청", _customPrompt);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("타노스")) _customPrompt = "타노스 만들어줘";
                if (GUILayout.Button("스폰지밥")) _customPrompt = "스폰지밥 만들어줘";
                if (GUILayout.Button("아이언맨")) _customPrompt = "아이언맨 만들어줘";
                if (GUILayout.Button("다스베이더")) _customPrompt = "다스베이더 만들어줘";
                if (GUILayout.Button("고블린")) _customPrompt = "머리 엄청 크고 다리 짧은 초록 고블린 만들어줘";
            }

            GUI.enabled = !_busy;
            if (GUILayout.Button(_busy ? "AI 생성 중..." : "로컬 AI로 3D 캐릭터 생성 & 소환", GUILayout.Height(32)))
            {
                _ = GenerateAndSpawnFromAiAsync(_customPrompt);
            }
            GUI.enabled = true;

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(_lastLog, MessageType.None);
        }

        private async System.Threading.Tasks.Task GenerateAndSpawnFromAiAsync(string prompt)
        {
            _busy = true;
            try
            {
                var ai = Object.FindAnyObjectByType<LocalAiService>();
                if (ai == null || !Application.isPlaying)
                {
                    // 에디터(비-Play) 모드에서는 규칙/제약 프리뷰로 즉시 생성 가능
                    string enriched = LocalAiService.EnrichPromptWithEntityHint(prompt);
                    var app = new CreatureAppearance { ApplyIntensity = 0.92f, CustomColors = true };
                    LocalAiService.ApplyExplicitPromptConstraints(enriched, ref app);
                    app = app.Sanitized(1f, 0.92f);
                    SpawnSinglePreview("AI_Preview_" + prompt, app, new Vector3(0f, 0f, -3.5f));
                    _lastLog = $"[에디터 프리뷰] Play 모드에서 실행하면 실제 Qwen 3.5 2B가 추론합니다.\n요약: {app.ToKoreanTagSummary()}";
                    return;
                }

                AiDraftResult draft = await ai.GenerateCustomCharacterAsync(prompt);
                SpawnSinglePreview($"AI_{draft.Name}", draft.Appearance, new Vector3(0f, 0f, -3.5f));
                _lastLog = $"[{(draft.FromAi ? "Qwen 3.5 2B" : "Fallback")} · {draft.ElapsedSeconds:0.00}s] {draft.Name} ({draft.SuggestedGrade})\n{draft.Description}\nRAW: {ai.LastRawCreatureOutput}";
            }
            finally
            {
                _busy = false;
                Repaint();
            }
        }

        public static void SpawnShowcaseLineup()
        {
            TabsBlenderMeshKit.Reload();
            var existing = GameObject.Find("TABS_AI_Showcase");
            if (existing != null) Undo.DestroyObjectImmediate(existing);

            var root = new GameObject("TABS_AI_Showcase");
            Undo.RegisterCreatedObjectUndo(root, "Spawn TABS AI Showcase");

            // 1. 기본 TABS 저폴리 인간형
            SpawnChild(root.transform, "01_TABS_Base", new Vector3(-4.5f, 0f, 0f), new CreatureAppearance
            {
                Body = BodyPreset.Human, Head = HeadPreset.Round, Scale = 1.0f,
                CustomColors = true, ApplyIntensity = 0.9f,
                SkinColorHex = "#3078eb", PrimaryColorHex = "#3078eb", SecondaryColorHex = "#1f355c", AccentColorHex = "#f0c238"
            });

            // 2. 타노스 (AI 생성 규격)
            SpawnChild(root.transform, "02_Thanos", new Vector3(-1.5f, 0f, 0f), new CreatureAppearance
            {
                Body = BodyPreset.Titan, Head = HeadPreset.Jaw, Scale = 1.38f, CustomMoveSpeed = 3.6f,
                HeadScale = 1.02f, TorsoWidth = 1.35f, TorsoHeight = 1.10f, TorsoDepth = 1.25f,
                ArmThickness = 1.38f, ArmLength = 1.08f, LegThickness = 1.30f, LegLength = 1.02f,
                Outfit = OutfitPreset.Royal, Accessory = AccessoryPreset.Gauntlet,
                Weapon = WeaponPreset.DoubleBlade, Offhand = OffhandPreset.Gauntlet, Aura = AuraPreset.Void,
                CustomColors = true, ApplyIntensity = 0.95f,
                SkinColorHex = "#7d45a8", PrimaryColorHex = "#f0c238", SecondaryColorHex = "#22345e", AccentColorHex = "#f0c238"
            });

            // 3. 스폰지밥 (AI 생성 규격)
            SpawnChild(root.transform, "03_SpongeBob", new Vector3(1.5f, 0f, 0f), new CreatureAppearance
            {
                Body = BodyPreset.Box, Head = HeadPreset.None, Scale = 0.74f, CustomMoveSpeed = 5.6f,
                HeadScale = 1.15f, TorsoWidth = 1.15f, TorsoHeight = 1.22f, TorsoDepth = 0.85f,
                ArmThickness = 0.50f, ArmLength = 0.92f, LegThickness = 0.50f, LegLength = 0.80f,
                Outfit = OutfitPreset.Suit, Accessory = AccessoryPreset.Tie, Weapon = WeaponPreset.Spatula,
                CustomColors = true, ApplyIntensity = 0.92f,
                SkinColorHex = "#fae028", PrimaryColorHex = "#f4f7fb", SecondaryColorHex = "#754624", AccentColorHex = "#d92629"
            });

            // 4. 아이언맨 (AI 생성 규격)
            SpawnChild(root.transform, "04_IronMan", new Vector3(4.5f, 0f, 0f), new CreatureAppearance
            {
                Body = BodyPreset.Human, Head = HeadPreset.VisorHelm, Scale = 1.06f, CustomMoveSpeed = 7.6f,
                HeadScale = 1.00f, TorsoWidth = 1.10f, TorsoHeight = 1.05f, TorsoDepth = 1.05f,
                ArmThickness = 1.05f, ArmLength = 1.00f, LegThickness = 1.05f, LegLength = 1.02f,
                Outfit = OutfitPreset.Cyber, Accessory = AccessoryPreset.ArcReactor,
                Back = BackPreset.Jetpack, Weapon = WeaponPreset.Plasma,
                CustomColors = true, ApplyIntensity = 0.95f,
                SkinColorHex = "#d92629", PrimaryColorHex = "#d92629", SecondaryColorHex = "#f0c238", AccentColorHex = "#42e3ff"
            });

            Selection.activeGameObject = root;
        }

        private static void SpawnSinglePreview(string objName, CreatureAppearance app, Vector3 pos)
        {
            TabsBlenderMeshKit.Reload();
            var existing = GameObject.Find(objName);
            if (existing != null) Undo.DestroyObjectImmediate(existing);
            var go = new GameObject(objName);
            Undo.RegisterCreatedObjectUndo(go, "Spawn AI Character");
            go.transform.position = pos;
            TabsCharacterBuilder.BuildCharacter(go.transform, app, isPlayerTeam: true);
            Selection.activeGameObject = go;
        }

        private static void SpawnChild(Transform parent, string name, Vector3 localPos, CreatureAppearance app)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            TabsCharacterBuilder.BuildCharacter(go.transform, app, isPlayerTeam: true);
        }
    }
}
