using System;
using UnityEngine;

namespace Mergifence.Data
{
    public enum BodyPreset
    {
        Human,   // 균형 인간형 (TABS 기본)
        Brute,   // 거대/어깨 넓은 근육·거인·타이탄
        Slim,    // 날렵한 암살/요정/닌자
        Beast,   // 4족 맹수/드래곤 야수
        Float,   // 공중 부유 정령/마법체
        Mech,    // 각진 중장갑 기계/로봇
        Serpent, // 길고 유려한 용/사신형
        Titan,   // 초대형 콜로서스
        Box      // 네모난 블록/카툰/스폰지 체형
    }

    public enum HeadPreset
    {
        Round,     // 기본 TABS 동글머리
        Jaw,       // 강인한 전사/타이탄 턱선
        Snout,     // 맹수/용 주둥이 + 귀
        VisorHelm, // SF/아이언맨/기계 바이저 헬멧
        Skull,     // 해골/언데드
        Crystal,   // 다면체 수정 머리
        Box,       // 네모 머리 (로봇/카툰)
        None       // 몸통 일체형 얼굴 (스폰지밥/슬라임 등 몸통에 바로 눈 부착!)
    }

    public enum OutfitPreset
    {
        None,
        Fur,     // 원시 모피/가죽
        Tunic,   // 전사 튜닉 + 벨트
        Robe,    // 마법사/수도사 로브
        Samurai, // 사무라이 갑주(소데/도)
        Plate,   // 기사 판금 중갑 + 견갑
        Cyber,   // 네온 발광 사이버/파워 슈트
        Royal,   // 제왕 황금 장식 + 흉갑
        Suit     // 셔츠 + 바지/반바지 일상·정장 복장
    }

    public enum AccessoryPreset
    {
        None,
        Gauntlet,   // 황금 파워 건틀릿 (보석 장식)
        Tie,        // 넥타이
        ArcReactor, // 가슴 발광 아크 리액터 코어
        Pauldrons,  // 중장갑 어깨 견갑
        Belt,       // 전사/챔피언 벨트
        Glasses,    // 안경/선글라스
        Scarf       // 스카프/머플러
    }

    public enum WeaponPreset
    {
        Fists,
        Club,
        Sword,
        Katana,
        Greatsword,
        Axe,
        Hammer,
        Spear,
        Staff,
        Bow,
        Gun,
        Plasma,
        DoubleBlade, // 양날 대검 (타노스/다스몰 스타일)
        Spatula      // 요리 뒤집개 (스폰지밥/TABS 유머 무기)
    }

    public enum OffhandPreset
    {
        None,
        Shield,   // 카이트/타워 실드
        Buckler,  // 원형 소형 방패
        Dual,     // 쌍수 무기
        Orb,      // 공중 부유 마법 보주
        Gauntlet  // 왼손 황금 파워 건틀릿
    }

    public enum HeadgearPreset
    {
        None,
        Horns,
        Antlers,
        Crown,
        KnightHelm,
        SamuraiHelm,
        RomanCrest,
        Bicorne,
        Halo,
        CyberVisor,
        Cap,       // 야구모자/챙모자
        WizardHat, // 마법사 고깔모자
        SpikyHair  // 뾰족 헤어스타일
    }

    public enum BackPreset
    {
        None,
        Cape,
        WingsAngel,
        WingsDemon,
        Spikes,
        Jetpack,
        Banners, // 사시모노 깃발
        Shell    // 등껍질 / 백팩
    }

    public enum AuraPreset
    {
        None,
        Fire,
        Ice,
        Lightning,
        Void,
        Holy
    }

