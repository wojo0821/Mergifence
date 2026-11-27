using System;
using UnityEngine;

namespace Mergifence.Data
{
    /// <summary>
    /// 등급별 능력치 상한선 및 총 파워 예산 정의.
    /// AI가 어떤 창의적인 결과를 내더라도 이 기준을 절대 초과할 수 없도록 강제합니다.
    /// </summary>
    [Serializable]
    public struct GradeLimitSpec
    {
        public GradeType Grade;
        public float TotalPowerBudget; // 등급 총 예산 점수 (최대치)

        // 개별 능력치 최소 / 최대 상한 (하드 캡)
        public float MinHp, MaxHp;
        public float MinDefense, MaxDefense;
        public float MinAttack, MaxAttack;
        public float MinAttackSpeed, MaxAttackSpeed;
        public float MinHitRate, MaxHitRate;

        // 1단위당 파워 비용 (예산 환산)
        public float HpCost;
        public float DefenseCost;
        public float AttackCost;
        public float AttackSpeedCost;
        public float HitRateCost;

        public float ComputePowerScore(CombatStats stats)
        {
            float hpScore = Mathf.Max(0f, stats.Hp - MinHp) * HpCost;
            float defScore = Mathf.Max(0f, stats.Defense - MinDefense) * DefenseCost;
            float atkScore = Mathf.Max(0f, stats.Attack - MinAttack) * AttackCost;
            float aspdScore = Mathf.Max(0f, stats.AttackSpeed - MinAttackSpeed) * AttackSpeedCost;
            float hitScore = Mathf.Max(0f, stats.HitRate - MinHitRate) * HitRateCost;
            return hpScore + defScore + atkScore + aspdScore + hitScore;
        }
    }

