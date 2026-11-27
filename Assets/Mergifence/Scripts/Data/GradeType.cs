using System;
using UnityEngine;

namespace Mergifence.Data
{
    /// <summary>
    /// 아이템 및 생명체의 등급 체계 (F ~ SS).
    /// 모든 능력치는 해당 등급의 상한선 및 예산 내에서 엄격히 밸런싱됩니다.
    /// </summary>
    public enum GradeType
    {
        F = 0,
        E = 1,
        D = 2,
        C = 3,
        B = 4,
        A = 5,
        S = 6,
        SS = 7
    }

    public static class GradeHelper
    {
        public const int MinGradeIndex = 0;
        public const int MaxGradeIndex = 7;

        public static GradeType Clamp(int index)
        {
            return (GradeType)Mathf.Clamp(index, MinGradeIndex, MaxGradeIndex);
        }

        public static string GetCode(GradeType grade) => grade.ToString();

        public static string GetKoreanLabel(GradeType grade) => grade switch
        {
            GradeType.F => "F 일반",
            GradeType.E => "E 견습",
            GradeType.D => "D 희귀",
            GradeType.C => "C 정예",
            GradeType.B => "B 영웅",
            GradeType.A => "A 전설",
            GradeType.S => "S 신화",
            GradeType.SS => "SS 초월",
            _ => "F 일반"
        };

        public static string GetUssClass(GradeType grade) => $"grade-{grade.ToString().ToLowerInvariant()}";

        public static Color GetColor(GradeType grade) => grade switch
        {
            GradeType.F => new Color(0.62f, 0.67f, 0.75f),
            GradeType.E => new Color(0.30f, 0.82f, 0.56f),
            GradeType.D => new Color(0.28f, 0.72f, 0.98f),
            GradeType.C => new Color(0.68f, 0.45f, 0.98f),
            GradeType.B => new Color(0.96f, 0.77f, 0.28f),
            GradeType.A => new Color(0.98f, 0.49f, 0.24f),
            GradeType.S => new Color(0.96f, 0.26f, 0.42f),
            GradeType.SS => new Color(0.25f, 0.96f, 0.92f),
            _ => Color.white
        };

        public static string GetHexColor(GradeType grade)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(GetColor(grade));
        }
    }
}
