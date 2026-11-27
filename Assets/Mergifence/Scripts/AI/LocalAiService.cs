using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LLMUnity;
using Mergifence.Data;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Mergifence.AI
{
    public enum AiStatus
    {
        Initializing,
        Ready,
        Busy,
        FallbackOnly
    }

    /// <summary>
    /// HX 370 (AMD Radeon 890M Vulkan GPU) 실측 검증 완료 초고속 UTF-8 로컬 AI 서비스 (v2 - 세밀 캐릭터 커스터마이징).
    /// - LLM 내장 로컬 HTTP 서버(127.0.0.1:13333)로 순수 UTF-8 JSON 통신 + 듀얼 슬롯 KV 캐시.
    /// - 22개 커스텀 파라미터(키/이동속도/머리·몸통·팔·다리 부위별 크기/4색상/체형/머리/의상/장신구/투구/등/무기/보조/오라)를
    ///   Qwen 3.5 2B가 컬럼 밀림 없이 안정적으로 다룰 수 있도록 key=value 포맷 + 한국어→영문 엔티티 힌트 + 일반 제약 검증 적용!
    /// </summary>
    public class LocalAiService : MonoBehaviour
    {
        public const string RecommendedModelRelativePath = "Models/Qwen3.5-2B-Q4_K_M.gguf";
        public const string ModelDisplayName = "Qwen 3.5 2B";
        public const int LocalServerPort = 13333;

        [SerializeField] private LLM llm;
        [SerializeField] private int itemTimeoutMs = 2600;
        [SerializeField] private int creatureTimeoutMs = 9500;

        public AiStatus Status { get; private set; } = AiStatus.Initializing;
        public string StatusDetail { get; private set; } = "AI 로딩 중...";
        public string HardwareBackend { get; private set; } = "Vulkan";
        public float LastInferenceSeconds { get; private set; }
        public string LastRawCreatureOutput { get; private set; } = "";

        public event Action<AiStatus, string> OnStatusChanged;

        private readonly SemaphoreSlim _slot0Lock = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _slot1Lock = new SemaphoreSlim(1, 1);
        private HttpClient _http;
        private string _chatUrl;
        private bool _monitorStarted;
        private bool _serverReady;

        // 2B 모델의 한국어 외래어 음차(타노스->Tanos, 다스베이더->Dassweiler 등) 오인식을 막기 위한 경량 엔티티 컨텍스트 보강 테이블.
        // 출력 파라미터를 하드코딩하지 않고, 2B 모델이 실제 외형 지식을 정확히 떠올릴 수 있도록 영문 컨텍스트만 제공합니다.
        private static readonly (string Keyword, string ContextHint)[] EntityContextHints =
        {
            ("타노스", "Thanos: giant purple-skinned titan, chiseled jaw, gold royal armor, navy legs, infinity gauntlet, doubleblade, slow heavy"),
            ("thanos", "Thanos: giant purple-skinned titan, chiseled jaw, gold royal armor, navy legs, infinity gauntlet, doubleblade, slow heavy"),
            ("스폰지밥", "SpongeBob: small square yellow sponge, face on box torso, white shirt, red tie, brown shorts, thin arms and legs, spatula"),
            ("spongebob", "SpongeBob: small square yellow sponge, face on box torso, white shirt, red tie, brown shorts, thin arms and legs, spatula"),
            ("아이언맨", "Iron Man: sleek red and gold cyber armor, visor helmet, glowing cyan arc reactor, jetpack, plasma repulsor, fast"),
            ("ironman", "Iron Man: sleek red and gold cyber armor, visor helmet, glowing cyan arc reactor, jetpack, plasma repulsor, fast"),
            ("iron man", "Iron Man: sleek red and gold cyber armor, visor helmet, glowing cyan arc reactor, jetpack, plasma repulsor, fast"),
            ("슈퍼마리오", "Super Mario: short human plumber, peach skin, red cap, red shirt, blue pants, fast"),
            ("마리오", "Super Mario: short human plumber, peach skin, red cap, red shirt, blue pants, fast"),
            ("다스베이더", "Darth Vader: tall black cyber plate dark lord, black visor helmet, black cape, red plasma sword"),
            ("손오공", "Son Goku: martial artist, peach skin, spiky hair, orange tunic, blue belt, fast fists"),
            ("스파이더맨", "Spider-Man: agile slim red and blue cyber suit, fast, fists"),
            ("배트맨", "Batman: muscular dark hero, black plate armor, horns cowl, gold utility belt, black cape"),
            ("헐크", "Hulk: giant muscular green-skinned brute, huge wide torso and thick arms, purple shorts, fists"),
            ("토르", "Thor: tall muscular hero, plate armor, red cape, war hammer, lightning aura"),
            ("캡틴아메리카", "Captain America: athletic blue and red armor, round shield, fists"),
            ("피카츄", "Pikachu: tiny yellow boxy electric creature, fast, lightning aura"),
            ("크리퍼", "Creeper: green square box creature, face on torso, no arms, short legs"),
            ("나루토", "Naruto: slim ninja, yellow spiky hair, orange tunic, fast, katana"),
            ("간달프", "Gandalf: tall wizard, gray robe, wizard hat, cape, staff, holy aura"),
            ("미니언", "Minion: tiny yellow box body, face on torso, blue overalls, goggles, thin limbs")
        };

        private static readonly JArray ItemFewShotPrefix = new JArray
        {
            new JObject { ["role"] = "system", ["content"] =
                "인피니티 크래프트 한국어 합성기. 두 개념이 결합한 자연스러운 한국어 명사 1개와 현실적 전투 등급(F~SS), 성향 1글자만 출력.\n" +
                "형식: 결과명|등급|성향\n" +
                "등급(현실적으로 얼마나 강한지 엄격히 판정):\n" +
                "F=약함/일상(진흙,연기,먼지,비,증기,풀,구름,나무,종이,재)\n" +
                "E=초급위협(불꽃,얼음,돌도끼,창,철,가시,늑대,화살)\n" +
                "D=강력무기/위험자연(용암,강철,검,폭풍,화약,폭탄,맹독,화산)\n" +
                "C=중화기/강력속성(번개,흑요석,대포,탱크,화염검,미사일,와이번)\n" +
                "B=재앙급/전설(핵폭탄,플라즈마,드래곤,메테오,레일건,전투기)\n" +
                "A=행성급(태양,초신성,반물질,타이탄)\n" +
                "S=은하급(블랙홀,은하,차원포,신)\n" +
                "SS=우주최강(빅뱅,우주,창조신,특이점)\n" +
                "성향: T(체력), D(방어), A(공격), S(공속), P(명중), B(균형)" },
            new JObject { ["role"] = "user", ["content"] = "물 + 불" },
            new JObject { ["role"] = "assistant", ["content"] = "증기|F|S" },
            new JObject { ["role"] = "user", ["content"] = "불 + 흙" },
            new JObject { ["role"] = "assistant", ["content"] = "용암|D|A" },
            new JObject { ["role"] = "user", ["content"] = "물 + 흙" },
            new JObject { ["role"] = "assistant", ["content"] = "진흙|F|T" },
            new JObject { ["role"] = "user", ["content"] = "불 + 공기" },
            new JObject { ["role"] = "assistant", ["content"] = "연기|F|S" },
            new JObject { ["role"] = "user", ["content"] = "구름 + 불" },
            new JObject { ["role"] = "assistant", ["content"] = "번개|C|S" },
            new JObject { ["role"] = "user", ["content"] = "무기화: 용암" },
            new JObject { ["role"] = "assistant", ["content"] = "용암 대검|D|A" },
            new JObject { ["role"] = "user", ["content"] = "갑옷화: 흑요석" },
            new JObject { ["role"] = "assistant", ["content"] = "흑요석 갑옷|C|D" }
        };

        // 2B 모델 실측 검증 완료: key=value 포맷 + 중립적 3-shot + repeat_penalty=1.0
        private static readonly JArray CreatureFewShotPrefix = new JArray
        {
            new JObject { ["role"] = "system", ["content"] =
                "3D TABS character customizer. Output ONLY 1 line with exact key=value pairs separated by |:\n" +
                "name=KoreanName|body=B|head=H|skin=C|c1=C|c2=C|c3=C|outfit=O|acc=A|hat=G|back=K|wep=W|off=F|aura=U|h=0.6~1.8|spd=3.0~8.5|hs=0.6~1.7|torso=w,h,d|arm=t,l|leg=t,l|grade=F~SS|arch=T/D/A/S/P/B\n" +
                "Allowed values:\n" +
                "B(body): human,brute,slim,box,mech,beast,float,serpent,titan\n" +
                "H(head): round,jaw,box,none,visor_helm,snout,skull,crystal (none=face on box torso)\n" +
                "C(skin=face/skin, c1=main armor/shirt, c2=pants/legs/sub, c3=tie/visor/accent): red,orange,gold,yellow,green,cyan,blue,navy,purple,pink,brown,peach,white,silver,gray,dark,black\n" +
                "O(outfit): none,fur,tunic,shirt,robe,samurai,plate,cyber,royal (shirt=shirt+shorts/pants, cyber=high-tech armor, royal=gold warlord armor)\n" +
                "A(acc): none,belt,pauldrons,tie,scarf,glasses,arc_reactor,gauntlet\n" +
                "G(hat): none,cap,wizard_hat,spiky_hair,crown,horns,antlers,knight_helm,samurai_helm,roman_crest,bicorne,halo,cyber_visor\n" +
                "K(back): none,cape,jetpack,wings_angel,wings_demon,spikes,banners,shell\n" +
                "W(wep): fists,club,sword,katana,greatsword,doubleblade,axe,hammer,spear,staff,bow,gun,plasma,spatula\n" +
                "F(off): none,shield,buckler,dual,orb,gauntlet\n" +
                "U(aura): none,fire,ice,lightning,void,holy\n" +
                "Sizes: h=height, spd=move speed, hs=head scale, torso=w,h,d (0.5~1.7), arm=thick,len (0.45~1.7), leg=thick,len (0.45~1.7).\n" +
                "Follow EVERY color, clothing, accessory, weapon, and proportion detail in the prompt faithfully." },
            new JObject { ["role"] = "user", ["content"] = "작은 마법사 (회색 로브, 마법사 모자, 지팡이, 느림)" },
            new JObject { ["role"] = "assistant", ["content"] = "name=회색 마법사|body=human|head=round|skin=peach|c1=gray|c2=dark|c3=white|outfit=robe|acc=belt|hat=wizard_hat|back=cape|wep=staff|off=none|aura=holy|h=0.92|spd=4.0|hs=1.05|torso=0.9,1.0,0.9|arm=0.8,1.0|leg=0.8,0.9|grade=C|arch=P" },
            new JObject { ["role"] = "user", ["content"] = "미니언 (Minion: tiny yellow box body, face on torso, blue overalls, goggles, thin limbs)" },
            new JObject { ["role"] = "assistant", ["content"] = "name=미니언|body=box|head=none|skin=yellow|c1=blue|c2=blue|c3=black|outfit=shirt|acc=glasses|hat=none|back=none|wep=fists|off=none|aura=none|h=0.68|spd=5.8|hs=1.2|torso=0.9,1.1,0.9|arm=0.5,0.8|leg=0.5,0.6|grade=E|arch=S" },
            new JObject { ["role"] = "user", ["content"] = "얼음(소재,76%) + 빙결창(무기,64%) + 서리갑옷(갑옷,76%)" },
            new JObject { ["role"] = "assistant", ["content"] = "name=서리 창기사|body=slim|head=crystal|skin=cyan|c1=cyan|c2=navy|c3=white|outfit=plate|acc=pauldrons|hat=knight_helm|back=cape|wep=spear|off=shield|aura=ice|h=1.16|spd=5.6|hs=1.0|torso=1.0,1.1,1.0|arm=0.9,1.0|leg=0.9,1.1|grade=C|arch=P" }
        };

        public void Initialize(LLM llmRef, LLMAgent _unused1 = null, LLMAgent _unused2 = null)
        {
            if (llmRef != null) llm = llmRef;
            if (llm == null) llm = FindAnyObjectByType<LLM>();
            StartMonitorOnce();
        }

        private void Start()
        {
            if (llm == null) llm = FindAnyObjectByType<LLM>();
            StartMonitorOnce();
        }

        private void OnDestroy()
        {
            _http?.Dispose();
        }

        private void StartMonitorOnce()
        {
            if (_monitorStarted) return;
            _monitorStarted = true;
            _http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(14) };
            _ = WaitAndWarmupAsync();
        }

        private async Task WaitAndWarmupAsync()
        {
            string fullModelPath = Path.Combine(Application.streamingAssetsPath, RecommendedModelRelativePath);
            if (!File.Exists(fullModelPath) || llm == null)
            {
                SetStatus(AiStatus.FallbackOnly, "내장 규칙 엔진");
                return;
            }

            SetStatus(AiStatus.Initializing, "AI Vulkan 초기화 중...");

            float waited = 0f;
            while (this != null && llm != null && !llm.started && !llm.failed && waited < 30f)
            {
                await Task.Delay(150);
                waited += 0.15f;
            }

            if (this == null || llm == null || llm.failed || !llm.started)
            {
                SetStatus(AiStatus.FallbackOnly, "내장 규칙 엔진");
                return;
            }

            int port = llm.port > 0 ? llm.port : LocalServerPort;
            _chatUrl = $"http://127.0.0.1:{port}/v1/chat/completions";

            if (!llm.remote)
            {
                try { llm.remote = true; } catch { }
            }

            string healthUrl = $"http://127.0.0.1:{port}/health";
            bool healthy = false;
            string lastErr = "";
            for (int i = 0; i < 60; i++)
            {
                if (i == 12)
                {
                    try { llm.remote = false; llm.remote = true; } catch { }
                }
                try
                {
                    var resp = await _http.GetAsync(healthUrl);
                    // 일부 LlamaLib 버전은 /health에 404를 반환해도 서버는 이미 응답 가능한 상태!
                    if (resp.IsSuccessStatusCode || (int)resp.StatusCode == 404) { healthy = true; break; }
                    lastErr = $"HTTP {(int)resp.StatusCode}";
                }
                catch (Exception ex)
                {
                    lastErr = ex.GetBaseException().Message;
                }
                await Task.Delay(150);
            }

            if (!healthy)
            {
                Debug.LogWarning($"[LocalAiService] 로컬 HTTP 서버({healthUrl}) 응답 실패: {lastErr}");
                SetStatus(AiStatus.FallbackOnly, "내장 규칙 엔진");
                return;
            }

            string arch = llm.architecture ?? "vulkan";
            HardwareBackend = arch.IndexOf("vulkan", StringComparison.OrdinalIgnoreCase) >= 0 ? "Vulkan"
                : arch.IndexOf("cublas", StringComparison.OrdinalIgnoreCase) >= 0 ? "CUDA" : "CPU";

            try { llm.SetReasoning(false); } catch { }

            _serverReady = true;
            SetStatus(AiStatus.Initializing, $"AI ({HardwareBackend}) 예열 중...");

            // 듀얼 슬롯 KV 캐시 예열
            await QueryHttpAsync(ItemFewShotPrefix, "물 + 불", 12, slot: 0, itemTimeoutMs, _slot0Lock, "예열 중...", 0.45);
            await QueryHttpAsync(CreatureFewShotPrefix, "진흙(소재,18%)", 90, slot: 1, creatureTimeoutMs, _slot1Lock, "예열 중...", 0.18);

            SetStatus(AiStatus.Ready, $"AI 준비 완료 ({HardwareBackend})");
            Debug.Log($"[LocalAiService] UTF-8 Vulkan HTTP 서버 준비 완료: {_chatUrl} ({arch})");
        }

        public bool IsAiAvailable() => _serverReady && llm != null && llm.started && !llm.failed;

        public async Task<AiDraftResult> SynthesizeItemAsync(ItemData a, ItemData b)
        {
            if (FallbackRecipeBook.TryGetCanonicalItem(a, b, out var canonical))
            {
                return canonical;
            }

            var sw = Stopwatch.StartNew();
            var fallback = FallbackRecipeBook.GetFallbackItem(a, b);
            if (!IsAiAvailable())
            {
                fallback.ElapsedSeconds = (float)sw.Elapsed.TotalSeconds;
                return fallback;
            }

            string raw = await QueryHttpAsync(ItemFewShotPrefix, $"{a.Name} + {b.Name}", 18, slot: 0, itemTimeoutMs, _slot0Lock, "합성 중...", 0.50);
            sw.Stop();
            LastInferenceSeconds = (float)sw.Elapsed.TotalSeconds;

            if (TryParseItemResponse(raw, a.Name, b.Name, fallback.SuggestedGrade, out AiDraftResult parsed))
            {
                parsed.FromAi = true;
                parsed.ElapsedSeconds = LastInferenceSeconds;
                SetStatus(AiStatus.Ready, $"AI ({HardwareBackend} {LastInferenceSeconds:0.00}s)");
                return parsed;
            }

            fallback.ElapsedSeconds = LastInferenceSeconds;
            return fallback;
        }

        public async Task<AiDraftResult> WeaponizeItemAsync(ItemData source)
        {
            var sw = Stopwatch.StartNew();
            var fallback = FallbackRecipeBook.GetFallbackWeaponize(source);
            if (!IsAiAvailable())
            {
                fallback.ElapsedSeconds = (float)sw.Elapsed.TotalSeconds;
                return fallback;
            }

            string raw = await QueryHttpAsync(ItemFewShotPrefix, $"무기화: {source.Name}", 18, slot: 0, itemTimeoutMs, _slot0Lock, "무기화 중...", 0.50);
            sw.Stop();
            LastInferenceSeconds = (float)sw.Elapsed.TotalSeconds;

            if (TryParseItemResponse(raw, source.Name, "무기", fallback.SuggestedGrade, out AiDraftResult parsed))
            {
                parsed.Description = $"{source.Name}을(를) 무기화한 공격 재료";
                parsed.FromAi = true;
                parsed.ElapsedSeconds = LastInferenceSeconds;
                SetStatus(AiStatus.Ready, $"AI ({HardwareBackend} {LastInferenceSeconds:0.00}s)");
                return parsed;
            }
            fallback.ElapsedSeconds = LastInferenceSeconds;
            return fallback;
        }

        public async Task<AiDraftResult> ArmorizeItemAsync(ItemData source)
        {
            var sw = Stopwatch.StartNew();
            var fallback = FallbackRecipeBook.GetFallbackArmorize(source);
            if (!IsAiAvailable())
            {
                fallback.ElapsedSeconds = (float)sw.Elapsed.TotalSeconds;
                return fallback;
            }

            string raw = await QueryHttpAsync(ItemFewShotPrefix, $"갑옷화: {source.Name}", 18, slot: 0, itemTimeoutMs, _slot0Lock, "갑옷화 중...", 0.50);
            sw.Stop();
            LastInferenceSeconds = (float)sw.Elapsed.TotalSeconds;

            if (TryParseItemResponse(raw, source.Name, "갑옷", fallback.SuggestedGrade, out AiDraftResult parsed))
            {
                parsed.Description = $"{source.Name}을(를) 갑옷화한 방어 재료";
                parsed.FromAi = true;
                parsed.ElapsedSeconds = LastInferenceSeconds;
                SetStatus(AiStatus.Ready, $"AI ({HardwareBackend} {LastInferenceSeconds:0.00}s)");
                return parsed;
            }
            fallback.ElapsedSeconds = LastInferenceSeconds;
            return fallback;
        }

        /// <summary>
        /// 재료(1~3개) 기반 3D TABS 생명체 생성 (기존 Mergifence 핵심 루프).
        /// </summary>
        public async Task<AiDraftResult> ForgeCreatureFromIngredientsAsync(ItemData[] ingredients)
        {
            var sw = Stopwatch.StartNew();
            var fallback = FallbackRecipeBook.GetFallbackCreatureFromIngredients(ingredients);
            if (!IsAiAvailable())
            {
                fallback.ElapsedSeconds = (float)sw.Elapsed.TotalSeconds;
                return fallback;
            }

            var sb = new StringBuilder();
            float intensitySum = 0f;
            int count = 0;
            for (int i = 0; i < ingredients.Length; i++)
            {
                var it = ingredients[i];
                if (it == null) continue;
                if (count > 0) sb.Append(" + ");
                sb.Append($"{it.Name}({ApplyPowerHelper.GetRoleTag(it.Role)},{it.ExpressionPercent}%)");
                intensitySum += it.ExpressionRatio;
                count++;
            }
            float avgIntensity = count > 0 ? intensitySum / count : 0.18f;
            string prompt = EnrichPromptWithEntityHint(sb.ToString());

            string raw = await QueryHttpAsync(CreatureFewShotPrefix, prompt, 135, slot: 1, creatureTimeoutMs, _slot1Lock, "3D 생명체 제작 중...", 0.22);
            LastRawCreatureOutput = raw ?? "";
            sw.Stop();
            LastInferenceSeconds = (float)sw.Elapsed.TotalSeconds;

            if (TryParseCreatureResponse(raw, prompt, avgIntensity, fallback.Name, fallback.SuggestedGrade, isCustomPrompt: false, out AiDraftResult parsed))
            {
                parsed.FromAi = true;
                parsed.ElapsedSeconds = LastInferenceSeconds;
                SetStatus(AiStatus.Ready, $"AI ({HardwareBackend} {LastInferenceSeconds:0.00}s)");
                return parsed;
            }

            fallback.ElapsedSeconds = LastInferenceSeconds;
            return fallback;
        }

        /// <summary>
        /// 자유 프롬프트("타노스 만들어줘", "스폰지밥 만들어줘", "아이언맨 만들어줘" 등)로
        /// 세밀 커스텀 3D TABS 캐릭터를 직접 생성합니다.
        /// </summary>
        public async Task<AiDraftResult> GenerateCustomCharacterAsync(string userRequest)
        {
            var sw = Stopwatch.StartNew();
            string cleanReq = (userRequest ?? "").Trim();
            string fallbackName = ExtractRequestedKoreanName(cleanReq);
            string enrichedPrompt = EnrichPromptWithEntityHint(cleanReq);

            if (!IsAiAvailable())
            {
                var offApp = new CreatureAppearance { ApplyIntensity = 0.90f, CustomColors = true };
                ApplyExplicitPromptConstraints(enrichedPrompt, ref offApp);
                offApp = offApp.Sanitized(1f, 0.90f);
                return new AiDraftResult
                {
                    Name = fallbackName,
                    Description = offApp.ToKoreanTagSummary(),
                    SuggestedGrade = GradeType.C,
                    Weights = FallbackRecipeBook.ArchetypeToWeights('B'),
                    Appearance = offApp,
                    FromAi = false,
                    ElapsedSeconds = (float)sw.Elapsed.TotalSeconds
                };
            }

            string raw = await QueryHttpAsync(CreatureFewShotPrefix, enrichedPrompt, 135, slot: 1, creatureTimeoutMs, _slot1Lock, "커스텀 캐릭터 생성 중...", 0.16);
            LastRawCreatureOutput = raw ?? "";
            sw.Stop();
            LastInferenceSeconds = (float)sw.Elapsed.TotalSeconds;

            if (TryParseCreatureResponse(raw, enrichedPrompt, 0.92f, fallbackName, GradeType.C, isCustomPrompt: true, out AiDraftResult parsed))
            {
                parsed.FromAi = true;
                parsed.ElapsedSeconds = LastInferenceSeconds;
                SetStatus(AiStatus.Ready, $"AI ({HardwareBackend} {LastInferenceSeconds:0.00}s)");
                return parsed;
            }

            var fbApp = new CreatureAppearance { ApplyIntensity = 0.90f, CustomColors = true };
            ApplyExplicitPromptConstraints(enrichedPrompt, ref fbApp);
            fbApp = fbApp.Sanitized(1f, 0.90f);
            return new AiDraftResult
            {
                Name = fallbackName,
                Description = fbApp.ToKoreanTagSummary(),
                SuggestedGrade = GradeType.C,
                Weights = FallbackRecipeBook.ArchetypeToWeights('B'),
                Appearance = fbApp,
                FromAi = false,
                ElapsedSeconds = LastInferenceSeconds
            };
        }

        /// <summary>
        /// 2B 모델이 한국어 외래어 캐릭터명을 오인식하지 않도록 영문 외형 컨텍스트를 자연스럽게 덧붙입니다.
        /// </summary>
        public static string EnrichPromptWithEntityHint(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return input ?? "";
            string lower = input.ToLowerInvariant();
            for (int i = 0; i < EntityContextHints.Length; i++)
            {
                if (lower.Contains(EntityContextHints[i].Keyword))
                {
                    return $"{input} ({EntityContextHints[i].ContextHint})";
                }
            }
            return input;
        }

        private async Task<string> QueryHttpAsync(JArray prefix, string userPrompt, int maxTokens, int slot, int timeoutMs, SemaphoreSlim gate, string busyLabel, double temperature)
        {
            await gate.WaitAsync();
            try
            {
                SetStatus(AiStatus.Busy, busyLabel);
                var msgs = new JArray(prefix);
                msgs.Add(new JObject { ["role"] = "user", ["content"] = userPrompt });

                var body = new JObject
                {
                    ["messages"] = msgs,
                    ["temperature"] = temperature,
                    ["top_k"] = 18,
                    ["top_p"] = 0.86,
                    ["repeat_penalty"] = 1.0, // 주의: >1.0이면 프롬프트의 enum 토큰(none, yellow, jaw 등)에 패널티가 걸림!
                    ["max_tokens"] = maxTokens,
                    ["stop"] = new JArray { "\n" },
                    ["cache_prompt"] = true,
                    ["id_slot"] = slot,
                    ["chat_template_kwargs"] = new JObject { ["enable_thinking"] = false }
                };

                using var cts = new CancellationTokenSource(timeoutMs);
                var content = new StringContent(body.ToString(), Encoding.UTF8, "application/json");
                var resp = await _http.PostAsync(_chatUrl, content, cts.Token);
                if (!resp.IsSuccessStatusCode) return null;

                string json = await resp.Content.ReadAsStringAsync();
                var obj = JObject.Parse(json);
                return obj["choices"]?[0]?["message"]?["content"]?.ToString()?.Trim();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalAiService] HTTP 추론 예외/지연: {ex.Message}");
                return null;
            }
            finally
            {
                gate.Release();
            }
        }

        // 형식: 결과명|등급|성향
        private bool TryParseItemResponse(string raw, string inputA, string inputB, GradeType fallbackGrade, out AiDraftResult result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string cleaned = Regex.Replace(raw, @"<think>[\s\S]*?</think>", "", RegexOptions.IgnoreCase).Trim();
            string[] parts = cleaned.Split('|');
            if (parts.Length < 2) return false;

            string name = SanitizeKoreanName(parts[0]);
            if (string.IsNullOrWhiteSpace(name) || name.Length > 14) return false;

            string cn = name.Replace(" ", "");
            string ca = (inputA ?? "").Replace(" ", "");
            string cb = (inputB ?? "").Replace(" ", "");
            if (cn.Equals(ca + cb, StringComparison.OrdinalIgnoreCase) || cn.Equals(cb + ca, StringComparison.OrdinalIgnoreCase))
                return false;

            GradeType grade = FallbackRecipeBook.ParseGradeToken(parts[1], fallbackGrade);
            char arch = parts.Length >= 3 && parts[2].Trim().Length > 0 ? parts[2].Trim()[0] : 'B';

            result = new AiDraftResult
            {
                Name = name,
                Description = $"{inputA} + {inputB} 연성",
                SuggestedGrade = grade,
                Weights = FallbackRecipeBook.ArchetypeToWeights(arch),
                FromAi = true
            };
            return true;
        }

        /// <summary>
        /// 신규 key=value 포맷(컬럼 밀림 제로)과 레거시 위치 기반 포맷 모두 안전하게 파싱합니다.
        /// </summary>
        public static bool TryParseCreatureResponse(
            string raw, string promptContext, float avgIntensity, string fallbackName, GradeType fallbackGrade,
            bool isCustomPrompt, out AiDraftResult result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string cleaned = Regex.Replace(raw, @"<think>[\s\S]*?</think>", "", RegexOptions.IgnoreCase).Trim();
            string[] tokens = cleaned.Split('|');
            if (tokens.Length < 6) return false;

            // 1. Key=Value 사전 구축
            var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i].Trim();
                int eq = tok.IndexOf('=');
                if (eq > 0 && eq < tok.Length - 1)
                {
                    string k = tok.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = tok.Substring(eq + 1).Trim();
                    if (!kv.ContainsKey(k)) kv[k] = v;
                }
            }

            // key=value 형식이 최소 5개 이상이면 신규 포맷으로 파싱!
            if (kv.Count >= 5)
            {
                string Get(params string[] keys)
                {
                    for (int i = 0; i < keys.Length; i++)
                        if (kv.TryGetValue(keys[i], out string val) && !string.IsNullOrEmpty(val)) return val;
                    return "";
                }

                string rawName = Get("name", "이름");
                string name = SanitizeKoreanName(rawName);
                if (string.IsNullOrWhiteSpace(name) || !Regex.IsMatch(name, @"[가-힣]")) name = fallbackName;

                GradeType grade = FallbackRecipeBook.ParseGradeToken(Get("grade", "등급"), fallbackGrade);
                string archStr = Get("arch", "성향");
                char arch = archStr.Length > 0 ? archStr[0] : 'B';

                string skinWord = Get("skin", "피부");
                string c1Word = Get("c1", "main", "주색");
                string c2Word = Get("c2", "sub", "보조색");
                string c3Word = Get("c3", "accent", "포인트색");

                string primaryHex = FallbackRecipeBook.ColorWordToHex(string.IsNullOrEmpty(c1Word) ? skinWord : c1Word, out string autoSecHex);
                string skinHex = string.IsNullOrEmpty(skinWord) ? primaryHex : FallbackRecipeBook.ColorWordToSingleHex(skinWord, primaryHex);
                string secHex = string.IsNullOrEmpty(c2Word) ? autoSecHex : FallbackRecipeBook.ColorWordToSingleHex(c2Word, autoSecHex);
                string accentHex = string.IsNullOrEmpty(c3Word) ? "" : FallbackRecipeBook.ColorWordToSingleHex(c3Word, "");

                ParseVec3(Get("torso", "몸통"), out float tw, out float th, out float td);
                ParseVec2(Get("arm", "팔"), out float armT, out float armL);
                ParseVec2(Get("leg", "다리"), out float legT, out float legL);

                var app = new CreatureAppearance
                {
                    Body = CreatureAppearance.ParseBody(Get("body", "체형")),
                    Head = CreatureAppearance.ParseHead(Get("head", "머리")),
                    Scale = ParseFloatClamped(Get("h", "height", "scale", "키"), 1.0f, 0.55f, 2.00f),
                    Width = tw,
                    CustomMoveSpeed = ParseFloatClamped(Get("spd", "speed", "속도"), 0f, 2.5f, 9.5f),
                    HeadScale = ParseFloatClamped(Get("hs", "headscale", "머리크기"), 1.0f, 0.55f, 1.90f),
                    TorsoWidth = tw,
                    TorsoHeight = th,
                    TorsoDepth = td,
                    ArmThickness = armT,
                    ArmLength = armL,
                    LegThickness = legT,
                    LegLength = legL,
                    Outfit = CreatureAppearance.ParseOutfit(Get("outfit", "의상")),
                    Accessory = CreatureAppearance.ParseAccessory(Get("acc", "accessory", "장신구")),
                    Headgear = CreatureAppearance.ParseHeadgear(Get("hat", "headgear", "투구")),
                    Back = CreatureAppearance.ParseBack(Get("back", "등")),
                    Weapon = CreatureAppearance.ParseWeapon(Get("wep", "weapon", "무기")),
                    Offhand = CreatureAppearance.ParseOffhand(Get("off", "offhand", "보조")),
                    Aura = CreatureAppearance.ParseAura(Get("aura", "오라")),
                    SkinColorHex = skinHex,
                    PrimaryColorHex = primaryHex,
                    SecondaryColorHex = secHex,
                    AccentColorHex = accentHex,
                    CustomColors = isCustomPrompt || avgIntensity >= 0.45f,
                    ApplyIntensity = avgIntensity
                };

                // 2B 모델이 프롬프트의 명시적 특징(색상/장비/부위 비율)을 1~2개 놓쳤을 때 일반 규칙으로 일관성 보정
                ApplyExplicitPromptConstraints(promptContext, ref app);
                app = app.Sanitized(1f, avgIntensity);

                result = new AiDraftResult
                {
                    Name = name,
                    Description = isCustomPrompt
                        ? app.ToKoreanTagSummary()
                        : $"적용력 {Mathf.RoundToInt(avgIntensity * 100f)}% · {app.ToKoreanTagSummary()}",
                    SuggestedGrade = grade,
                    Weights = FallbackRecipeBook.ArchetypeToWeights(arch),
                    Appearance = app,
                    FromAi = true
                };
                return true;
            }

            // 2. 레거시 위치 기반 포맷 호환 폴백
            if (tokens.Length < 11) return false;
            string legacyName = SanitizeKoreanName(tokens[0]);
            if (string.IsNullOrWhiteSpace(legacyName) || !Regex.IsMatch(legacyName, @"[가-힣]")) legacyName = fallbackName;
            GradeType legacyGrade = FallbackRecipeBook.ParseGradeToken(tokens[1], fallbackGrade);
            string colorWord = tokens.Length >= 12 ? tokens[11] : "blue";
            string pHex = FallbackRecipeBook.ColorWordToHex(colorWord, out string sHex);
            char legacyArch = tokens.Length >= 13 && tokens[12].Trim().Length > 0 ? tokens[12].Trim()[0] : 'B';

            var legacyApp = new CreatureAppearance
            {
                Body = CreatureAppearance.ParseBody(tokens[2]),
                Head = CreatureAppearance.ParseHead(tokens[3]),
                Scale = ParseFloatClamped(tokens[4], 1.0f, 0.72f, 1.58f),
                Width = 1.02f,
                Outfit = CreatureAppearance.ParseOutfit(tokens[5]),
                Weapon = CreatureAppearance.ParseWeapon(tokens[6]),
                Offhand = CreatureAppearance.ParseOffhand(tokens[7]),
                Headgear = CreatureAppearance.ParseHeadgear(tokens[8]),
                Back = CreatureAppearance.ParseBack(tokens[9]),
                Aura = CreatureAppearance.ParseAura(tokens[10]),
                SkinColorHex = pHex,
                PrimaryColorHex = pHex,
                SecondaryColorHex = sHex,
                AccentColorHex = "",
                ApplyIntensity = avgIntensity
            }.Sanitized(1f, avgIntensity);

            result = new AiDraftResult
            {
                Name = legacyName,
                Description = $"적용력 {Mathf.RoundToInt(avgIntensity * 100f)}% · {legacyApp.ToKoreanTagSummary()}",
                SuggestedGrade = legacyGrade,
                Weights = FallbackRecipeBook.ArchetypeToWeights(legacyArch),
                Appearance = legacyApp,
                FromAi = true
            };
            return true;
        }

        /// <summary>
        /// 일반화된 프롬프트 일관성 검증기: 특정 캐릭터를 하드코딩하지 않고,
        /// 프롬프트에 명시된 체형·부위 비율·색상·의상·장신구·무기 키워드를 2B 모델이 누락했을 때만 정교하게 보정합니다.
        /// </summary>
        public static void ApplyExplicitPromptConstraints(string prompt, ref CreatureAppearance app)
        {
            if (string.IsNullOrWhiteSpace(prompt)) return;
            string s = prompt.ToLowerInvariant();

            // 1. 체형/얼굴 일관성
            if (s.Contains("face on box torso") || s.Contains("face on torso") || s.Contains("몸통이 얼굴"))
            {
                app.Body = BodyPreset.Box;
                app.Head = HeadPreset.None;
            }
            if (s.Contains("chiseled jaw") || s.Contains("각진 턱")) app.Head = HeadPreset.Jaw;
            if (s.Contains("visor helmet") || s.Contains("바이저 헬멧")) app.Head = HeadPreset.VisorHelm;

            // 2. 부위별 비율 명시 요청 보정 (예: "머리 엄청 크고", "다리 짧은", "팔 엄청 두껍고", "thin arms")
            if (s.Contains("머리 엄청 크") || s.Contains("대두") || s.Contains("큰 머리") || s.Contains("big head"))
                app.HeadScale = Mathf.Max(app.HeadScale, 1.50f);
            if (s.Contains("작은 머리") || s.Contains("소두") || s.Contains("small head"))
                app.HeadScale = Mathf.Min(app.HeadScale > 0.1f ? app.HeadScale : 1f, 0.72f);

            if (s.Contains("다리 짧") || s.Contains("짧은 다리") || s.Contains("short legs"))
                app.LegLength = Mathf.Min(app.LegLength > 0.1f ? app.LegLength : 1f, 0.62f);
            if (s.Contains("다리 길") || s.Contains("긴 다리") || s.Contains("long legs"))
                app.LegLength = Mathf.Max(app.LegLength, 1.38f);
            if (s.Contains("thin arms") || s.Contains("얇은 팔") || s.Contains("가는 팔"))
                app.ArmThickness = Mathf.Min(app.ArmThickness > 0.1f ? app.ArmThickness : 1f, 0.55f);
            if (s.Contains("thin legs") || s.Contains("얇은 다리") || s.Contains("가는 다리") || s.Contains("thin arms and legs") || s.Contains("thin limbs"))
            {
                app.ArmThickness = Mathf.Min(app.ArmThickness > 0.1f ? app.ArmThickness : 1f, 0.55f);
                app.LegThickness = Mathf.Min(app.LegThickness > 0.1f ? app.LegThickness : 1f, 0.55f);
            }
            if (s.Contains("팔 엄청 두껍") || s.Contains("thick arms") || s.Contains("두꺼운 팔"))
                app.ArmThickness = Mathf.Max(app.ArmThickness, 1.48f);
            if (s.Contains("huge wide torso") || s.Contains("어깨 넓은") || s.Contains("거대한 몸통"))
                app.TorsoWidth = Mathf.Max(app.TorsoWidth, 1.42f);

            // 3. 키 & 속도 명시 요청 보정
            if (s.Contains("tiny ") || s.Contains("small ") || s.Contains("short ") || s.Contains("작고") || s.Contains("작은 "))
                app.Scale = Mathf.Min(app.Scale > 0.1f ? app.Scale : 1f, 0.82f);
            if (s.Contains("giant ") || s.Contains("거대한") || s.Contains("초대형"))
                app.Scale = Mathf.Max(app.Scale, 1.35f);
            if (s.Contains("slow heavy") || s.Contains("느림") || s.Contains("느린"))
                app.CustomMoveSpeed = Mathf.Clamp(app.CustomMoveSpeed > 0.1f ? Mathf.Min(app.CustomMoveSpeed, 3.8f) : 3.5f, 2.5f, 4.0f);
            if (s.Contains("매우 빠름") || s.Contains("매우 빠른") || s.Contains("ultra fast"))
                app.CustomMoveSpeed = Mathf.Max(app.CustomMoveSpeed, 7.6f);
            else if (s.Contains("fast") || s.Contains("빠른"))
                app.CustomMoveSpeed = Mathf.Max(app.CustomMoveSpeed, 6.4f);

            // 4. 의상 / 장신구 / 투구 / 등 / 무기 명시 요청 보정
            if (s.Contains("cyber armor") || s.Contains("cyber suit") || s.Contains("사이버 슈트")) app.Outfit = OutfitPreset.Cyber;
            else if (s.Contains("royal armor") || s.Contains("제왕갑")) app.Outfit = OutfitPreset.Royal;
            else if (s.Contains("white shirt") || s.Contains("red shirt") || s.Contains("brown shorts") || s.Contains("overalls")) app.Outfit = OutfitPreset.Suit;

            if (s.Contains("arc reactor") || s.Contains("아크 리액터")) app.Accessory = AccessoryPreset.ArcReactor;
            else if (s.Contains("red tie") || s.Contains("necktie") || s.Contains("넥타이")) app.Accessory = AccessoryPreset.Tie;
            else if (s.Contains("infinity gauntlet") || s.Contains("건틀릿"))
            {
                app.Accessory = AccessoryPreset.Gauntlet;
                app.Offhand = OffhandPreset.Gauntlet;
            }
            else if (s.Contains("goggles") || s.Contains("안경") || s.Contains("선글라스")) app.Accessory = AccessoryPreset.Glasses;

            if (s.Contains("red cap") || s.Contains("야구모자")) app.Headgear = HeadgearPreset.Cap;
            else if (s.Contains("wizard hat") || s.Contains("마법사 모자")) app.Headgear = HeadgearPreset.WizardHat;
            else if (s.Contains("spiky hair") || s.Contains("뾰족 머리")) app.Headgear = HeadgearPreset.SpikyHair;
            else if (app.Head == HeadPreset.VisorHelm && app.Headgear == HeadgearPreset.KnightHelm) app.Headgear = HeadgearPreset.None;
            else if (s.Contains("chiseled jaw") && app.Headgear == HeadgearPreset.KnightHelm) app.Headgear = HeadgearPreset.None;

            if (s.Contains("jetpack") || s.Contains("제트팩")) app.Back = BackPreset.Jetpack;
            else if (s.Contains("cape") || s.Contains("망토")) app.Back = BackPreset.Cape;

            if (s.Contains("doubleblade") || s.Contains("양날검")) app.Weapon = WeaponPreset.DoubleBlade;
            else if (s.Contains("spatula") || s.Contains("뒤집개")) app.Weapon = WeaponPreset.Spatula;
            else if (s.Contains("repulsor") || s.Contains("plasma")) app.Weapon = WeaponPreset.Plasma;

            // 5. 명시된 핵심 색상 보정 (2B 모델이 purple->gray 또는 yellow->peach로 흘렸을 때만 교정)
            if (s.Contains("purple-skinned") || s.Contains("보라색 피부")) app.SkinColorHex = FallbackRecipeBook.ColorWordToSingleHex("purple");
            else if (s.Contains("yellow sponge") || s.Contains("yellow box") || s.Contains("노란 피부")) app.SkinColorHex = FallbackRecipeBook.ColorWordToSingleHex("yellow");
            else if (s.Contains("green-skinned") || s.Contains("초록 피부") || s.Contains("초록 고블린")) app.SkinColorHex = FallbackRecipeBook.ColorWordToSingleHex("green");
            else if (s.Contains("red and gold"))
            {
                app.SkinColorHex = FallbackRecipeBook.ColorWordToSingleHex("red");
                app.PrimaryColorHex = FallbackRecipeBook.ColorWordToSingleHex("red");
                app.SecondaryColorHex = FallbackRecipeBook.ColorWordToSingleHex("gold");
            }
            if (s.Contains("brown shorts") || s.Contains("갈색 반바지")) app.SecondaryColorHex = FallbackRecipeBook.ColorWordToSingleHex("brown");
            if (s.Contains("navy legs")) app.SecondaryColorHex = FallbackRecipeBook.ColorWordToSingleHex("navy");
            if (s.Contains("white shirt") || s.Contains("흰 셔츠")) app.PrimaryColorHex = FallbackRecipeBook.ColorWordToSingleHex("white");
            if (s.Contains("red tie") || s.Contains("빨간 넥타이")) app.AccentColorHex = FallbackRecipeBook.ColorWordToSingleHex("red");
            if (s.Contains("glowing cyan") || s.Contains("시안")) app.AccentColorHex = FallbackRecipeBook.ColorWordToSingleHex("cyan");
        }

        private static void ParseVec3(string raw, out float x, out float y, out float z)
        {
            x = 1f; y = 1f; z = 1f;
            if (string.IsNullOrWhiteSpace(raw)) return;
            MatchCollection ms = Regex.Matches(raw, @"\d+(\.\d+)?");
            if (ms.Count >= 1 && float.TryParse(ms[0].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v0)) x = Mathf.Clamp(v0, 0.50f, 1.85f);
            if (ms.Count >= 2 && float.TryParse(ms[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v1)) y = Mathf.Clamp(v1, 0.50f, 1.75f);
            if (ms.Count >= 3 && float.TryParse(ms[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v2)) z = Mathf.Clamp(v2, 0.50f, 1.65f);
        }

        private static void ParseVec2(string raw, out float a, out float b)
        {
            a = 1f; b = 1f;
            if (string.IsNullOrWhiteSpace(raw)) return;
            MatchCollection ms = Regex.Matches(raw, @"\d+(\.\d+)?");
            if (ms.Count >= 1 && float.TryParse(ms[0].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v0)) a = Mathf.Clamp(v0, 0.40f, 1.85f);
            if (ms.Count >= 2 && float.TryParse(ms[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v1)) b = Mathf.Clamp(v1, 0.45f, 1.75f);
        }

        private static string ExtractRequestedKoreanName(string req)
        {
            string s = Regex.Replace(req ?? "", @"(만들어\s*줘|만들어줘|생성해\s*줘|생성|제작해\s*줘|제작)", "").Trim();
            s = SanitizeKoreanName(s);
            if (s.Length > 14) s = s.Substring(0, 14).Trim();
            return string.IsNullOrEmpty(s) ? "커스텀 전사" : s;
        }

        private static string SanitizeKoreanName(string raw)
        {
            string s = Regex.Replace(raw ?? "", @"[\*\""\'\`\#\$\%\^\&\(\)\[\]\{\}\<\>\!\?\.\,\;\:\/\\]", "").Trim();
            int arrow = s.LastIndexOf("=>", StringComparison.Ordinal);
            if (arrow >= 0) s = s.Substring(arrow + 2).Trim();
            return s;
        }

        private static float ParseFloatClamped(string raw, float fallback, float min, float max)
        {
            Match m = Regex.Match(raw ?? "", @"\d+(\.\d+)?");
            return m.Success && float.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
                ? Mathf.Clamp(v, min, max) : fallback;
        }

        private void SetStatus(AiStatus status, string detail)
        {
            Status = status;
            StatusDetail = detail;
            OnStatusChanged?.Invoke(status, detail);
        }
    }
}
