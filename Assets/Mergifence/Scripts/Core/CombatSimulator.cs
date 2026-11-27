using System;
using System.Collections.Generic;
using Mergifence.AI;
using Mergifence.Battle3D;
using Mergifence.Data;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

namespace Mergifence.Core
{
    public struct CombatSnapshot
    {
        public int BlueAlive;
        public int BlueTotal;
        public float BlueHpSum;
        public float BlueMaxHpSum;
        public int RedAlive;
        public int RedTotal;
        public float RedHpSum;
        public float RedMaxHpSum;
        public float ElapsedSeconds;
    }

    public struct CombatAttackEvent
    {
        public bool PlayerAttacked;
        public bool IsHit;
        public bool IsCrit;
        public int Damage;
        public Vector3 VictimHeadWorldPos;
        public string Message;
    }

    /// <summary>
    /// DOTS (Burst + NativeArray + Unity.Mathematics + Job System + TransformAccessArray) 기반
    /// 대규모 문명 군단전 TABS 전투 시뮬레이터!
    /// - 구석기(12기) → 청동기(18기) → 철기(24기) → 마케도니아(30기) → 로마 군단(38기) →
    ///   오스만(44기) → 나폴레옹 대육군(52기) → 2차대전 독일(58기) → 현대 미국(54기 정예) →
    ///   근미래 드론군단(64기) → 태양계 함대(72기) → 은하 제국(84기)까지 현실적인 대규모 편성!
    /// </summary>
    public class CombatSimulator : MonoBehaviour
    {
        private class ManagedUnitMeta
        {
            public bool IsPlayerTeam;
            public string Name;
            public CombatStats Stats;
            public float Hp;
            public TabsFighter3D Fighter;
            public bool IsDead => Hp <= 0f;
        }

        public bool IsRunning { get; private set; }
        public float SpeedMultiplier { get; private set; } = 1f;
        public EnemyData CurrentEnemy { get; private set; }

        private TabsBattlefield3D _battlefield;
        private readonly List<ManagedUnitMeta> _units = new List<ManagedUnitMeta>();
        private NativeArray<DotsUnitData> _dotsPrev;
        private NativeArray<DotsUnitData> _dotsNext;
        private TransformAccessArray _transformAccess;
        private bool _nativeAllocated;

        private int _blueTotal;
        private int _redTotal;
        private float _elapsed;

        public event Action<EnemyData, int, bool> OnCombatStarted;
        public event Action<CombatSnapshot> OnCombatTick;
        public event Action<CombatAttackEvent> OnAttackResolved;
        public event Action<bool> OnCombatFinished;

        public void SetBattlefield(TabsBattlefield3D battlefield) => _battlefield = battlefield;

        private void OnDestroy() => DisposeDotsBuffers();

        private void DisposeDotsBuffers()
        {
            if (_nativeAllocated)
            {
                if (_dotsPrev.IsCreated) _dotsPrev.Dispose();
                if (_dotsNext.IsCreated) _dotsNext.Dispose();
                if (_transformAccess.isCreated) _transformAccess.Dispose();
                _nativeAllocated = false;
            }
        }

        private readonly struct CivilizationStageSpec
        {
            public readonly string EraName, CivilizationName, Trait, Description;
            public readonly GradeType Grade;
            public readonly int SquadSize;
            public readonly int CommanderCount;
            public readonly float RangedRatio;
            public readonly float SoldierStatScale;
            public readonly float BossStatScale;
            public readonly int PlayerGoldBudget;
            public readonly string SoldierName, RangedName, BossName;
            public readonly CreatureAppearance SoldierApp, RangedApp, BossApp;

            public CivilizationStageSpec(
                string era, string civ, string trait, string desc, GradeType grade,
                int squadSize, int commanders, float rangedRatio, float soldierScale, float bossScale, int playerGold,
                string soldierName, string rangedName, string bossName,
                CreatureAppearance soldierApp, CreatureAppearance rangedApp, CreatureAppearance bossApp)
            {
                EraName = era; CivilizationName = civ; Trait = trait; Description = desc;
                Grade = grade; SquadSize = squadSize; CommanderCount = commanders;
                RangedRatio = rangedRatio; SoldierStatScale = soldierScale; BossStatScale = bossScale;
                PlayerGoldBudget = playerGold;
                SoldierName = soldierName; RangedName = rangedName; BossName = bossName;
                SoldierApp = soldierApp; RangedApp = rangedApp; BossApp = bossApp;
            }
        }