    public static class BalanceConfig
    {
        // 등급별 아이템 스펙 (장착 시 생명체에 가산되는 수치)
        private static readonly GradeLimitSpec[] ItemSpecs = new GradeLimitSpec[]
        {
            // F: 기본 원소 / 초급 아이템
            new GradeLimitSpec
            {
                Grade = GradeType.F, TotalPowerBudget = 45f,
                MinHp = 4f, MaxHp = 24f, HpCost = 0.7f,
                MinDefense = 0f, MaxDefense = 5f, DefenseCost = 3.2f,
                MinAttack = 1f, MaxAttack = 7f, AttackCost = 2.8f,
                MinAttackSpeed = 0.00f, MaxAttackSpeed = 0.14f, AttackSpeedCost = 110f,
                MinHitRate = 0f, MaxHitRate = 4f, HitRateCost = 3.5f
            },
            // E: 1차 합성급
            new GradeLimitSpec
            {
                Grade = GradeType.E, TotalPowerBudget = 75f,
                MinHp = 8f, MaxHp = 42f, HpCost = 0.7f,
                MinDefense = 1f, MaxDefense = 9f, DefenseCost = 3.2f,
                MinAttack = 2f, MaxAttack = 12f, AttackCost = 2.8f,
                MinAttackSpeed = 0.02f, MaxAttackSpeed = 0.22f, AttackSpeedCost = 110f,
                MinHitRate = 1f, MaxHitRate = 6f, HitRateCost = 3.5f
            },
            // D: 희귀
            new GradeLimitSpec
            {
                Grade = GradeType.D, TotalPowerBudget = 115f,
                MinHp = 14f, MaxHp = 65f, HpCost = 0.7f,
                MinDefense = 2f, MaxDefense = 14f, DefenseCost = 3.2f,
                MinAttack = 4f, MaxAttack = 18f, AttackCost = 2.8f,
                MinAttackSpeed = 0.04f, MaxAttackSpeed = 0.30f, AttackSpeedCost = 110f,
                MinHitRate = 1f, MaxHitRate = 8f, HitRateCost = 3.5f
            },
            // C: 정예
            new GradeLimitSpec
            {
                Grade = GradeType.C, TotalPowerBudget = 165f,
                MinHp = 22f, MaxHp = 95f, HpCost = 0.7f,
                MinDefense = 4f, MaxDefense = 20f, DefenseCost = 3.2f,
                MinAttack = 6f, MaxAttack = 26f, AttackCost = 2.8f,
                MinAttackSpeed = 0.06f, MaxAttackSpeed = 0.38f, AttackSpeedCost = 110f,
                MinHitRate = 2f, MaxHitRate = 10f, HitRateCost = 3.5f
            },
            // B: 영웅
            new GradeLimitSpec
            {
                Grade = GradeType.B, TotalPowerBudget = 225f,
                MinHp = 32f, MaxHp = 135f, HpCost = 0.7f,
                MinDefense = 6f, MaxDefense = 28f, DefenseCost = 3.2f,
                MinAttack = 9f, MaxAttack = 36f, AttackCost = 2.8f,
                MinAttackSpeed = 0.08f, MaxAttackSpeed = 0.46f, AttackSpeedCost = 110f,
                MinHitRate = 2f, MaxHitRate = 12f, HitRateCost = 3.5f
            },
            // A: 전설
            new GradeLimitSpec
            {
                Grade = GradeType.A, TotalPowerBudget = 300f,
                MinHp = 45f, MaxHp = 180f, HpCost = 0.7f,
                MinDefense = 8f, MaxDefense = 36f, DefenseCost = 3.2f,
                MinAttack = 12f, MaxAttack = 48f, AttackCost = 2.8f,
                MinAttackSpeed = 0.10f, MaxAttackSpeed = 0.55f, AttackSpeedCost = 110f,
                MinHitRate = 3f, MaxHitRate = 15f, HitRateCost = 3.5f
            },
            // S: 신화
            new GradeLimitSpec
            {
                Grade = GradeType.S, TotalPowerBudget = 390f,
                MinHp = 60f, MaxHp = 235f, HpCost = 0.7f,
                MinDefense = 11f, MaxDefense = 46f, DefenseCost = 3.2f,
                MinAttack = 16f, MaxAttack = 62f, AttackCost = 2.8f,
                MinAttackSpeed = 0.12f, MaxAttackSpeed = 0.65f, AttackSpeedCost = 110f,
                MinHitRate = 4f, MaxHitRate = 18f, HitRateCost = 3.5f
            },
            // SS: 초월
            new GradeLimitSpec
            {
                Grade = GradeType.SS, TotalPowerBudget = 490f,
                MinHp = 80f, MaxHp = 300f, HpCost = 0.7f,
                MinDefense = 15f, MaxDefense = 58f, DefenseCost = 3.2f,
                MinAttack = 22f, MaxAttack = 78f, AttackCost = 2.8f,
                MinAttackSpeed = 0.15f, MaxAttackSpeed = 0.75f, AttackSpeedCost = 110f,
                MinHitRate = 5f, MaxHitRate = 22f, HitRateCost = 3.5f
            }
        };

