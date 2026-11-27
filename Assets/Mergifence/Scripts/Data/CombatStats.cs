using System;
using UnityEngine;

namespace Mergifence.Data
{
    /// <summary>
    /// 생명체와 아이템이 공유하는 5대 능력치:
    /// 체력(HP), 방어력(Defense), 공격력(Attack), 공격속도(AttackSpeed), 타격확률(HitRate)
    /// </summary>
    [Serializable]
    public struct CombatStats
    {
        public float Hp;
        public float Defense;
        public float Attack;
        public float AttackSpeed; // 초당 공격 횟수 (아이템은 가산치)
        public float HitRate;     // 0 ~ 100 (%) (아이템은 가산치)

        public CombatStats(float hp, float defense, float attack, float attackSpeed, float hitRate)
        {
            Hp = hp;
            Defense = defense;
            Attack = attack;
            AttackSpeed = attackSpeed;
            HitRate = hitRate;
        }

        public static CombatStats operator +(CombatStats a, CombatStats b)
        {
            return new CombatStats(
                a.Hp + b.Hp,
                a.Defense + b.Defense,
                a.Attack + b.Attack,
                a.AttackSpeed + b.AttackSpeed,
                a.HitRate + b.HitRate
            );
        }

        public CombatStats ClampCombatFinal()
        {
            return new CombatStats(
                Mathf.Max(10f, Mathf.Round(Hp)),
                Mathf.Clamp(Mathf.Round(Defense), 0f, 350f),
                Mathf.Max(1f, Mathf.Round(Attack)),
                Mathf.Clamp((float)Math.Round(AttackSpeed, 2), 0.35f, 3.50f),
                Mathf.Clamp((float)Math.Round(HitRate, 1), 35f, 99f)
            );
        }

        public string ToShortSummary(bool isBonus)
        {
            string sign = isBonus ? "+" : "";
            return $"체력 {sign}{Hp:0} | 방어 {sign}{Defense:0} | 공격 {sign}{Attack:0} | 공속 {sign}{AttackSpeed:0.00} | 명중 {sign}{HitRate:0.#}%";
        }
    }

    /// <summary>
    /// AI가 반환하는 5대 능력치 배분 가중치 (실제 수치는 BalanceConfig가 등급 예산 내에서 결정)
    /// </summary>
    [Serializable]
    public struct StatWeights
    {
        public float Hp;
        public float Defense;
        public float Attack;
        public float AttackSpeed;
        public float HitRate;

        public StatWeights(float hp, float defense, float attack, float attackSpeed, float hitRate)
        {
            Hp = hp;
            Defense = defense;
            Attack = attack;
            AttackSpeed = attackSpeed;
            HitRate = hitRate;
        }

        public static StatWeights Balanced => new StatWeights(5f, 5f, 5f, 5f, 5f);

        public StatWeights Sanitized()
        {
            return new StatWeights(
                Mathf.Clamp(float.IsNaN(Hp) ? 5f : Hp, 1f, 10f),
                Mathf.Clamp(float.IsNaN(Defense) ? 5f : Defense, 1f, 10f),
                Mathf.Clamp(float.IsNaN(Attack) ? 5f : Attack, 1f, 10f),
                Mathf.Clamp(float.IsNaN(AttackSpeed) ? 5f : AttackSpeed, 1f, 10f),
                Mathf.Clamp(float.IsNaN(HitRate) ? 5f : HitRate, 1f, 10f)
            );
        }
    }
}