    /// <summary>
    /// Blender TABS 저폴리곤 모듈형 캐릭터와 로컬 AI(Qwen 3.5 2B)를 위한 초세밀 커스터마이징 외형 데이터.
    /// 키, 이동속도, 부위별 크기(머리/몸통 가로·세로·두께/팔 굵기·길이/다리 굵기·길이),
    /// 부위별 색상(피부/주색/보조색/포인트색), 의상, 장신구, 투구, 등장식, 무기, 보조장비, 오라를 모두 제어합니다.
    /// </summary>
    [Serializable]
    public struct CreatureAppearance
    {
        public BodyPreset Body;
        public HeadPreset Head;

        // 전체 키(스케일) & 이동속도
        public float Scale;            // 전체 키 배율 (0.55 ~ 2.10, 기본 1.0)
        public float Width;            // 레거시 호환 너비 배율 (0.70 ~ 1.60)
        public float CustomMoveSpeed;  // AI 직접 지정 이동속도 (0이면 체형 기반 자동, 지정 시 2.5 ~ 9.5)
        public float MoveSpeed;        // 최종 전투 이동속도 (2.5 ~ 9.5)

        // 부위별 세밀 크기 조절 (0이면 기본값 1.0 자동 적용)
        public float HeadScale;        // 머리 크기 (0.55 ~ 1.95)
        public float TorsoWidth;       // 몸통 너비 (0.55 ~ 1.85)
        public float TorsoHeight;      // 몸통 길이 (0.55 ~ 1.75)
        public float TorsoDepth;       // 몸통 두께 (0.55 ~ 1.65)
        public float ArmThickness;     // 팔 굵기 (0.40 ~ 1.90)
        public float ArmLength;        // 팔 길이 (0.55 ~ 1.70)
        public float LegThickness;     // 다리 굵기 (0.40 ~ 1.90)
        public float LegLength;        // 다리 길이 (0.50 ~ 1.70)

        // 의상 / 장신구 / 장비 / 오라
        public OutfitPreset Outfit;
        public AccessoryPreset Accessory;
        public WeaponPreset Weapon;
        public OffhandPreset Offhand;
        public HeadgearPreset Headgear;
        public BackPreset Back;
        public AuraPreset Aura;

        // 적용력 & 부위별 색상
        public float ApplyIntensity;   // 0.15 ~ 1.15
        public bool CustomColors;      // AI 커스텀 지정 시 원본 색상을 회색으로 희석하지 않고 선명하게 유지!
        public string SkinColorHex;    // 피부/얼굴/맨팔 색상
        public string PrimaryColorHex; // 주 의상/갑옷/몸통 색상
        public string SecondaryColorHex; // 하의/다리/부츠/보조 색상
        public string AccentColorHex;  // 넥타이/장신구/바이저/발광 포인트 색상

        public bool IsRanged =>
            Weapon == WeaponPreset.Staff ||
            Weapon == WeaponPreset.Bow ||
            Weapon == WeaponPreset.Gun ||
            Weapon == WeaponPreset.Plasma;

        public Color GetSkinColor(Color fallback)
        {
            if (!string.IsNullOrEmpty(SkinColorHex) && ColorUtility.TryParseHtmlString(SkinColorHex, out Color c))
                return c;
            return GetPrimaryColor(fallback);
        }

        public Color GetPrimaryColor(Color fallback) => ParseHexOr(PrimaryColorHex, fallback);

        public Color GetSecondaryColor(Color fallback)
        {
            if (!string.IsNullOrEmpty(SecondaryColorHex) && ColorUtility.TryParseHtmlString(SecondaryColorHex, out Color c))
                return c;
            Color p = GetPrimaryColor(fallback);
            return Color.Lerp(p, new Color(0.22f, 0.25f, 0.30f), 0.45f);
        }

        public Color GetAccentColor(Color fallback)
        {
            if (!string.IsNullOrEmpty(AccentColorHex) && ColorUtility.TryParseHtmlString(AccentColorHex, out Color c))
                return c;
            Color p = GetPrimaryColor(fallback);
            Color.RGBToHSV(p, out float h, out float s, out float v);
            return Color.HSVToRGB((h + 0.10f) % 1f, Mathf.Clamp01(s * 0.9f), Mathf.Clamp01(v + 0.28f));
        }