        // 문명 단계별 현실적 규모 & 밸런스 테이블 (구석기 12기 -> 은하 제국 84기!)
        private static readonly CivilizationStageSpec[] CivilizationStages =
        {
            new CivilizationStageSpec(
                "구석기 문명", "호모 사피엔스", "원시 수렵 무리", "돌곤봉과 투창을 들고 몰려오는 원시 수렵 부족", GradeType.F,
                squadSize: 12, commanders: 1, rangedRatio: 0.30f, soldierScale: 0.42f, bossScale: 0.95f, playerGold: 1200,
                "원시 사냥꾼", "돌창 투척수", "부족 족장",
                MakeApp(BodyPreset.Human, HeadPreset.Round, 0.90f, OutfitPreset.Fur, WeaponPreset.Club, OffhandPreset.None, HeadgearPreset.None, BackPreset.None, AuraPreset.None, "#c78d62", "#6e4b30"),
                MakeApp(BodyPreset.Slim, HeadPreset.Round, 0.86f, OutfitPreset.Fur, WeaponPreset.Spear, OffhandPreset.None, HeadgearPreset.None, BackPreset.None, AuraPreset.None, "#b87e54", "#5c3d24"),
                MakeApp(BodyPreset.Brute, HeadPreset.Jaw, 1.20f, OutfitPreset.Fur, WeaponPreset.Hammer, OffhandPreset.None, HeadgearPreset.Horns, BackPreset.Cape, AuraPreset.None, "#a86b42", "#4a2e1b")),

            new CivilizationStageSpec(
                "청동기 문명", "수메르 문명", "청동 도시 방진", "청동 창병 전열과 궁병대가 진형을 짜는 메소포타미아 군대", GradeType.E,
                squadSize: 18, commanders: 2, rangedRatio: 0.32f, soldierScale: 0.40f, bossScale: 0.98f, playerGold: 1850,
                "수메르 창병", "청동 궁병", "수메르 전차장",
                MakeApp(BodyPreset.Human, HeadPreset.Jaw, 0.95f, OutfitPreset.Tunic, WeaponPreset.Spear, OffhandPreset.Buckler, HeadgearPreset.KnightHelm, BackPreset.None, AuraPreset.None, "#c99242", "#7a5324"),
                MakeApp(BodyPreset.Slim, HeadPreset.Round, 0.92f, OutfitPreset.Tunic, WeaponPreset.Bow, OffhandPreset.None, HeadgearPreset.None, BackPreset.None, AuraPreset.None, "#b58238", "#614119"),
                MakeApp(BodyPreset.Brute, HeadPreset.Jaw, 1.24f, OutfitPreset.Plate, WeaponPreset.Axe, OffhandPreset.Shield, HeadgearPreset.Crown, BackPreset.Cape, AuraPreset.None, "#d9a441", "#78491b")),

            new CivilizationStageSpec(
                "철기 문명", "아시리아 제국", "철기 정복 대군", "철제 도끼 보병과 정예 궁수대가 밀어붙이는 정복 제국군", GradeType.E,
                squadSize: 24, commanders: 2, rangedRatio: 0.34f, soldierScale: 0.44f, bossScale: 1.05f, playerGold: 2550,
                "아시리아 도끼병", "철기 궁수", "아시리아 장군",
                MakeApp(BodyPreset.Human, HeadPreset.Jaw, 0.98f, OutfitPreset.Plate, WeaponPreset.Axe, OffhandPreset.Shield, HeadgearPreset.KnightHelm, BackPreset.None, AuraPreset.None, "#6d7785", "#343a44"),
                MakeApp(BodyPreset.Slim, HeadPreset.Jaw, 0.94f, OutfitPreset.Tunic, WeaponPreset.Bow, OffhandPreset.None, HeadgearPreset.KnightHelm, BackPreset.None, AuraPreset.None, "#5d6673", "#2b3038"),
                MakeApp(BodyPreset.Brute, HeadPreset.Jaw, 1.28f, OutfitPreset.Plate, WeaponPreset.Greatsword, OffhandPreset.None, HeadgearPreset.Horns, BackPreset.Cape, AuraPreset.None, "#525b69", "#8c2626")),

            new CivilizationStageSpec(
                "고전 고대 문명", "마케도니아", "대규모 팔랑크스", "수십 명의 장창병이 밀집 방진을 이루는 알렉산더 원정군", GradeType.D,
                squadSize: 30, commanders: 2, rangedRatio: 0.32f, soldierScale: 0.41f, bossScale: 1.05f, playerGold: 3350,
                "팔랑크스 장창병", "크레타 궁병", "알렉산더 근위장",
                MakeApp(BodyPreset.Human, HeadPreset.Jaw, 1.00f, OutfitPreset.Plate, WeaponPreset.Spear, OffhandPreset.Buckler, HeadgearPreset.RomanCrest, BackPreset.Cape, AuraPreset.None, "#d9a938", "#7a232b"),
                MakeApp(BodyPreset.Slim, HeadPreset.Round, 0.94f, OutfitPreset.Tunic, WeaponPreset.Bow, OffhandPreset.None, HeadgearPreset.None, BackPreset.None, AuraPreset.None, "#c2922f", "#5e1c22"),
                MakeApp(BodyPreset.Brute, HeadPreset.Jaw, 1.30f, OutfitPreset.Royal, WeaponPreset.Spear, OffhandPreset.Shield, HeadgearPreset.RomanCrest, BackPreset.Cape, AuraPreset.Holy, "#e3b542", "#9c242e")),

            new CivilizationStageSpec(
                "고대 문명", "로마 제국", "센투리아 군단 방진", "붉은 망토와 대형 방패로 전선을 틀어막는 로마 정예 군단", GradeType.C,
                squadSize: 38, commanders: 3, rangedRatio: 0.30f, soldierScale: 0.39f, bossScale: 1.04f, playerGold: 4300,
                "로마 군단병", "로마 궁수대", "백부장 사령관",
                MakeApp(BodyPreset.Human, HeadPreset.Jaw, 1.00f, OutfitPreset.Plate, WeaponPreset.Sword, OffhandPreset.Shield, HeadgearPreset.RomanCrest, BackPreset.Cape, AuraPreset.None, "#bd2834", "#4a1b20"),
                MakeApp(BodyPreset.Slim, HeadPreset.Jaw, 0.94f, OutfitPreset.Tunic, WeaponPreset.Bow, OffhandPreset.None, HeadgearPreset.KnightHelm, BackPreset.None, AuraPreset.None, "#a3222d", "#3d1519"),
                MakeApp(BodyPreset.Brute, HeadPreset.Jaw, 1.32f, OutfitPreset.Royal, WeaponPreset.Greatsword, OffhandPreset.Shield, HeadgearPreset.RomanCrest, BackPreset.Banners, AuraPreset.Holy, "#d42b39", "#f5cf5b")),

            new CivilizationStageSpec(
                "중세 문명", "오스만 제국", "예니체리 & 화포군", "예니체리 검병 전열과 대규모 화승총·화포대의 협공 대군", GradeType.C,
                squadSize: 44, commanders: 3, rangedRatio: 0.38f, soldierScale: 0.42f, bossScale: 1.10f, playerGold: 5450,
                "예니체리 검병", "오스만 화포수", "술탄 근위대장",
                MakeApp(BodyPreset.Human, HeadPreset.Jaw, 1.00f, OutfitPreset.Samurai, WeaponPreset.Katana, OffhandPreset.Buckler, HeadgearPreset.SamuraiHelm, BackPreset.Banners, AuraPreset.None, "#a82438", "#332230"),
                MakeApp(BodyPreset.Slim, HeadPreset.Jaw, 0.95f, OutfitPreset.Robe, WeaponPreset.Gun, OffhandPreset.None, HeadgearPreset.Crown, BackPreset.None, AuraPreset.None, "#8f1e30", "#261924"),
                MakeApp(BodyPreset.Brute, HeadPreset.Jaw, 1.34f, OutfitPreset.Royal, WeaponPreset.Gun, OffhandPreset.None, HeadgearPreset.Crown, BackPreset.Banners, AuraPreset.Fire, "#c42940", "#f7d466")),

            new CivilizationStageSpec(
                "근대 문명", "프랑스 제국 (나폴레옹)", "그랑 다르메 전열보병", "수십 명의 제국 척탄병과 머스킷 총병이 일제 사격하는 대육군", GradeType.B,
                squadSize: 52, commanders: 3, rangedRatio: 0.46f, soldierScale: 0.39f, bossScale: 1.08f, playerGold: 6850,
                "제국 척탄병", "근대 머스킷총병", "나폴레옹 원수",
                MakeApp(BodyPreset.Human, HeadPreset.Jaw, 1.00f, OutfitPreset.Royal, WeaponPreset.Sword, OffhandPreset.None, HeadgearPreset.Bicorne, BackPreset.Cape, AuraPreset.None, "#2e4e94", "#1e2742"),
                MakeApp(BodyPreset.Slim, HeadPreset.Jaw, 0.96f, OutfitPreset.Tunic, WeaponPreset.Gun, OffhandPreset.None, HeadgearPreset.Bicorne, BackPreset.None, AuraPreset.None, "#25407a", "#171f36"),
                MakeApp(BodyPreset.Brute, HeadPreset.Jaw, 1.32f, OutfitPreset.Royal, WeaponPreset.Gun, OffhandPreset.None, HeadgearPreset.Bicorne, BackPreset.Banners, AuraPreset.Holy, "#355db5", "#f5cb4c")),

            new CivilizationStageSpec(
                "2차 세계대전", "독일", "전격전 기갑 사단", "기갑 척탄병과 중화기 분대가 밀려드는 기계화 사단", GradeType.A,
                squadSize: 58, commanders: 4, rangedRatio: 0.50f, soldierScale: 0.38f, bossScale: 1.06f, playerGold: 8500,
                "기갑 척탄병", "대전 중화기수", "중전차 기갑장교",
                MakeApp(BodyPreset.Human, HeadPreset.VisorHelm, 1.04f, OutfitPreset.Plate, WeaponPreset.Gun, OffhandPreset.Shield, HeadgearPreset.KnightHelm, BackPreset.None, AuraPreset.None, "#545e6b", "#2a3038"),
                MakeApp(BodyPreset.Slim, HeadPreset.VisorHelm, 0.98f, OutfitPreset.Plate, WeaponPreset.Gun, OffhandPreset.None, HeadgearPreset.KnightHelm, BackPreset.Spikes, AuraPreset.None, "#454e59", "#20252b"),
                MakeApp(BodyPreset.Mech, HeadPreset.VisorHelm, 1.40f, OutfitPreset.Plate, WeaponPreset.Gun, OffhandPreset.Dual, HeadgearPreset.KnightHelm, BackPreset.Jetpack, AuraPreset.Fire, "#5e6875", "#e85d46")),

            new CivilizationStageSpec(
                "현대 문명", "미국", "첨단 정밀 타격 사단", "현대 정예 특공대와 첨단 정밀 화력 지원 메카 부대", GradeType.A,
                squadSize: 54, commanders: 4, rangedRatio: 0.55f, soldierScale: 0.44f, bossScale: 1.15f, playerGold: 10400,
                "전술 특공대", "정밀 사격수", "기동 지휘 메카",
                MakeApp(BodyPreset.Human, HeadPreset.VisorHelm, 1.04f, OutfitPreset.Cyber, WeaponPreset.Gun, OffhandPreset.None, HeadgearPreset.CyberVisor, BackPreset.Jetpack, AuraPreset.None, "#3d6180", "#1c2c3d"),
                MakeApp(BodyPreset.Slim, HeadPreset.VisorHelm, 0.98f, OutfitPreset.Cyber, WeaponPreset.Gun, OffhandPreset.Dual, HeadgearPreset.CyberVisor, BackPreset.None, AuraPreset.Lightning, "#32526e", "#162433"),
                MakeApp(BodyPreset.Mech, HeadPreset.VisorHelm, 1.42f, OutfitPreset.Cyber, WeaponPreset.Plasma, OffhandPreset.Shield, HeadgearPreset.CyberVisor, BackPreset.Jetpack, AuraPreset.Lightning, "#477399", "#4ef2a6")),

            new CivilizationStageSpec(
                "근미래 문명", "네오 사이버 연방", "자율 드론 스웜", "사이버 블레이드 전사와 대규모 플라즈마 드론 스웜", GradeType.S,
                squadSize: 64, commanders: 4, rangedRatio: 0.52f, soldierScale: 0.40f, bossScale: 1.12f, playerGold: 12600,
                "사이버 블레이드", "플라즈마 드론", "오버로드 AI",
                MakeApp(BodyPreset.Mech, HeadPreset.VisorHelm, 1.06f, OutfitPreset.Cyber, WeaponPreset.Katana, OffhandPreset.Dual, HeadgearPreset.CyberVisor, BackPreset.Spikes, AuraPreset.Lightning, "#324466", "#152036"),
                MakeApp(BodyPreset.Float, HeadPreset.Crystal, 0.98f, OutfitPreset.Cyber, WeaponPreset.Plasma, OffhandPreset.Orb, HeadgearPreset.Halo, BackPreset.Jetpack, AuraPreset.Ice, "#273754", "#10192b"),
                MakeApp(BodyPreset.Titan, HeadPreset.VisorHelm, 1.48f, OutfitPreset.Cyber, WeaponPreset.Plasma, OffhandPreset.Dual, HeadgearPreset.Crown, BackPreset.WingsAngel, AuraPreset.Lightning, "#3c5480", "#3df5eb")),

            new CivilizationStageSpec(
                "우주 개척 문명", "태양계 연합 함대", "궤도 강습 대함대", "성계 강습병단과 궤도 플라즈마 지원 대함대", GradeType.S,
                squadSize: 72, commanders: 4, rangedRatio: 0.52f, soldierScale: 0.42f, bossScale: 1.18f, playerGold: 15200,
                "성계 강습병", "궤도 플라즈마수", "함대 제독",
                MakeApp(BodyPreset.Human, HeadPreset.Crystal, 1.08f, OutfitPreset.Cyber, WeaponPreset.Spear, OffhandPreset.Shield, HeadgearPreset.Halo, BackPreset.Jetpack, AuraPreset.Holy, "#5145a8", "#241d59"),
                MakeApp(BodyPreset.Float, HeadPreset.Crystal, 1.00f, OutfitPreset.Cyber, WeaponPreset.Plasma, OffhandPreset.Orb, HeadgearPreset.CyberVisor, BackPreset.WingsAngel, AuraPreset.Holy, "#42378f", "#1a1442"),
                MakeApp(BodyPreset.Titan, HeadPreset.Crystal, 1.50f, OutfitPreset.Royal, WeaponPreset.Plasma, OffhandPreset.Dual, HeadgearPreset.Halo, BackPreset.WingsAngel, AuraPreset.Holy, "#6254c7", "#70f0ff")),

            new CivilizationStageSpec(
                "성간 SF 문명", "은하 제국", "은하 대군단", "반물질 병기와 초공간 날개로 전장을 뒤덮는 은하 대군", GradeType.SS,
                squadSize: 84, commanders: 5, rangedRatio: 0.50f, soldierScale: 0.40f, bossScale: 1.18f, playerGold: 18500,
                "은하 근위병", "반물질 사수", "은하 황제",
                MakeApp(BodyPreset.Brute, HeadPreset.Crystal, 1.12f, OutfitPreset.Royal, WeaponPreset.Greatsword, OffhandPreset.Shield, HeadgearPreset.Crown, BackPreset.Cape, AuraPreset.Void, "#2f194f", "#170c2b"),
                MakeApp(BodyPreset.Float, HeadPreset.Crystal, 1.04f, OutfitPreset.Cyber, WeaponPreset.Plasma, OffhandPreset.Orb, HeadgearPreset.Halo, BackPreset.WingsDemon, AuraPreset.Void, "#3e2269", "#1d0f36"),
                MakeApp(BodyPreset.Titan, HeadPreset.Crystal, 1.54f, OutfitPreset.Royal, WeaponPreset.Plasma, OffhandPreset.Dual, HeadgearPreset.Crown, BackPreset.WingsDemon, AuraPreset.Void, "#4c2682", "#ff4f9a"))
        };

