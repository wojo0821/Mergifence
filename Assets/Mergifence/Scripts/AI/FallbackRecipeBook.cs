using System;
using System.Collections.Generic;
using Mergifence.Data;
using UnityEngine;

namespace Mergifence.AI
{
    public struct AiDraftResult
    {
        public string Name;
        public string Description;
        public GradeType SuggestedGrade; // AI가 현실적 강함으로 판정한 등급 (F~SS)
        public StatWeights Weights;
        public CreatureAppearance Appearance;
        public bool FromAi;
        public float ElapsedSeconds;
    }

    /// <summary>
    /// 자연스러운 인피니티 크래프트 기본 상식 레시피 북 + 성향 코드(T/D/A/S/P/B) 변환기 + 폴백 빌더.
    /// 모든 등급은 '현실적으로 얼마나 강한지' 기준으로 책정됩니다.
    /// </summary>
    public static class FallbackRecipeBook
    {
        // 기본 상식 조합 (무조건 자연스럽고 현실적인 등급이 나와야 하는 핵심 레시피)
        private static readonly Dictionary<string, (string name, GradeType grade, char arch)> CanonicalItemRecipes = BuildCanonicalRecipes();

        private static Dictionary<string, (string name, GradeType grade, char arch)> BuildCanonicalRecipes()
        {
            var d = new Dictionary<string, (string, GradeType, char)>(StringComparer.OrdinalIgnoreCase);
            void Add(string a, string b, string name, GradeType grade, char arch) => d[MakePairKey(a, b)] = (name, grade, arch);

            // F등급: 일상·약한 자연 현상
            Add("물", "불", "증기", GradeType.F, 'S');
            Add("물", "흙", "진흙", GradeType.F, 'T');
            Add("불", "공기", "연기", GradeType.F, 'S');
            Add("흙", "공기", "먼지", GradeType.F, 'S');
            Add("물", "공기", "비", GradeType.F, 'P');
            Add("비", "흙", "식물", GradeType.F, 'T');
            Add("물", "식물", "나무", GradeType.F, 'T');
            Add("식물", "흙", "나무", GradeType.F, 'T');
            Add("증기", "공기", "구름", GradeType.F, 'S');
            Add("나무", "불", "숯", GradeType.F, 'A');
            Add("불", "식물", "재", GradeType.F, 'S');
            Add("물", "물", "호수", GradeType.F, 'T');
            Add("흙", "흙", "바위", GradeType.F, 'D');
            Add("공기", "공기", "바람", GradeType.F, 'S');
            Add("진흙", "불", "벽돌", GradeType.F, 'D');

            // E등급: 초급 무기/위협
            Add("불", "불", "화염", GradeType.E, 'A');
            Add("바람", "물", "파도", GradeType.E, 'T');
            Add("비", "바람", "얼음", GradeType.E, 'D');
            Add("바위", "나무", "돌도끼", GradeType.E, 'A');
            Add("바위", "불", "철", GradeType.E, 'D');
            Add("철", "나무", "창", GradeType.E, 'P');
            Add("용암", "나무", "불", GradeType.E, 'A'); // 높은 적용력 불 재합성!

            // D등급: 강한 무기/위험한 자연
            Add("불", "흙", "용암", GradeType.D, 'A');
            Add("철", "불", "강철", GradeType.D, 'D');
            Add("철", "숯", "강철", GradeType.D, 'D');
            Add("바람", "구름", "폭풍", GradeType.D, 'S');
            Add("얼음", "바람", "눈보라", GradeType.D, 'P');
            Add("숯", "불", "화약", GradeType.D, 'A');
            Add("강철", "나무", "검", GradeType.D, 'A');
            Add("용암", "공기", "화산", GradeType.D, 'A');

            // C등급: 중화기·번개·특수 소재
            Add("구름", "불", "번개", GradeType.C, 'S');
            Add("폭풍", "불", "번개", GradeType.C, 'S');
            Add("용암", "물", "흑요석", GradeType.C, 'D');
            Add("강철", "화약", "대포", GradeType.C, 'A');
            Add("강철", "불", "화염검", GradeType.C, 'A');
            Add("검", "번개", "뇌전검", GradeType.C, 'S');

            // B등급: 재앙급/전설
            Add("번개", "화염", "플라즈마", GradeType.B, 'A');
            Add("화약", "화산", "핵폭탄", GradeType.B, 'A');
            Add("용암", "번개", "플라즈마", GradeType.B, 'A');

            // A~SS등급: 행성·우주급
            Add("화염", "플라즈마", "태양", GradeType.A, 'A');
            Add("태양", "태양", "초신성", GradeType.A, 'A');
            Add("초신성", "태양", "블랙홀", GradeType.S, 'A');
            Add("블랙홀", "블랙홀", "빅뱅", GradeType.SS, 'A');

            return d;
        }