        private static Color ParseHexOr(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c)) return c;
            return fallback;
        }

        private static float ClampOrDefault(float value, float def, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0.05f) return def;
            return Mathf.Clamp(value, min, max);
        }

        public CreatureAppearance Sanitized(float attackSpeed = 1f, float applyIntensity = -1f)
        {
            var c = this;
            c.Scale = ClampOrDefault(c.Scale, 1.0f, 0.55f, 2.10f);
            c.Width = ClampOrDefault(c.Width, 1.0f, 0.70f, 1.60f);

            c.HeadScale = ClampOrDefault(c.HeadScale, 1.0f, 0.55f, 1.95f);
            c.TorsoWidth = ClampOrDefault(c.TorsoWidth, c.Width, 0.55f, 1.85f);
            c.TorsoHeight = ClampOrDefault(c.TorsoHeight, 1.0f, 0.55f, 1.75f);
            c.TorsoDepth = ClampOrDefault(c.TorsoDepth, 1.0f, 0.55f, 1.65f);
            c.ArmThickness = ClampOrDefault(c.ArmThickness, 1.0f, 0.40f, 1.90f);
            c.ArmLength = ClampOrDefault(c.ArmLength, 1.0f, 0.55f, 1.70f);
            c.LegThickness = ClampOrDefault(c.LegThickness, 1.0f, 0.40f, 1.90f);
            c.LegLength = ClampOrDefault(c.LegLength, 1.0f, 0.50f, 1.70f);

            if (applyIntensity >= 0f) c.ApplyIntensity = Mathf.Clamp(applyIntensity, 0.15f, 1.15f);
            else if (c.ApplyIntensity <= 0.01f) c.ApplyIntensity = 0.80f;

            // 적용력이 매우 낮을 때(Lv.1 원소 단독 등)는 과한 오라만 약화 (커스텀 외형/비율은 유지)
            if (!c.CustomColors && c.ApplyIntensity < 0.30f)
            {
                c.Aura = AuraPreset.None;
                c.Scale = Mathf.Lerp(0.95f, c.Scale, 0.5f);
            }

            if (c.CustomMoveSpeed > 0.1f && !float.IsNaN(c.CustomMoveSpeed))
            {
                c.MoveSpeed = Mathf.Clamp(c.CustomMoveSpeed, 2.5f, 9.5f);
            }
            else
            {
                float baseMove = c.Body switch
                {
                    BodyPreset.Slim => 6.0f,
                    BodyPreset.Beast => 6.2f,
                    BodyPreset.Float => 5.4f,
                    BodyPreset.Serpent => 5.6f,
                    BodyPreset.Box => 5.2f,
                    BodyPreset.Brute => 3.8f,
                    BodyPreset.Titan => 3.4f,
                    BodyPreset.Mech => 4.4f,
                    _ => 4.9f
                };
                c.MoveSpeed = Mathf.Clamp(baseMove * (0.76f + attackSpeed * 0.34f), 2.8f, 9.0f);
            }

            if (string.IsNullOrEmpty(c.PrimaryColorHex)) c.PrimaryColorHex = "#4f8df5";
            if (string.IsNullOrEmpty(c.SkinColorHex)) c.SkinColorHex = c.PrimaryColorHex;
            if (string.IsNullOrEmpty(c.SecondaryColorHex)) c.SecondaryColorHex = "#2d3b54";
            if (string.IsNullOrEmpty(c.AccentColorHex)) c.AccentColorHex = "#ffd166";
            return c;
        }

        public string ToKoreanTagSummary()
        {
            string bodyKr = Body switch
            {
                BodyPreset.Brute => "거인",
                BodyPreset.Slim => "민첩",
                BodyPreset.Box => "네모형",
                BodyPreset.Beast => "야수",
                BodyPreset.Float => "부유",
                BodyPreset.Mech => "기계",
                BodyPreset.Serpent => "용신",
                BodyPreset.Titan => "타이탄",
                _ => "인간형"
            };
            string outfitKr = Outfit switch
            {
                OutfitPreset.Fur => "모피",
                OutfitPreset.Tunic => "튜닉",
                OutfitPreset.Suit => "정장/셔츠",
                OutfitPreset.Robe => "로브",
                OutfitPreset.Samurai => "사무라이갑주",
                OutfitPreset.Plate => "판금중갑",
                OutfitPreset.Cyber => "사이버슈트",
                OutfitPreset.Royal => "제왕갑",
                _ => "기본복"
            };
            string accKr = Accessory switch
            {
                AccessoryPreset.Gauntlet => " · 건틀릿",
                AccessoryPreset.Tie => " · 넥타이",
                AccessoryPreset.ArcReactor => " · 아크리액터",
                AccessoryPreset.Pauldrons => " · 어깨갑주",
                AccessoryPreset.Belt => " · 벨트",
                AccessoryPreset.Glasses => " · 안경",
                AccessoryPreset.Scarf => " · 스카프",
                _ => ""
            };
            string weaponKr = Weapon switch
            {
                WeaponPreset.Club => "곤봉",
                WeaponPreset.Sword => "장검",
                WeaponPreset.Katana => "카타나",
                WeaponPreset.Greatsword => "대검",
                WeaponPreset.DoubleBlade => "양날검",
                WeaponPreset.Axe => "전투도끼",
                WeaponPreset.Hammer => "워해머",
                WeaponPreset.Spear => "장창",
                WeaponPreset.Staff => "마법지팡이",
                WeaponPreset.Bow => "장궁",
                WeaponPreset.Gun => "화기",
                WeaponPreset.Plasma => "플라즈마포",
                WeaponPreset.Spatula => "뒤집개",
                _ => "격투"
            };
            string auraKr = Aura == AuraPreset.None ? "" : $" · {Aura}오라";
            return $"{bodyKr}(키{Scale:0.00}x/속도{MoveSpeed:0.0}) · {outfitKr}{accKr} · {weaponKr}{auraKr}";
        }

        public static BodyPreset ParseBody(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("box") || s.Contains("square") || s.Contains("cube") || s.Contains("sponge") || s.Contains("네모") || s.Contains("사각")) return BodyPreset.Box;
            if (s.Contains("titan") || s.Contains("타이탄")) return BodyPreset.Titan;
            if (s.Contains("brute") || s.Contains("giant") || s.Contains("golem") || s.Contains("muscle") || s.Contains("거인") || s.Contains("근육")) return BodyPreset.Brute;
            if (s.Contains("slim") || s.Contains("ninja") || s.Contains("thin") || s.Contains("민첩")) return BodyPreset.Slim;
            if (s.Contains("beast") || s.Contains("wolf") || s.Contains("야수")) return BodyPreset.Beast;
            if (s.Contains("serpent") || s.Contains("dragon") || s.Contains("용")) return BodyPreset.Serpent;
            if (s.Contains("float") || s.Contains("spirit") || s.Contains("정령")) return BodyPreset.Float;
            if (s.Contains("mech") || s.Contains("robot") || s.Contains("기계")) return BodyPreset.Mech;
            return BodyPreset.Human;
        }

        public static HeadPreset ParseHead(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s == "none" || s.Contains("integrated") || s.Contains("없음") || s.Contains("일체")) return HeadPreset.None;
            if (s.Contains("box") || s.Contains("square") || s.Contains("cube") || s.Contains("네모") || s.Contains("사각")) return HeadPreset.Box;
            if (s.Contains("snout") || s.Contains("beast") || s.Contains("dragon")) return HeadPreset.Snout;
            if (s.Contains("visor") || s.Contains("mech") || s.Contains("cyber") || s.Contains("iron") || s.Contains("helmet") || s.Contains("헬멧")) return HeadPreset.VisorHelm;
            if (s.Contains("skull") || s.Contains("bone") || s.Contains("해골")) return HeadPreset.Skull;
            if (s.Contains("crystal") || s.Contains("gem") || s.Contains("수정")) return HeadPreset.Crystal;
            if (s.Contains("jaw") || s.Contains("chin") || s.Contains("titan") || s.Contains("knight") || s.Contains("각진")) return HeadPreset.Jaw;
            return HeadPreset.Round;
        }

        public static OutfitPreset ParseOutfit(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("suit") || s.Contains("shirt") || s.Contains("shorts") || s.Contains("pants") || s.Contains("정장") || s.Contains("셔츠")) return OutfitPreset.Suit;
            if (s.Contains("samurai") || s.Contains("사무라이")) return OutfitPreset.Samurai;
            if (s.Contains("cyber") || s.Contains("sci") || s.Contains("iron") || s.Contains("mech") || s.Contains("사이버")) return OutfitPreset.Cyber;
            if (s.Contains("royal") || s.Contains("king") || s.Contains("emperor") || s.Contains("warlord") || s.Contains("제왕")) return OutfitPreset.Royal;
            if (s.Contains("plate") || s.Contains("armor") || s.Contains("중갑") || s.Contains("갑옷")) return OutfitPreset.Plate;
            if (s.Contains("robe") || s.Contains("mage") || s.Contains("로브")) return OutfitPreset.Robe;
            if (s.Contains("fur") || s.Contains("pelt") || s.Contains("모피")) return OutfitPreset.Fur;
            if (s.Contains("tunic") || s.Contains("튜닉")) return OutfitPreset.Tunic;
            return OutfitPreset.None;
        }

        public static AccessoryPreset ParseAccessory(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("gauntlet") || s.Contains("glove") || s.Contains("infinity") || s.Contains("건틀릿")) return AccessoryPreset.Gauntlet;
            if (s.Contains("tie") || s.Contains("necktie") || s.Contains("넥타이")) return AccessoryPreset.Tie;
            if (s.Contains("arc") || s.Contains("reactor") || s.Contains("core") || s.Contains("리액터")) return AccessoryPreset.ArcReactor;
            if (s.Contains("pauldron") || s.Contains("shoulder") || s.Contains("견갑") || s.Contains("어깨")) return AccessoryPreset.Pauldrons;
            if (s.Contains("belt") || s.Contains("벨트")) return AccessoryPreset.Belt;
            if (s.Contains("glass") || s.Contains("shade") || s.Contains("goggle") || s.Contains("안경")) return AccessoryPreset.Glasses;
            if (s.Contains("scarf") || s.Contains("muffler") || s.Contains("스카프")) return AccessoryPreset.Scarf;
            return AccessoryPreset.None;
        }

        public static WeaponPreset ParseWeapon(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("double") || s.Contains("twin") || s.Contains("양날")) return WeaponPreset.DoubleBlade;
            if (s.Contains("spatula") || s.Contains("fry") || s.Contains("뒤집개")) return WeaponPreset.Spatula;
            if (s.Contains("katana") || s.Contains("카타나")) return WeaponPreset.Katana;
            if (s.Contains("great") || s.Contains("대검")) return WeaponPreset.Greatsword;
            if (s.Contains("sword") || s.Contains("blade") || s.Contains("검")) return WeaponPreset.Sword;
            if (s.Contains("axe") || s.Contains("도끼")) return WeaponPreset.Axe;
            if (s.Contains("hammer") || s.Contains("망치")) return WeaponPreset.Hammer;
            if (s.Contains("club") || s.Contains("곤봉")) return WeaponPreset.Club;
            if (s.Contains("spear") || s.Contains("lance") || s.Contains("창")) return WeaponPreset.Spear;
            if (s.Contains("staff") || s.Contains("wand") || s.Contains("지팡이")) return WeaponPreset.Staff;
            if (s.Contains("bow") || s.Contains("활")) return WeaponPreset.Bow;
            if (s.Contains("plasma") || s.Contains("laser") || s.Contains("repulsor") || s.Contains("beam") || s.Contains("플라즈마") || s.Contains("리펄서")) return WeaponPreset.Plasma;
            if (s.Contains("gun") || s.Contains("rifle") || s.Contains("총") || s.Contains("포")) return WeaponPreset.Gun;
            return WeaponPreset.Fists;
        }

        public static OffhandPreset ParseOffhand(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("gauntlet") || s.Contains("glove") || s.Contains("건틀릿")) return OffhandPreset.Gauntlet;
            if (s.Contains("shield") || s.Contains("방패")) return OffhandPreset.Shield;
            if (s.Contains("buckler")) return OffhandPreset.Buckler;
            if (s.Contains("dual") || s.Contains("쌍")) return OffhandPreset.Dual;
            if (s.Contains("orb") || s.Contains("보주")) return OffhandPreset.Orb;
            return OffhandPreset.None;
        }

        public static HeadgearPreset ParseHeadgear(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("samurai")) return HeadgearPreset.SamuraiHelm;
            if (s.Contains("roman")) return HeadgearPreset.RomanCrest;
            if (s.Contains("knight") || s.Contains("helm")) return HeadgearPreset.KnightHelm;
            if (s.Contains("bicorne") || s.Contains("napoleon")) return HeadgearPreset.Bicorne;
            if (s.Contains("antler")) return HeadgearPreset.Antlers;
            if (s.Contains("horn") || s.Contains("뿔")) return HeadgearPreset.Horns;
            if (s.Contains("crown") || s.Contains("왕관")) return HeadgearPreset.Crown;
            if (s.Contains("halo") || s.Contains("헤일로")) return HeadgearPreset.Halo;
            if (s.Contains("visor") || s.Contains("바이저")) return HeadgearPreset.CyberVisor;
            if (s.Contains("wizard") || s.Contains("witch") || s.Contains("마법사")) return HeadgearPreset.WizardHat;
            if (s.Contains("spiky") || s.Contains("hair") || s.Contains("헤어")) return HeadgearPreset.SpikyHair;
            if (s.Contains("cap") || s.Contains("hat") || s.Contains("모자")) return HeadgearPreset.Cap;
            return HeadgearPreset.None;
        }

        public static BackPreset ParseBack(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("angel") || s.Contains("천사")) return BackPreset.WingsAngel;
            if (s.Contains("demon") || s.Contains("wing") || s.Contains("날개")) return BackPreset.WingsDemon;
            if (s.Contains("cape") || s.Contains("cloak") || s.Contains("망토")) return BackPreset.Cape;
            if (s.Contains("spike") || s.Contains("가시")) return BackPreset.Spikes;
            if (s.Contains("jet") || s.Contains("thruster") || s.Contains("booster") || s.Contains("제트팩")) return BackPreset.Jetpack;
            if (s.Contains("banner") || s.Contains("flag") || s.Contains("깃발")) return BackPreset.Banners;
            if (s.Contains("shell") || s.Contains("pack") || s.Contains("등껍질")) return BackPreset.Shell;
            return BackPreset.None;
        }

        public static AuraPreset ParseAura(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("fire") || s.Contains("flame") || s.Contains("불")) return AuraPreset.Fire;
            if (s.Contains("ice") || s.Contains("frost") || s.Contains("얼음")) return AuraPreset.Ice;
            if (s.Contains("light") || s.Contains("bolt") || s.Contains("번개")) return AuraPreset.Lightning;
            if (s.Contains("void") || s.Contains("dark") || s.Contains("purple") || s.Contains("암흑")) return AuraPreset.Void;
            if (s.Contains("holy") || s.Contains("gold") || s.Contains("빛")) return AuraPreset.Holy;
            return AuraPreset.None;
        }
    }
}