        private static CreatureAppearance MakeApp(
            BodyPreset body, HeadPreset head, float scale, OutfitPreset outfit, WeaponPreset weapon,
            OffhandPreset offhand, HeadgearPreset headgear, BackPreset back, AuraPreset aura, string pHex, string sHex)
        {
            return new CreatureAppearance
            {
                Body = body, Head = head, Scale = scale, Width = 1.00f, Outfit = outfit,
                Weapon = weapon, Offhand = offhand, Headgear = headgear, Back = back, Aura = aura,
                ApplyIntensity = 0.85f, PrimaryColorHex = pHex, SecondaryColorHex = sHex, AccentColorHex = ""
            }.Sanitized();
        }

        public static int TotalDefinedCivilizations => CivilizationStages.Length;

        public static int GetStagePlayerGoldBudget(int wave)
        {
            int idx = Mathf.Max(0, wave - 1);
            if (idx < CivilizationStages.Length) return CivilizationStages[idx].PlayerGoldBudget;
            return CivilizationStages[CivilizationStages.Length - 1].PlayerGoldBudget + (idx - CivilizationStages.Length + 1) * 3200;
        }

        public static string GetCivilizationLabel(int stage1Based)
        {
            if (stage1Based <= CivilizationStages.Length)
            {
                var s = CivilizationStages[stage1Based - 1];
                return $"{s.EraName} ({s.CivilizationName} · {s.SquadSize}기)";
            }
            return $"초월 SF 문명 {stage1Based - CivilizationStages.Length}단계";
        }

