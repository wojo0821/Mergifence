using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mergifence.Data
{
    public enum ItemRole
    {
        Essence = 0, // 일반 원소 / 합성 소재
        Weapon = 1,  // 무기화 아이템
        Armor = 2    // 갑옷화 아이템
    }

    public static class ApplyPowerHelper
    {
        public static int ComputeApplyLevel(int synthesisSteps)
        {
            if (synthesisSteps <= 0) return 1;
            if (synthesisSteps == 1) return 2;
            if (synthesisSteps <= 3) return 3;
            if (synthesisSteps <= 5) return 4;
            if (synthesisSteps <= 8) return 5;
            if (synthesisSteps <= 12) return 6;
            if (synthesisSteps <= 17) return 7;
            if (synthesisSteps <= 23) return 8;
            if (synthesisSteps <= 30) return 9;
            return 10;
        }

        public static float GetExpressionRatio(int applyLevel)
        {
            return applyLevel switch
            {
                <= 1 => 0.18f,
                2 => 0.34f,
                3 => 0.50f,
                4 => 0.64f,
                5 => 0.76f,
                6 => 0.86f,
                7 => 0.94f,
                8 => 1.00f,
                9 => 1.05f,
                _ => 1.12f
            };
        }

        public static int GetExpressionPercent(int applyLevel) => Mathf.RoundToInt(GetExpressionRatio(applyLevel) * 100f);

        public static string GetRoleTag(ItemRole role) => role switch
        {
            ItemRole.Weapon => "무기",
            ItemRole.Armor => "갑옷",
            _ => "소재"
        };

        /// <summary>
        /// TABS 스타일 다수 유닛 배치용 등급별 골드 코스트.
        /// 고등급 생명체일수록 1기당 코스트가 높아 소수 정예 vs 저등급 물량 전술이 가능합니다!
        /// </summary>
        public static int GetDeployCost(GradeType grade) => grade switch
        {
            GradeType.F => 150,
            GradeType.E => 230,
            GradeType.D => 340,
            GradeType.C => 480,
            GradeType.B => 660,
            GradeType.A => 900,
            GradeType.S => 1200,
            GradeType.SS => 1600,
            _ => 150
        };
    }

    [Serializable]
    public class ItemData
    {
        public string Id;
        public string Name;
        public string ShortBadge;
        public string Description;
        public GradeType Grade;
        public ItemRole Role;
        public int SynthesisSteps;
        public int ApplyPowerLevel;
        public bool IsBaseElement;
        public string RecipeSummary;
        public CombatStats Stats;
        public StatWeights TraitWeights;
        public float PowerScore;
        public float MaxPowerBudget;

        public float ExpressionRatio => ApplyPowerHelper.GetExpressionRatio(ApplyPowerLevel);
        public int ExpressionPercent => ApplyPowerHelper.GetExpressionPercent(ApplyPowerLevel);

        public string DisplayTitle => Role switch
        {
            ItemRole.Weapon => $"[무기] {Name}",
            ItemRole.Armor => $"[갑옷] {Name}",
            _ => Name
        };

        public string ApplyPowerLabel => $"적용력 Lv.{ApplyPowerLevel} ({ExpressionPercent}%)";
    }

    [Serializable]
    public class CreatureData
    {
        public const int MaxIngredientSlots = 3;

        public string Id;
        public string Name;
        public string Description;
        public string[] IngredientSummaries;
        public float AverageApplyIntensity;
        public GradeType Grade;
        public int DeployCost;
        public CombatStats Stats;
        public CreatureAppearance Appearance;
        public float PowerScore;
        public float MaxPowerBudget;

        public CombatStats GetTotalStats() => Stats.ClampCombatFinal();
    }

    /// <summary>
    /// 3D 전장(블루 진영)에 배치된 아군 생명체 1기 정보
    /// </summary>
    [Serializable]
    public class PlacedUnitData
    {
        public string InstanceId;
        public CreatureData Creature;
        public Vector3 WorldPosition;
    }

    /// <summary>
    /// 적 문명 부대를 구성하는 개별 병사/챔피언 유닛 스펙
    /// </summary>
    [Serializable]
    public class EnemyUnitSpec
    {
        public string UnitName;
        public GradeType Grade;
        public CombatStats Stats;
        public CreatureAppearance Appearance;
        public Vector3 FormationPosition;
        public bool IsCommander;
    }

    /// <summary>
    /// 전투에 등장하는 적 문명 군대 (여러 명의 TABS 유닛 편성)
    /// </summary>
    [Serializable]
    public class EnemyData
    {
        public int Wave;
        public string EraName;
        public string CivilizationName;
        public string Name;
        public string Trait;
        public string Description;
        public GradeType Grade;
        public int EstimatedArmyCost;
        public List<EnemyUnitSpec> Units = new List<EnemyUnitSpec>();

        public string FullTitle => $"{EraName} · {CivilizationName}";
        public int UnitCount => Units != null ? Units.Count : 0;
    }

    public class SynthesisOutcome
    {
        public bool IsCreature;
        public bool IsNewDiscovery;
        public bool IsApplyPowerUpgrade;
        public bool GeneratedByAi;
        public float ElapsedSeconds;
        public ItemData Item;
        public CreatureData Creature;
        public string SourceSummary;
    }
}