        // 등급별 생명체 기본 스펙
        private static readonly GradeLimitSpec[] CreatureSpecs = new GradeLimitSpec[]
        {
            new GradeLimitSpec
            {
                Grade = GradeType.F, TotalPowerBudget = 110f,
                MinHp = 70f, MaxHp = 135f, HpCost = 0.65f,
                MinDefense = 2f, MaxDefense = 12f, DefenseCost = 3.0f,
                MinAttack = 8f, MaxAttack = 20f, AttackCost = 2.8f,
                MinAttackSpeed = 0.65f, MaxAttackSpeed = 1.15f, AttackSpeedCost = 70f,
                MinHitRate = 65f, MaxHitRate = 82f, HitRateCost = 1.6f
            },
            new GradeLimitSpec
            {
                Grade = GradeType.E, TotalPowerBudget = 165f,
                MinHp = 100f, MaxHp = 195f, HpCost = 0.65f,
                MinDefense = 4f, MaxDefense = 18f, DefenseCost = 3.0f,
                MinAttack = 12f, MaxAttack = 28f, AttackCost = 2.8f,
                MinAttackSpeed = 0.72f, MaxAttackSpeed = 1.28f, AttackSpeedCost = 70f,
                MinHitRate = 68f, MaxHitRate = 85f, HitRateCost = 1.6f
            },
            new GradeLimitSpec
            {
                Grade = GradeType.D, TotalPowerBudget = 235f,
                MinHp = 140f, MaxHp = 270f, HpCost = 0.65f,
                MinDefense = 7f, MaxDefense = 26f, DefenseCost = 3.0f,
                MinAttack = 17f, MaxAttack = 38f, AttackCost = 2.8f,
                MinAttackSpeed = 0.80f, MaxAttackSpeed = 1.40f, AttackSpeedCost = 70f,
                MinHitRate = 70f, MaxHitRate = 88f, HitRateCost = 1.6f
            },
            new GradeLimitSpec
            {
                Grade = GradeType.C, TotalPowerBudget = 320f,
                MinHp = 190f, MaxHp = 365f, HpCost = 0.65f,
                MinDefense = 11f, MaxDefense = 36f, DefenseCost = 3.0f,
                MinAttack = 23f, MaxAttack = 50f, AttackCost = 2.8f,
                MinAttackSpeed = 0.88f, MaxAttackSpeed = 1.54f, AttackSpeedCost = 70f,
                MinHitRate = 72f, MaxHitRate = 90f, HitRateCost = 1.6f
            },
            new GradeLimitSpec
            {
                Grade = GradeType.B, TotalPowerBudget = 420f,
                MinHp = 250f, MaxHp = 480f, HpCost = 0.65f,
                MinDefense = 16f, MaxDefense = 48f, DefenseCost = 3.0f,
                MinAttack = 30f, MaxAttack = 65f, AttackCost = 2.8f,
                MinAttackSpeed = 0.95f, MaxAttackSpeed = 1.68f, AttackSpeedCost = 70f,
                MinHitRate = 75f, MaxHitRate = 92f, HitRateCost = 1.6f
            },
            new GradeLimitSpec
            {
                Grade = GradeType.A, TotalPowerBudget = 540f,
                MinHp = 325f, MaxHp = 620f, HpCost = 0.65f,
                MinDefense = 22f, MaxDefense = 62f, DefenseCost = 3.0f,
                MinAttack = 39f, MaxAttack = 82f, AttackCost = 2.8f,
                MinAttackSpeed = 1.02f, MaxAttackSpeed = 1.82f, AttackSpeedCost = 70f,
                MinHitRate = 78f, MaxHitRate = 94f, HitRateCost = 1.6f
            },
            new GradeLimitSpec
            {
                Grade = GradeType.S, TotalPowerBudget = 680f,
                MinHp = 415f, MaxHp = 790f, HpCost = 0.65f,
                MinDefense = 29f, MaxDefense = 78f, DefenseCost = 3.0f,
                MinAttack = 49f, MaxAttack = 104f, AttackCost = 2.8f,
                MinAttackSpeed = 1.10f, MaxAttackSpeed = 1.98f, AttackSpeedCost = 70f,
                MinHitRate = 80f, MaxHitRate = 96f, HitRateCost = 1.6f
            },
            new GradeLimitSpec
            {
                Grade = GradeType.SS, TotalPowerBudget = 840f,
                MinHp = 520f, MaxHp = 990f, HpCost = 0.65f,
                MinDefense = 38f, MaxDefense = 96f, DefenseCost = 3.0f,
                MinAttack = 62f, MaxAttack = 128f, AttackCost = 2.8f,
                MinAttackSpeed = 1.20f, MaxAttackSpeed = 2.15f, AttackSpeedCost = 70f,
                MinHitRate = 82f, MaxHitRate = 98f, HitRateCost = 1.6f
            }
        };

        public static GradeLimitSpec GetItemSpec(GradeType grade) => ItemSpecs[Mathf.Clamp((int)grade, 0, ItemSpecs.Length - 1)];
        public static GradeLimitSpec GetCreatureSpec(GradeType grade) => CreatureSpecs[Mathf.Clamp((int)grade, 0, CreatureSpecs.Length - 1)];