        public static EnemyData GenerateWaveEnemy(int wave)
        {
            int stageIdx = Mathf.Max(0, wave - 1);
            bool endless = stageIdx >= CivilizationStages.Length;
            var spec = endless ? CivilizationStages[CivilizationStages.Length - 1] : CivilizationStages[stageIdx];
            int endlessTier = endless ? stageIdx - CivilizationStages.Length + 1 : 0;

            string era = endless ? $"초월 SF 문명 {endlessTier}단계" : spec.EraName;
            string civ = endless ? $"아스트랄 특이점 대군단 {endlessTier}" : spec.CivilizationName;
            int totalUnits = endless ? Mathf.Min(100, spec.SquadSize + endlessTier * 6) : spec.SquadSize;
            int commanders = Mathf.Min(6, spec.CommanderCount + (endlessTier / 2));
            int rangedCount = Mathf.Max(2, Mathf.RoundToInt((totalUnits - commanders) * spec.RangedRatio));
            int meleeCount = Mathf.Max(2, totalUnits - commanders - rangedCount);

            var enemy = new EnemyData
            {
                Wave = wave,
                EraName = era,
                CivilizationName = civ,
                Name = civ,
                Trait = spec.Trait,
                Description = spec.Description,
                Grade = spec.Grade,
                EstimatedArmyCost = GetStagePlayerGoldBudget(wave)
            };

            GradeType soldierGrade = GradeHelper.Clamp(Mathf.Max(0, (int)spec.Grade - 1));

            // 1. 전열 근접 다열 방진 (X: +2.6 ~ +11.5, Z: -12.2 ~ +12.2)
            AddFormationBlock(
                enemy, meleeCount, startX: 2.8f, colSpacingX: 2.0f, maxRowsPerCol: 10, halfSpanZ: 12.0f,
                spec.SoldierName, soldierGrade, new StatWeights(7, 7, 6, 5, 6),
                spec.SoldierStatScale, endlessTier, spec.SoldierApp, isCommander: false, seedPrefix: $"E_M_{wave}");

            // 2. 중앙 지휘관 / 보스대 (X: +11.8 ~ +14.0)
            AddFormationBlock(
                enemy, commanders, startX: 12.2f, colSpacingX: 2.2f, maxRowsPerCol: 5, halfSpanZ: 8.5f,
                spec.BossName, spec.Grade, new StatWeights(9, 8, 9, 6, 8),
                spec.BossStatScale, endlessTier, spec.BossApp, isCommander: true, seedPrefix: $"E_B_{wave}");

            // 3. 후열 원거리 사격 진형 (X: +14.8 ~ +22.8)
            AddFormationBlock(
                enemy, rangedCount, startX: 15.0f, colSpacingX: 2.1f, maxRowsPerCol: 10, halfSpanZ: 12.2f,
                spec.RangedName, soldierGrade, new StatWeights(4, 3, 8, 8, 9),
                spec.SoldierStatScale * 0.88f, endlessTier, spec.RangedApp, isCommander: false, seedPrefix: $"E_R_{wave}");

            return enemy;
        }