        private static readonly string[] ProceduralItemSuffixes = { "파편", "결정", "핵", "광석", "정수", "결합물" };
        private static readonly string[] WeaponSuffixes = { "검", "대검", "창", "도끼", "워해머", "지팡이", "화포" };
        private static readonly string[] ArmorSuffixes = { "갑옷", "판금갑", "방패갑", "로브", "갑주" };
        private static readonly string[] CreatureTitles = { "전사", "기사", "골렘", "정령", "야수", "수호자", "군주" };

        public static string MakePairKey(string a, string b)
        {
            string na = (a ?? "").Trim();
            string nb = (b ?? "").Trim();
            return string.CompareOrdinal(na, nb) <= 0 ? $"{na}||{nb}" : $"{nb}||{na}";
        }

        public static int ComputeStableHash(string text)
        {
            unchecked
            {
                int hash = 23;
                if (!string.IsNullOrEmpty(text))
                    for (int i = 0; i < text.Length; i++) hash = hash * 31 + text[i];
                return hash;
            }
        }

        public static StatWeights ArchetypeToWeights(char code)
        {
            return char.ToUpperInvariant(code) switch
            {
                'T' => new StatWeights(10, 7, 4, 3, 5), // 체력(탱커)
                'D' => new StatWeights(8, 10, 4, 3, 5), // 방어(중갑)
                'A' => new StatWeights(5, 4, 10, 6, 7), // 공격(화력)
                'S' => new StatWeights(4, 3, 6, 10, 8), // 공속(속공)
                'P' => new StatWeights(5, 4, 7, 7, 10), // 명중(정밀)
                _ => new StatWeights(6, 6, 6, 6, 6)     // 균형
            };
        }

        public static GradeType ParseGradeToken(string raw, GradeType fallback)
        {
            string s = (raw ?? "").Trim().ToUpperInvariant();
            if (s.StartsWith("SS")) return GradeType.SS;
            if (s.StartsWith("S")) return GradeType.S;
            if (s.StartsWith("A")) return GradeType.A;
            if (s.StartsWith("B")) return GradeType.B;
            if (s.StartsWith("C")) return GradeType.C;
            if (s.StartsWith("D")) return GradeType.D;
            if (s.StartsWith("E")) return GradeType.E;
            if (s.StartsWith("F")) return GradeType.F;
            return fallback;
        }

        public static string ColorWordToSingleHex(string word, string fallback = "#4f8df5")
        {
            string s = (word ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(s)) return fallback;
            if (s.StartsWith("#") && s.Length >= 7) return s.Substring(0, 7);
            if (s.Contains("crimson") || s.Contains("darkred") || s.Contains("진빨강")) return "#9e1922";
            if (s.Contains("red") || s.Contains("빨강") || s.Contains("적색")) return "#d92629";
            if (s.Contains("orange") || s.Contains("주황")) return "#eb6b26";
            if (s.Contains("gold") || s.Contains("금색") || s.Contains("황금")) return "#f0c238";
            if (s.Contains("yellow") || s.Contains("노랑") || s.Contains("노란")) return "#fae028";
            if (s.Contains("lime") || s.Contains("연두")) return "#7ae038";
            if (s.Contains("green") || s.Contains("초록") || s.Contains("녹색")) return "#35b860";
            if (s.Contains("teal") || s.Contains("청록")) return "#1e9e96";
            if (s.Contains("cyan") || s.Contains("sky") || s.Contains("하늘") || s.Contains("시안")) return "#42e3ff";
            if (s.Contains("navy") || s.Contains("남색")) return "#22345e";
            if (s.Contains("blue") || s.Contains("파랑") || s.Contains("청색")) return "#3078eb";
            if (s.Contains("purple") || s.Contains("violet") || s.Contains("보라")) return "#7d45a8";
            if (s.Contains("pink") || s.Contains("분홍") || s.Contains("핑크")) return "#f071b0";
            if (s.Contains("brown") || s.Contains("갈색")) return "#754624";
            if (s.Contains("peach") || s.Contains("beige") || s.Contains("tan") || s.Contains("살구") || s.Contains("피부")) return "#f0c29e";
            if (s.Contains("white") || s.Contains("흰") || s.Contains("하양")) return "#f4f7fb";
            if (s.Contains("silver") || s.Contains("은색")) return "#b8c2d1";
            if (s.Contains("black") || s.Contains("검정") || s.Contains("흑")) return "#1a1d26";
            if (s.Contains("dark") || s.Contains("어두")) return "#2b3142";
            if (s.Contains("gray") || s.Contains("grey") || s.Contains("회색")) return "#768296";
            return fallback;
        }