        /// <summary>
        /// AI가 현실적 전투력을 고려해 제안한 등급(aiSuggestedGrade)을 존중하되,
        /// 극초반 1회 합성으로 갑자기 S/SS가 나오는 등 비상식적 폭주만 방지합니다.
        /// (예: 진흙/연기/먼지=F 유지, 용암=D, 번개/흑요석/대포=C, 핵/드래곤=B, 태양/블랙홀=A~S)
        /// </summary>
        public static GradeType ResolveRealisticItemGrade(GradeType aiSuggestedGrade, GradeType gradeA, GradeType gradeB, int totalSteps)
        {
            int maxParent = Mathf.Max((int)gradeA, (int)gradeB);
            int suggested = (int)aiSuggestedGrade;

            // 현실적으로 약한 개념(F/E)은 합성 횟수가 많아도 그대로 F/E 유지 (대신 적용력 Lv이 올라감!)
            if (suggested <= maxParent)
            {
                return GradeHelper.Clamp(suggested);
            }

            // 강한 개념(예: 불+흙=용암 D, 구름+불=번개 C)은 현실적 등급을 허용하되,
            // 누적 합성 횟수에 따른 안전한 상한만 설정해 1턴 만에 SS 폭주 방지
            int stepCap = totalSteps switch
            {
                <= 1 => (int)GradeType.D,  // 1회 합성 최대 D (예: 용암)
                <= 3 => (int)GradeType.C,  // 2~3회 최대 C (예: 번개, 흑요석, 대포)
                <= 6 => (int)GradeType.B,  // 4~6회 최대 B (예: 핵폭탄, 플라즈마, 드래곤)
                <= 10 => (int)GradeType.A, // 7~10회 최대 A (예: 태양, 초신성)
                <= 15 => (int)GradeType.S, // 11~15회 최대 S (예: 블랙홀, 은하)
                _ => (int)GradeType.SS     // 16회+ SS 해금 (빅뱅, 우주)
            };

            int hardCap = Mathf.Max(maxParent + 2, stepCap);
            return GradeHelper.Clamp(Mathf.Min(suggested, hardCap));
        }

        /// <summary>
        /// 3개의 재료와 AI의 현실적 강함 판정을 종합해 생명체 등급 결정.
        /// 적용력 Lv.1 원소만 넣으면 F등급 고정, 강력한 재료 + 높은 적용력일수록 상위 등급 해금!
        /// </summary>
        public static GradeType ResolveRealisticCreatureGrade(ItemData[] ingredients, GradeType aiSuggestedGrade)
        {
            if (ingredients == null || ingredients.Length == 0) return GradeType.F;

            int count = 0;
            int maxGrade = 0;
            float applySum = 0f;
            for (int i = 0; i < ingredients.Length; i++)
            {
                var it = ingredients[i];
                if (it == null) continue;
                count++;
                if ((int)it.Grade > maxGrade) maxGrade = (int)it.Grade;
                applySum += it.ApplyPowerLevel;
            }
            if (count == 0) return GradeType.F;

            float avgApply = applySum / count;
            if (avgApply <= 1.2f && maxGrade == 0) return GradeType.F;

            int suggested = (int)aiSuggestedGrade;
            int allowedMax = Mathf.Min(GradeHelper.MaxGradeIndex, maxGrade + (avgApply >= 5f ? 1 : 0));
            return GradeHelper.Clamp(Mathf.Min(suggested, allowedMax));
        }