        private static void AddFormationBlock(
            EnemyData enemy, int count, float startX, float colSpacingX, int maxRowsPerCol, float halfSpanZ,
            string unitName, GradeType grade, StatWeights weights, float statScale, int endlessTier,
            CreatureAppearance baseApp, bool isCommander, string seedPrefix)
        {
            if (count <= 0) return;
            int cols = Mathf.Max(1, Mathf.CeilToInt((float)count / maxRowsPerCol));
            int rowsPerCol = Mathf.CeilToInt((float)count / cols);

            for (int i = 0; i < count; i++)
            {
                int col = i / rowsPerCol;
                int row = i % rowsPerCol;
                int inThisCol = Mathf.Min(rowsPerCol, count - col * rowsPerCol);

                float x = Mathf.Clamp(startX + col * colSpacingX + (row % 2) * 0.35f, 2.2f, 23.5f);
                float z = ComputeSpreadZ(row, inThisCol, Mathf.Min(halfSpanZ, Mathf.Max(2.2f, (inThisCol - 1) * 1.25f)));

                int seed = FallbackRecipeBook.ComputeStableHash($"{seedPrefix}_{i}");
                CombatStats st = BalanceConfig.AllocateBalancedStats(grade, weights, isCreature: true, seed, out _, out _);

                enemy.Units.Add(new EnemyUnitSpec
                {
                    UnitName = unitName,
                    Grade = grade,
                    Stats = ScaleForSquad(st, statScale, endlessTier),
                    Appearance = baseApp.Sanitized(st.AttackSpeed, isCommander ? 0.96f : 0.78f),
                    FormationPosition = new Vector3(x, 0f, z),
                    IsCommander = isCommander
                });
            }
        }