        public static string ColorWordToHex(string word, out string secondaryHex)
        {
            string s = (word ?? "").Trim().ToLowerInvariant();
            if (s.StartsWith("#") && s.Length >= 7) { secondaryHex = "#2a3444"; return s.Substring(0, 7); }
            switch (s)
            {
                case "red":    secondaryHex = "#4f1820"; return "#d92629";
                case "orange": secondaryHex = "#542614"; return "#eb6b26";
                case "gold":   secondaryHex = "#5c4416"; return "#f0c238";
                case "yellow": secondaryHex = "#754624"; return "#fae028";
                case "green":  secondaryHex = "#1c4d2e"; return "#35b860";
                case "cyan":   secondaryHex = "#174a5c"; return "#42e3ff";
                case "navy":   secondaryHex = "#15203b"; return "#22345e";
                case "blue":   secondaryHex = "#1a3566"; return "#3078eb";
                case "purple": secondaryHex = "#2c184d"; return "#7d45a8";
                case "pink":   secondaryHex = "#5c2042"; return "#f071b0";
                case "brown":  secondaryHex = "#3d2412"; return "#754624";
                case "peach":  secondaryHex = "#8c5b3e"; return "#f0c29e";
                case "silver": secondaryHex = "#4b5463"; return "#b8c2d1";
                case "white":  secondaryHex = "#8c99ad"; return "#f4f7fb";
                case "black":  secondaryHex = "#0e1017"; return "#1a1d26";
                case "dark":   secondaryHex = "#151822"; return "#2b3142";
                default:       secondaryHex = "#343d4d"; return ColorWordToSingleHex(s, "#768296");
            }
        }

        public static bool TryGetCanonicalItem(ItemData a, ItemData b, out AiDraftResult result)
        {
            result = default;
            string key = MakePairKey(a.Name, b.Name);
            if (!CanonicalItemRecipes.TryGetValue(key, out var found)) return false;

            StatWeights w = ArchetypeToWeights(found.arch);
            result = new AiDraftResult
            {
                Name = found.name,
                Description = $"{a.Name} + {b.Name} 합성 결과",
                SuggestedGrade = found.grade,
                Weights = w,
                FromAi = false,
                ElapsedSeconds = 0.01f
            };
            return true;
        }

        public static AiDraftResult GetFallbackItem(ItemData a, ItemData b)
        {
            if (TryGetCanonicalItem(a, b, out var canon)) return canon;

            int h = Math.Abs(ComputeStableHash(MakePairKey(a.Name, b.Name)));
            string prefix = a.Name.Length >= 2 ? a.Name.Substring(0, 2) : a.Name;
            string suffix = ProceduralItemSuffixes[h % ProceduralItemSuffixes.Length];
            char[] archs = { 'T', 'D', 'A', 'S', 'P', 'B' };
            GradeType grade = GradeHelper.Clamp(Mathf.Max((int)a.Grade, (int)b.Grade));

            return new AiDraftResult
            {
                Name = $"{prefix} {suffix}",
                Description = $"{a.Name} + {b.Name} 조합",
                SuggestedGrade = grade,
                Weights = ArchetypeToWeights(archs[h % archs.Length]),
                FromAi = false
            };
        }

        public static AiDraftResult GetFallbackWeaponize(ItemData source)
        {
            int h = Math.Abs(ComputeStableHash("WEP||" + source.Name));
            string suffix = WeaponSuffixes[h % WeaponSuffixes.Length];
            // 무기화 시 현실적으로 전투용이 되므로 F등급 일상 소재라도 최소 E등급 정도는 부여
            GradeType grade = source.Grade == GradeType.F ? GradeType.E : source.Grade;
            return new AiDraftResult
            {
                Name = $"{source.Name} {suffix}",
                Description = $"{source.Name}을(를) 무기화한 공격 재료",
                SuggestedGrade = grade,
                Weights = ArchetypeToWeights('A'),
                FromAi = false
            };
        }