        /// <summary>
        /// 등급 예산과 개별 상한선을 100% 준수하여 능력치를 배분합니다.
        /// 어떤 경우에도 TotalPowerBudget 및 개별 Max 상한을 초과하지 않습니다.
        /// </summary>
        public static CombatStats AllocateBalancedStats(GradeType grade, StatWeights rawWeights, bool isCreature, int deterministicSeed, out float powerScore, out float maxBudget)
        {
            GradeLimitSpec spec = isCreature ? GetCreatureSpec(grade) : GetItemSpec(grade);
            maxBudget = spec.TotalPowerBudget;

            StatWeights w = rawWeights.Sanitized();
            float sum = w.Hp + w.Defense + w.Attack + w.AttackSpeed + w.HitRate;
            if (sum <= 0.001f)
            {
                w = StatWeights.Balanced;
                sum = 25f;
            }

            // 92% ~ 100% 범위 내 예산 사용 (같은 등급 안에서도 개체차 존재, 단 100% 절대 초과 금지)
            float variance = 0.92f + (Math.Abs(deterministicSeed) % 9) * 0.01f;
            float targetBudget = spec.TotalPowerBudget * Mathf.Clamp(variance, 0.92f, 1.0f);

            float[] weights = { w.Hp, w.Defense, w.Attack, w.AttackSpeed, w.HitRate };
            float[] mins = { spec.MinHp, spec.MinDefense, spec.MinAttack, spec.MinAttackSpeed, spec.MinHitRate };
            float[] maxs = { spec.MaxHp, spec.MaxDefense, spec.MaxAttack, spec.MaxAttackSpeed, spec.MaxHitRate };
            float[] costs = { spec.HpCost, spec.DefenseCost, spec.AttackCost, spec.AttackSpeedCost, spec.HitRateCost };
            float[] values = { mins[0], mins[1], mins[2], mins[3], mins[4] };

            // 반복적 워터필링 배분: 한 능력치가 상한(Max)에 도달하면 남은 예산을 다른 능력치로 재분배
            float remainingBudget = targetBudget;
            for (int iter = 0; iter < 5 && remainingBudget > 0.25f; iter++)
            {
                float activeWeightSum = 0f;
                for (int i = 0; i < 5; i++)
                {
                    if (values[i] < maxs[i] - 0.0001f)
                    {
                        activeWeightSum += weights[i];
                    }
                }
                if (activeWeightSum <= 0.001f) break;

                float spentThisPass = 0f;
                for (int i = 0; i < 5; i++)
                {
                    if (values[i] >= maxs[i] - 0.0001f) continue;

                    float shareBudget = remainingBudget * (weights[i] / activeWeightSum);
                    float maxAddable = maxs[i] - values[i];
                    float desiredAdd = shareBudget / costs[i];
                    float actualAdd = Mathf.Min(maxAddable, desiredAdd);

                    values[i] += actualAdd;
                    spentThisPass += actualAdd * costs[i];
                }

                if (spentThisPass <= 0.01f) break;
                remainingBudget = Mathf.Max(0f, remainingBudget - spentThisPass);
            }

            // 반올림 후 상한선 강제 클램프 + 예산 초과 보정 (절대 기준 초과 방지)
            var result = new CombatStats(
                Mathf.Clamp(Mathf.Floor(values[0]), spec.MinHp, spec.MaxHp),
                Mathf.Clamp(Mathf.Floor(values[1]), spec.MinDefense, spec.MaxDefense),
                Mathf.Clamp(Mathf.Floor(values[2]), spec.MinAttack, spec.MaxAttack),
                Mathf.Clamp((float)Math.Floor(values[3] * 100.0) / 100f, spec.MinAttackSpeed, spec.MaxAttackSpeed),
                Mathf.Clamp((float)Math.Floor(values[4] * 10.0) / 10f, spec.MinHitRate, spec.MaxHitRate)
            );

            // 최종 안전 검증: 혹시라도 부동소수점 오차로 예산을 넘겼다면 미세 삭감
            powerScore = spec.ComputePowerScore(result);
            if (powerScore > spec.TotalPowerBudget)
            {
                float ratio = spec.TotalPowerBudget / powerScore;
                result.Hp = Mathf.Floor(spec.MinHp + (result.Hp - spec.MinHp) * ratio);
                result.Defense = Mathf.Floor(spec.MinDefense + (result.Defense - spec.MinDefense) * ratio);
                result.Attack = Mathf.Floor(spec.MinAttack + (result.Attack - spec.MinAttack) * ratio);
                result.AttackSpeed = (float)Math.Floor((spec.MinAttackSpeed + (result.AttackSpeed - spec.MinAttackSpeed) * ratio) * 100.0) / 100f;
                result.HitRate = (float)Math.Floor((spec.MinHitRate + (result.HitRate - spec.MinHitRate) * ratio) * 10.0) / 10f;
                powerScore = spec.ComputePowerScore(result);
            }

            return result;
        }
    }
}