        private static float ComputeSpreadZ(int index, int count, float halfSpan)
        {
            if (count <= 1) return 0f;
            float t = (float)index / (count - 1);
            return Mathf.Lerp(-halfSpan, halfSpan, t);
        }

        private static CombatStats ScaleForSquad(CombatStats s, float factor, int endlessTier)
        {
            float extra = endlessTier > 0 ? 1f + endlessTier * 0.14f : 1f;
            return new CombatStats(
                Mathf.Max(18f, s.Hp * factor * extra),
                s.Defense * (0.70f + factor * 0.30f),
                Mathf.Max(3f, s.Attack * factor * extra),
                s.AttackSpeed,
                s.HitRate
            ).ClampCombatFinal();
        }

        public void SetSpeedMultiplier(float multiplier) => SpeedMultiplier = Mathf.Clamp(multiplier, 1f, 3f);

        public void BeginArmyBattle(IReadOnlyList<PlacedUnitData> playerUnits, EnemyData enemy, bool forcedByTimer)
        {
            DisposeDotsBuffers();
            CurrentEnemy = enemy;
            _units.Clear();
            _elapsed = 0f;

            _battlefield?.SyncBluePlacedUnits(playerUnits);
            _battlefield?.SyncRedCivilizationArmy(enemy);
            _battlefield?.StartCombatPresentation();

            _blueTotal = 0;
            _redTotal = 0;

            if (_battlefield != null)
            {
                for (int i = 0; i < playerUnits.Count && i < _battlefield.BlueFighters.Count; i++)
                {
                    CombatStats st = playerUnits[i].Creature.GetTotalStats();
                    _units.Add(new ManagedUnitMeta
                    {
                        IsPlayerTeam = true,
                        Name = playerUnits[i].Creature.Name,
                        Stats = st,
                        Hp = st.Hp,
                        Fighter = _battlefield.BlueFighters[i]
                    });
                    _blueTotal++;
                }

                for (int i = 0; i < enemy.Units.Count && i < _battlefield.RedFighters.Count; i++)
                {
                    CombatStats st = enemy.Units[i].Stats;
                    _units.Add(new ManagedUnitMeta
                    {
                        IsPlayerTeam = false,
                        Name = enemy.Units[i].UnitName,
                        Stats = st,
                        Hp = st.Hp,
                        Fighter = _battlefield.RedFighters[i]
                    });
                    _redTotal++;
                }
            }

            // DOTS NativeArray & TransformAccessArray 초기화
            int total = _units.Count;
            if (total > 0)
            {
                _dotsPrev = new NativeArray<DotsUnitData>(total, Allocator.Persistent);
                _dotsNext = new NativeArray<DotsUnitData>(total, Allocator.Persistent);
                var transforms = new Transform[total];

                for (int i = 0; i < total; i++)
                {
                    ManagedUnitMeta m = _units[i];
                    Transform tf = m.Fighter.transform;
                    transforms[i] = tf;
                    Vector3 p = tf.position;

                    _dotsPrev[i] = new DotsUnitData
                    {
                        Position = new float3(p.x, p.y, p.z),
                        Yaw = m.IsPlayerTeam ? math.PI * 0.5f : -math.PI * 0.5f,
                        Scale = m.Fighter.Appearance.Scale,
                        MoveSpeed = m.Fighter.Appearance.MoveSpeed,
                        AttackRange = m.Fighter.GetAttackRangeValue(),
                        AttackSpeed = m.Stats.AttackSpeed,
                        AttackGauge = UnityEngine.Random.Range(0f, 0.25f),
                        KnockbackVel = float3.zero,
                        Team = (byte)(m.IsPlayerTeam ? 0 : 1),
                        Alive = 1,
                        IsRanged = (byte)(m.Fighter.Appearance.IsRanged ? 1 : 0),
                        IsMoving = 0,
                        TargetIndex = -1,
                        ReadyStrikes = 0
                    };
                }

                _transformAccess = new TransformAccessArray(transforms);
                _nativeAllocated = true;
            }

            IsRunning = true;
            OnCombatStarted?.Invoke(enemy, _blueTotal, forcedByTimer);
            EmitSnapshot();
        }

