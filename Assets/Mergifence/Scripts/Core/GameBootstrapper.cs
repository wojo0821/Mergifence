using LLMUnity;
using Mergifence.AI;
using Mergifence.Battle3D;
using Mergifence.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mergifence.Core
{
    /// <summary>
    /// 씬의 모든 핵심 서비스(듀얼 슬롯 Qwen 3.5 2B LLM, 3D TABS 전장, State, Combat, Audio, UI Toolkit)를 연결합니다.
    /// </summary>
    public class GameBootstrapper : MonoBehaviour
    {
        [SerializeField] private LLM llm;
        [SerializeField] private LocalAiService aiService;
        [SerializeField] private TabsBattlefield3D battlefield3D;
        [SerializeField] private GameStateManager gameState;
        [SerializeField] private CombatSimulator combatSimulator;
        [SerializeField] private SoundService soundService;
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private PanelSettings fallbackPanelSettings;
        [SerializeField] private MergifenceUIController uiController;

        private void Start()
        {
            if (llm == null) llm = FindAnyObjectByType<LLM>();
            if (aiService == null) aiService = FindAnyObjectByType<LocalAiService>();
            if (battlefield3D == null) battlefield3D = FindAnyObjectByType<TabsBattlefield3D>();
            if (gameState == null) gameState = FindAnyObjectByType<GameStateManager>();
            if (combatSimulator == null) combatSimulator = FindAnyObjectByType<CombatSimulator>();
            if (soundService == null) soundService = FindAnyObjectByType<SoundService>();
            if (uiDocument == null) uiDocument = FindAnyObjectByType<UIDocument>();
            if (uiController == null) uiController = FindAnyObjectByType<MergifenceUIController>();

            if (uiDocument != null && uiDocument.panelSettings == null)
            {
                uiDocument.panelSettings = fallbackPanelSettings != null
                    ? fallbackPanelSettings
                    : ScriptableObject.CreateInstance<PanelSettings>();
            }

            if (battlefield3D == null)
            {
                var bfGo = new GameObject("TabsBattlefield3D");
                battlefield3D = bfGo.AddComponent<TabsBattlefield3D>();
            }

            aiService?.Initialize(llm);
            gameState?.Initialize(aiService, combatSimulator, soundService, battlefield3D);
            uiController?.Bind(uiDocument, gameState, combatSimulator, aiService, soundService, battlefield3D);
        }
    }
}