        public static AiDraftResult GetFallbackArmorize(ItemData source)
        {
            int h = Math.Abs(ComputeStableHash("ARM||" + source.Name));
            string suffix = ArmorSuffixes[h % ArmorSuffixes.Length];
            GradeType grade = source.Grade == GradeType.F ? GradeType.E : source.Grade;
            return new AiDraftResult
            {
                Name = $"{source.Name} {suffix}",
                Description = $"{source.Name}을(를) 갑옷화한 방어 재료",
                SuggestedGrade = grade,
                Weights = ArchetypeToWeights('D'),
                FromAi = false
            };
        }

        public static AiDraftResult GetFallbackCreatureFromIngredients(ItemData[] ingredients)
        {
            string combined = "";
            ItemData dominant = null;
            ItemData weaponItem = null;
            ItemData armorItem = null;
            float intensitySum = 0f;
            int maxGradeIdx = 0;
            int count = 0;

            for (int i = 0; i < ingredients.Length; i++)
            {
                var it = ingredients[i];
                if (it == null) continue;
                count++;
                combined += it.Name + "_";
                intensitySum += it.ExpressionRatio;
                if ((int)it.Grade > maxGradeIdx) maxGradeIdx = (int)it.Grade;
                if (dominant == null || it.ApplyPowerLevel > dominant.ApplyPowerLevel) dominant = it;
                if (it.Role == ItemRole.Weapon && weaponItem == null) weaponItem = it;
                if (it.Role == ItemRole.Armor && armorItem == null) armorItem = it;
            }

            float avgIntensity = count > 0 ? intensitySum / count : 0.18f;
            int h = Math.Abs(ComputeStableHash("FORGE3||" + combined));
            string domName = dominant != null ? dominant.Name : "원시";
            bool weak = avgIntensity < 0.28f;

            GradeType grade = weak ? GradeType.F : GradeHelper.Clamp(maxGradeIdx);
            string name = weak ? $"미숙한 {domName} 인형" : $"{domName} {CreatureTitles[h % CreatureTitles.Length]}";

            string[] colors = { "orange", "blue", "green", "purple", "gold", "cyan", "red", "gray" };
            string pHex = ColorWordToHex(colors[h % colors.Length], out string sHex);
            var app = new CreatureAppearance
            {
                Body = weak ? BodyPreset.Human : (BodyPreset)(h % 8),
                Head = weak ? HeadPreset.Round : (HeadPreset)((h / 3) % 6),
                Scale = weak ? 0.90f : Mathf.Lerp(0.88f, 1.45f, Mathf.Clamp01(avgIntensity)),
                Width = 1.0f,
                Outfit = armorItem != null ? OutfitPreset.Plate : (weak ? OutfitPreset.None : (OutfitPreset)(1 + (h % 7))),
                Weapon = weaponItem != null ? WeaponPreset.Sword : (weak ? WeaponPreset.Fists : (WeaponPreset)(1 + (h % 11))),
                Offhand = armorItem != null && !weak ? OffhandPreset.Shield : OffhandPreset.None,
                Headgear = weak ? HeadgearPreset.None : (HeadgearPreset)(1 + (h % 9)),
                Back = avgIntensity >= 0.55f ? (BackPreset)(1 + (h % 6)) : BackPreset.None,
                Aura = avgIntensity >= 0.50f ? (AuraPreset)(1 + (h % 5)) : AuraPreset.None,
                ApplyIntensity = avgIntensity,
                PrimaryColorHex = pHex,
                SecondaryColorHex = sHex,
                AccentColorHex = ""
            }.Sanitized(1f, avgIntensity);

            return new AiDraftResult
            {
                Name = name,
                Description = $"적용력 {Mathf.RoundToInt(avgIntensity * 100f)}% · {app.ToKoreanTagSummary()}",
                SuggestedGrade = grade,
                Weights = ArchetypeToWeights(weaponItem != null ? 'A' : armorItem != null ? 'D' : 'B'),
                Appearance = app,
                FromAi = false
            };
        }
    }
}