        public void StopBattle()
        {
            IsRunning = false;
            DisposeDotsBuffers();
        }

        private void Update()
        {
            if (!IsRunning || !_nativeAllocated) return;
            int total = _units.Count;
            if (total == 0) return;

            float dt = Time.deltaTime;
            float simDt = dt * SpeedMultiplier;
            _elapsed += simDt;

            // 1. Burst 멀티코어 병렬 타겟팅 · 군집 분리 · 이동 · 공격 게이지 계산
            var stepJob = new DotsArmyStepJob
            {
                PrevUnits = _dotsPrev,
                NextUnits = _dotsNext,
                Dt = dt,
                SimDt = simDt,
                MinX = TabsBattlefield3D.BlueMinX - 0.6f,
                MaxX = -TabsBattlefield3D.BlueMinX + 0.6f,
                MinZ = TabsBattlefield3D.FieldMinZ - 0.5f,
                MaxZ = TabsBattlefield3D.FieldMaxZ + 0.5f
            };
            JobHandle stepHandle = stepJob.Schedule(total, 16);

            // 2. Burst 워커 스레드에서 Unity 네이티브 Transform 직접 업데이트
            var applyJob = new DotsApplyTransformsJob { Units = _dotsNext };
            JobHandle applyHandle = applyJob.Schedule(_transformAccess, stepHandle);
            applyHandle.Complete();

            // 3. 더블 버퍼 스왑
            var tmp = _dotsPrev;
            _dotsPrev = _dotsNext;
            _dotsNext = tmp;

            // 4. 공격 판정 및 비주얼 이벤트 반영 (대규모 난전 시 이펙트/팝업 자동 스로틀링)
            int fxBudgetThisFrame = total > 40 ? 6 : 12;
            int fxUsed = 0;

            for (int i = 0; i < total; i++)
            {
                ManagedUnitMeta attacker = _units[i];
                DotsUnitData u = _dotsPrev[i];
                if (attacker.Fighter != null) attacker.Fighter.SetMovingState(u.IsMoving != 0);

                if (u.Alive == 0 || u.ReadyStrikes <= 0 || u.TargetIndex < 0 || u.TargetIndex >= total) continue;

                ManagedUnitMeta defender = _units[u.TargetIndex];
                for (int s = 0; s < u.ReadyStrikes && !defender.IsDead && !attacker.IsDead; s++)
                {
                    bool playRichFx = fxUsed < fxBudgetThisFrame;
                    if (ResolveUnitStrike(attacker, defender, u.TargetIndex, playRichFx))
                    {
                        fxUsed++;
                    }
                }
            }

            EmitSnapshot();

            int blueAlive = 0, redAlive = 0;
            for (int i = 0; i < total; i++)
            {
                if (!_units[i].IsDead)
                {
                    if (_units[i].IsPlayerTeam) blueAlive++;
                    else redAlive++;
                }
            }

            if (redAlive == 0)
            {
                IsRunning = false;
                DisposeDotsBuffers();
                _battlefield?.EndCombatPresentation(playerWon: true);
                OnCombatFinished?.Invoke(true);
            }
            else if (blueAlive == 0)
            {
                IsRunning = false;
                DisposeDotsBuffers();
                _battlefield?.EndCombatPresentation(playerWon: false);
                OnCombatFinished?.Invoke(false);
            }
        }

        private bool ResolveUnitStrike(ManagedUnitMeta attacker, ManagedUnitMeta defender, int defenderIndex, bool playRichFx)
        {
            if (UnityEngine.Random.Range(0f, 100f) > attacker.Stats.HitRate)
            {
                if (playRichFx)
                {
                    _battlefield?.PlayAttackFx(attacker.Fighter, defender.Fighter, isHit: false, isCrit: false);
                    OnAttackResolved?.Invoke(new CombatAttackEvent
                    {
                        PlayerAttacked = attacker.IsPlayerTeam,
                        IsHit = false,
                        IsCrit = false,
                        Damage = 0,
                        VictimHeadWorldPos = defender.Fighter.HeadWorldPos,
                        Message = $"[빗나감] {attacker.Name} -> {defender.Name}"
                    });
                }
                return playRichFx;
            }

            float critChance = 10f + Mathf.Max(0f, (attacker.Stats.HitRate - 80f) * 0.5f);
            bool isCrit = UnityEngine.Random.Range(0f, 100f) <= critChance;

            float mitigation = 100f / (100f + defender.Stats.Defense * 2.2f);
            int dmg = Mathf.Max(1, Mathf.RoundToInt(attacker.Stats.Attack * mitigation * UnityEngine.Random.Range(0.92f, 1.08f) * (isCrit ? 1.5f : 1f)));

            defender.Hp = Mathf.Max(0f, defender.Hp - dmg);
            defender.Fighter.SetHpRatio(defender.Hp / Mathf.Max(1f, defender.Stats.Hp));

            // DOTS 버퍼에 넉백/사망 상태 반영
            DotsUnitData defDots = _dotsPrev[defenderIndex];
            Vector3 knockDir = defender.Fighter.transform.position - attacker.Fighter.transform.position;
            knockDir.y = 0f;
            float3 knockDir3 = knockDir.sqrMagnitude > 0.001f ? math.normalize(new float3(knockDir.x, 0f, knockDir.z)) : new float3(attacker.IsPlayerTeam ? 1f : -1f, 0f, 0f);
            defDots.KnockbackVel = knockDir3 * (defender.IsDead ? 4.8f : (isCrit ? 5.2f : 2.4f));
            if (defender.IsDead)
            {
                defDots.Alive = 0;
                defender.Fighter.TriggerKo(knockDir);
            }
            _dotsPrev[defenderIndex] = defDots;

            if (playRichFx || isCrit || defender.IsDead)
            {
                _battlefield?.PlayAttackFx(attacker.Fighter, defender.Fighter, isHit: true, isCrit: isCrit);
                if (playRichFx || defender.IsDead)
                {
                    OnAttackResolved?.Invoke(new CombatAttackEvent
                    {
                        PlayerAttacked = attacker.IsPlayerTeam,
                        IsHit = true,
                        IsCrit = isCrit,
                        Damage = dmg,
                        VictimHeadWorldPos = defender.Fighter.HeadWorldPos,
                        Message = $"{(isCrit ? "[치명타]" : "[타격]")} {attacker.Name} -> {defender.Name} -{dmg}{(defender.IsDead ? " (격파!)" : "")}"
                    });
                }
                return true;
            }
            else
            {
                attacker.Fighter.TriggerAttackAnimation();
                return false;
            }
        }

        private void EmitSnapshot()
        {
            float bHp = 0f, bMax = 0f, rHp = 0f, rMax = 0f;
            int bAlive = 0, rAlive = 0;

            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (u.IsPlayerTeam)
                {
                    bMax += u.Stats.Hp;
                    if (!u.IsDead) { bHp += u.Hp; bAlive++; }
                }
                else
                {
                    rMax += u.Stats.Hp;
                    if (!u.IsDead) { rHp += u.Hp; rAlive++; }
                }
            }

            OnCombatTick?.Invoke(new CombatSnapshot
            {
                BlueAlive = bAlive, BlueTotal = _blueTotal, BlueHpSum = bHp, BlueMaxHpSum = bMax,
                RedAlive = rAlive, RedTotal = _redTotal, RedHpSum = rHp, RedMaxHpSum = rMax,
                ElapsedSeconds = _elapsed
            });
        }
    }
}
