using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Mergifence.AI;
using Mergifence.Battle3D;
using Mergifence.Data;
using UnityEngine;

namespace Mergifence.Core
{
    public enum GamePhase
    {
        Preparation,
        Combat,
        GameOver
    }

    /// <summary>
    /// Mergifence 게임 상태 관리자 (v4 — 다수 TABS 유닛 배치 + 적용력 + 무기화/갑옷화 + 3재료 생명체 제작).
    /// </summary>
    public class GameStateManager : MonoBehaviour
    {
        [Header("Wave & Timer Settings")]
        [SerializeField] private float firstWavePrepSeconds = 90f;
        [SerializeField] private float nextWavePrepSeconds = 75f;

        public GamePhase Phase { get; private set; } = GamePhase.Preparation;
        public int CurrentWave { get; private set; } = 1;
        public float PrepTimeRemaining { get; private set; }
        public float PrepTimeTotal { get; private set; }
        public int TotalSyntheses { get; private set; }
        public GradeType HighestGradeFound { get; private set; } = GradeType.F;
        public bool IsSynthesizing { get; private set; }

        // TABS 골드 예산 & 배치된 다수 아군 부대!
        public int StageGoldBudget { get; private set; } = 1000;
        public int SpentGold { get; private set; }
        public int RemainingGold => Mathf.Max(0, StageGoldBudget - SpentGold);
        public IReadOnlyList<PlacedUnitData> PlacedPlayerUnits => _placedPlayerUnits;

        public IReadOnlyList<ItemData> DiscoveredItems => _discoveredItems;
        public IReadOnlyList<CreatureData> Creatures => _creatures;
        public CreatureData SelectedDeployCreature { get; private set; }
        public EnemyData CurrentWaveEnemy { get; private set; }

        public ItemData[] ForgeSlots { get; } = new ItemData[CreatureData.MaxIngredientSlots];

        private readonly List<ItemData> _discoveredItems = new List<ItemData>();
        private readonly Dictionary<string, string> _recipeNameCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<CreatureData> _creatures = new List<CreatureData>();
        private readonly List<PlacedUnitData> _placedPlayerUnits = new List<PlacedUnitData>();

        private LocalAiService _aiService;
        private CombatSimulator _combatSimulator;
        private SoundService _soundService;
        private TabsBattlefield3D _battlefield;

        public event Action OnInventoryChanged;
        public event Action OnForgeSlotsChanged;
        public event Action OnCreaturesChanged;
        public event Action OnPlacementChanged;
        public event Action<SynthesisOutcome> OnSynthesisCompleted;
        public event Action<string> OnStatusMessage;
        public event Action<GamePhase> OnPhaseChanged;
        public event Action<float, float> OnPrepTimerTick;
        public event Action<EnemyData> OnWaveEnemyUpdated;

        public void Initialize(LocalAiService aiService, CombatSimulator combatSimulator, SoundService soundService, TabsBattlefield3D battlefield = null)
        {
            _aiService = aiService;
            _combatSimulator = combatSimulator;
            _soundService = soundService;
            _battlefield = battlefield;

            if (_combatSimulator != null)
            {
                _combatSimulator.SetBattlefield(_battlefield);
                _combatSimulator.OnCombatFinished -= HandleCombatFinished;
                _combatSimulator.OnCombatFinished += HandleCombatFinished;
            }

            StartNewRun();
        }

        public void StartNewRun()
        {
            _discoveredItems.Clear();
            _recipeNameCache.Clear();
            _creatures.Clear();
            _placedPlayerUnits.Clear();
            Array.Clear(ForgeSlots, 0, ForgeSlots.Length);
            SelectedDeployCreature = null;

            CurrentWave = 1;
            TotalSyntheses = 0;
            HighestGradeFound = GradeType.F;
            IsSynthesizing = false;

            SeedBaseElements();
            PrepareWave(1);
        }

        private void SeedBaseElements()
        {
            AddBaseElement("불", "불", "원초의 불꽃 (적용력 Lv.1)", new StatWeights(3f, 2f, 9f, 6f, 5f));
            AddBaseElement("물", "물", "근원의 물결 (적용력 Lv.1)", new StatWeights(8f, 5f, 4f, 5f, 8f));
            AddBaseElement("흙", "흙", "견고한 대지 (적용력 Lv.1)", new StatWeights(8f, 10f, 3f, 2f, 4f));
            AddBaseElement("공기", "공", "자유로운 대기 (적용력 Lv.1)", new StatWeights(3f, 2f, 4f, 10f, 9f));

            OnInventoryChanged?.Invoke();
            OnForgeSlotsChanged?.Invoke();
            OnCreaturesChanged?.Invoke();
        }

        private void AddBaseElement(string name, string badge, string desc, StatWeights weights)
        {
            int seed = FallbackRecipeBook.ComputeStableHash("BASE||" + name);
            CombatStats stats = BalanceConfig.AllocateBalancedStats(GradeType.F, weights, isCreature: false, seed, out float power, out float maxBudget);

            _discoveredItems.Add(new ItemData
            {
                Id = $"elem_{name}_lv1",
                Name = name,
                ShortBadge = badge,
                Description = desc,
                Grade = GradeType.F,
                Role = ItemRole.Essence,
                SynthesisSteps = 0,
                ApplyPowerLevel = 1,
                IsBaseElement = true,
                RecipeSummary = "기본 원소",
                Stats = stats,
                TraitWeights = weights,
                PowerScore = power,
                MaxPowerBudget = maxBudget
            });
        }

        private void PrepareWave(int wave)
        {
            CurrentWave = wave;
            Phase = GamePhase.Preparation;
            PrepTimeTotal = wave == 1 ? firstWavePrepSeconds : nextWavePrepSeconds;
            PrepTimeRemaining = PrepTimeTotal;

            // 문명 단계별 현실적 대규모 적 군단에 맞춰 플레이어 배치 예산 스케일링!
            StageGoldBudget = CombatSimulator.GetStagePlayerGoldBudget(wave);
            RecalculateSpentGold();

            CurrentWaveEnemy = CombatSimulator.GenerateWaveEnemy(wave);
            _battlefield?.ResetToPrepPresentation();
            _battlefield?.SyncBluePlacedUnits(_placedPlayerUnits);
            _battlefield?.SyncRedCivilizationArmy(CurrentWaveEnemy);

            OnWaveEnemyUpdated?.Invoke(CurrentWaveEnemy);
            OnPlacementChanged?.Invoke();
            OnPhaseChanged?.Invoke(Phase);
            OnPrepTimerTick?.Invoke(PrepTimeRemaining, PrepTimeTotal);
            OnStatusMessage?.Invoke($"STAGE {wave} [{CurrentWaveEnemy.FullTitle} {CurrentWaveEnemy.UnitCount}기] 등장! 전장 위에서 합성·생명체 제작 후 블루 진영을 클릭해 배치하세요.");
        }

        private void Update()
        {
            if (Phase != GamePhase.Preparation) return;
            PrepTimeRemaining = Mathf.Max(0f, PrepTimeRemaining - Time.deltaTime);
            OnPrepTimerTick?.Invoke(PrepTimeRemaining, PrepTimeTotal);
            if (PrepTimeRemaining <= 0f)
            {
                StartCombat(forcedByTimer: true);
            }
        }

        // =====================================================================
        // SYNTHESIS + WEAPONIZE + ARMORIZE + APPLYPOWER
        // =====================================================================

        public async Task<SynthesisOutcome> SynthesizeAsync(ItemData a, ItemData b)
        {
            if (Phase != GamePhase.Preparation || a == null || b == null || IsSynthesizing) return null;
            IsSynthesizing = true;
            _soundService?.PlayHold();
            try
            {
                TotalSyntheses++;
                int newSteps = a.SynthesisSteps + b.SynthesisSteps + 1;
                string pairKey = FallbackRecipeBook.MakePairKey(a.Name, b.Name);

                AiDraftResult draft;
                if (_recipeNameCache.TryGetValue(pairKey, out string cachedName))
                {
                    ItemData prev = _discoveredItems.Find(x => x.Name.Equals(cachedName, StringComparison.OrdinalIgnoreCase) && x.Role == ItemRole.Essence);
                    draft = new AiDraftResult
                    {
                        Name = cachedName,
                        Description = $"{a.Name} + {b.Name} (누적 {newSteps}회 합성)",
                        SuggestedGrade = prev != null ? prev.Grade : GradeType.F,
                        Weights = prev != null ? prev.TraitWeights : StatWeights.Balanced,
                        FromAi = false,
                        ElapsedSeconds = 0.01f
                    };
                }
                else
                {
                    draft = _aiService != null
                        ? await _aiService.SynthesizeItemAsync(a, b)
                        : FallbackRecipeBook.GetFallbackItem(a, b);
                    _recipeNameCache[pairKey] = draft.Name;
                }

                return RegisterOrUpgradeItem(draft, ItemRole.Essence, newSteps, $"{a.Name} + {b.Name}", a.Grade, b.Grade);
            }
            finally
            {
                IsSynthesizing = false;
                _soundService?.StopHold();
            }
        }

        public async Task<SynthesisOutcome> WeaponizeItemAsync(ItemData source)
        {
            if (Phase != GamePhase.Preparation || source == null || IsSynthesizing) return null;
            IsSynthesizing = true;
            _soundService?.PlayHold();
            try
            {
                TotalSyntheses++;
                int newSteps = source.SynthesisSteps + 1;
                AiDraftResult draft = _aiService != null
                    ? await _aiService.WeaponizeItemAsync(source)
                    : FallbackRecipeBook.GetFallbackWeaponize(source);
                return RegisterOrUpgradeItem(draft, ItemRole.Weapon, newSteps, $"무기화({source.Name})", source.Grade, source.Grade);
            }
            finally { IsSynthesizing = false; _soundService?.StopHold(); }
        }

        public async Task<SynthesisOutcome> ArmorizeItemAsync(ItemData source)
        {
            if (Phase != GamePhase.Preparation || source == null || IsSynthesizing) return null;
            IsSynthesizing = true;
            _soundService?.PlayHold();
            try
            {
                TotalSyntheses++;
                int newSteps = source.SynthesisSteps + 1;
                AiDraftResult draft = _aiService != null
                    ? await _aiService.ArmorizeItemAsync(source)
                    : FallbackRecipeBook.GetFallbackArmorize(source);
                return RegisterOrUpgradeItem(draft, ItemRole.Armor, newSteps, $"갑옷화({source.Name})", source.Grade, source.Grade);
            }
            finally { IsSynthesizing = false; _soundService?.StopHold(); }
        }

        private SynthesisOutcome RegisterOrUpgradeItem(
            AiDraftResult draft, ItemRole role, int totalSteps, string recipeSummary, GradeType gradeA, GradeType gradeB)
        {
            int applyLv = ApplyPowerHelper.ComputeApplyLevel(totalSteps);
            int seed = FallbackRecipeBook.ComputeStableHash($"{role}||{draft.Name}||{totalSteps}");
            GradeType grade = BalanceConfig.ResolveRealisticItemGrade(draft.SuggestedGrade, gradeA, gradeB, totalSteps);
            CombatStats stats = BalanceConfig.AllocateBalancedStats(grade, draft.Weights, isCreature: false, seed, out float power, out float maxBudget);

            ItemData existing = _discoveredItems.Find(x => x.Name.Equals(draft.Name, StringComparison.OrdinalIgnoreCase) && x.Role == role);
            bool isNew = existing == null;
            bool isUpgrade = false;
            ItemData resultItem;

            if (existing != null)
            {
                if (totalSteps > existing.SynthesisSteps)
                {
                    existing.SynthesisSteps = totalSteps;
                    existing.ApplyPowerLevel = applyLv;
                    if ((int)grade > (int)existing.Grade)
                    {
                        existing.Grade = grade;
                        existing.Stats = stats;
                        existing.PowerScore = power;
                        existing.MaxPowerBudget = maxBudget;
                    }
                    existing.RecipeSummary = recipeSummary;
                    isUpgrade = true;
                }
                resultItem = existing;
            }
            else
            {
                resultItem = new ItemData
                {
                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Name = draft.Name,
                    ShortBadge = role == ItemRole.Weapon ? "무기" : role == ItemRole.Armor ? "갑옷" : (draft.Name.Length > 0 ? draft.Name.Substring(0, 1) : "템"),
                    Description = draft.Description,
                    Grade = grade,
                    Role = role,
                    SynthesisSteps = totalSteps,
                    ApplyPowerLevel = applyLv,
                    IsBaseElement = false,
                    RecipeSummary = recipeSummary,
                    Stats = stats,
                    TraitWeights = draft.Weights.Sanitized(),
                    PowerScore = power,
                    MaxPowerBudget = maxBudget
                };
                _discoveredItems.Add(resultItem);
            }

            if ((int)resultItem.Grade > (int)HighestGradeFound) HighestGradeFound = resultItem.Grade;
            _soundService?.PlaySpawn();
            OnInventoryChanged?.Invoke();

            var outcome = new SynthesisOutcome
            {
                IsCreature = false,
                IsNewDiscovery = isNew,
                IsApplyPowerUpgrade = isUpgrade,
                GeneratedByAi = draft.FromAi,
                ElapsedSeconds = draft.ElapsedSeconds,
                Item = resultItem,
                SourceSummary = recipeSummary
            };
            OnSynthesisCompleted?.Invoke(outcome);

            string speedTxt = draft.ElapsedSeconds > 0.02f ? $" ({draft.ElapsedSeconds:0.00}초)" : "";
            OnStatusMessage?.Invoke(isUpgrade
                ? $"적용력 강화! [{GradeHelper.GetCode(resultItem.Grade)}] {resultItem.DisplayTitle} -> Lv.{resultItem.ApplyPowerLevel}({resultItem.ExpressionPercent}%){speedTxt}"
                : $"연성 완료: [{GradeHelper.GetCode(resultItem.Grade)}] {resultItem.DisplayTitle} · 적용력 Lv.{resultItem.ApplyPowerLevel}{speedTxt}");
            return outcome;
        }

        // =====================================================================
        // 3-INGREDIENT CREATURE FORGE & MULTI-UNIT BLUE DEPLOYMENT
        // =====================================================================

        public void SetForgeSlot(int slotIndex, ItemData item)
        {
            if (Phase != GamePhase.Preparation || slotIndex < 0 || slotIndex >= ForgeSlots.Length) return;
            ForgeSlots[slotIndex] = item;
            _soundService?.PlayClick();
            OnForgeSlotsChanged?.Invoke();
        }

        public bool AddToNextForgeSlot(ItemData item)
        {
            if (Phase != GamePhase.Preparation || item == null) return false;
            int target = -1;
            for (int i = 0; i < ForgeSlots.Length; i++) if (ForgeSlots[i] == null) { target = i; break; }
            if (target < 0) target = 0;
            SetForgeSlot(target, item);
            OnStatusMessage?.Invoke($"생명체 제작 슬롯 {target + 1}에 '{item.DisplayTitle} (Lv.{item.ApplyPowerLevel})' 투입!");
            return true;
        }

        public void ClearForgeSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= ForgeSlots.Length) return;
            ForgeSlots[slotIndex] = null;
            OnForgeSlotsChanged?.Invoke();
        }

        public int FilledForgeSlotCount
        {
            get { int c = 0; for (int i = 0; i < ForgeSlots.Length; i++) if (ForgeSlots[i] != null) c++; return c; }
        }

        public Task<SynthesisOutcome> ForgeCreatureFromSlotsAsync()
        {
            var list = new List<ItemData>(CreatureData.MaxIngredientSlots);
            for (int i = 0; i < ForgeSlots.Length; i++)
                if (ForgeSlots[i] != null) list.Add(ForgeSlots[i]);
            return ForgeCreatureFromItemsAsync(list);
        }

        public async Task<SynthesisOutcome> ForgeCreatureFromItemsAsync(IReadOnlyList<ItemData> selectedItems)
        {
            if (Phase != GamePhase.Preparation || IsSynthesizing) return null;
            if (selectedItems == null || selectedItems.Count == 0)
            {
                OnStatusMessage?.Invoke("생명체화할 아이템을 1~3개 선택해주세요!");
                return null;
            }
            if (selectedItems.Count > CreatureData.MaxIngredientSlots)
            {
                OnStatusMessage?.Invoke("생명체화는 아이템 3개 이하로만 가능합니다.");
                return null;
            }

            IsSynthesizing = true;
            _soundService?.PlayHold();
            try
            {
                TotalSyntheses++;
                var snapshot = new ItemData[CreatureData.MaxIngredientSlots];
                var summaryList = new List<string>();
                float intensitySum = 0f;
                int count = 0;

                for (int i = 0; i < selectedItems.Count && i < CreatureData.MaxIngredientSlots; i++)
                {
                    snapshot[i] = selectedItems[i];
                    if (snapshot[i] != null)
                    {
                        summaryList.Add($"{snapshot[i].DisplayTitle}(Lv.{snapshot[i].ApplyPowerLevel})");
                        intensitySum += snapshot[i].ExpressionRatio;
                        count++;
                    }
                }
                if (count == 0) return null;
                float avgIntensity = intensitySum / count;

                AiDraftResult draft = _aiService != null
                    ? await _aiService.ForgeCreatureFromIngredientsAsync(snapshot)
                    : FallbackRecipeBook.GetFallbackCreatureFromIngredients(snapshot);

                int seed = FallbackRecipeBook.ComputeStableHash($"FORGE3||{string.Join("+", summaryList)}||{draft.Name}||{_creatures.Count}");
                GradeType grade = BalanceConfig.ResolveRealisticCreatureGrade(snapshot, draft.SuggestedGrade);
                CombatStats finalStats = BalanceConfig.AllocateBalancedStats(grade, draft.Weights, isCreature: true, seed, out float power, out float maxBudget);

                var creature = new CreatureData
                {
                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Name = draft.Name,
                    Description = draft.Description,
                    IngredientSummaries = summaryList.ToArray(),
                    AverageApplyIntensity = avgIntensity,
                    Grade = grade,
                    DeployCost = ApplyPowerHelper.GetDeployCost(grade),
                    Stats = finalStats,
                    Appearance = draft.Appearance.Sanitized(finalStats.AttackSpeed, avgIntensity),
                    PowerScore = power,
                    MaxPowerBudget = maxBudget
                };

                _creatures.Insert(0, creature);
                SelectedDeployCreature = creature;
                if ((int)grade > (int)HighestGradeFound) HighestGradeFound = grade;

                _soundService?.PlaySpawn();
                OnCreaturesChanged?.Invoke();

                var outcome = new SynthesisOutcome
                {
                    IsCreature = true,
                    IsNewDiscovery = true,
                    GeneratedByAi = draft.FromAi,
                    ElapsedSeconds = draft.ElapsedSeconds,
                    Creature = creature,
                    SourceSummary = string.Join(" + ", summaryList)
                };
                OnSynthesisCompleted?.Invoke(outcome);
                string speedTxt = draft.ElapsedSeconds > 0.02f ? $" ({draft.ElapsedSeconds:0.00}초)" : "";
                OnStatusMessage?.Invoke($"생명체화 완료! [{GradeHelper.GetCode(grade)}] {creature.Name} ({creature.DeployCost}G){speedTxt} — 초록 들판 왼쪽을 클릭해 직접 배치하세요.");
                return outcome;
            }
            finally { IsSynthesizing = false; _soundService?.StopHold(); }
        }

        public bool CanDeleteSelection(IReadOnlyCollection<ItemData> items, IReadOnlyCollection<CreatureData> creatures)
        {
            if (creatures != null && creatures.Count > 0) return true;
            if (items != null)
            {
                foreach (var it in items)
                    if (it != null && !it.IsBaseElement) return true;
            }
            return false;
        }

        public int DeleteSelection(IReadOnlyCollection<ItemData> items, IReadOnlyCollection<CreatureData> creatures)
        {
            if (Phase != GamePhase.Preparation) return 0;

            int removedCount = 0;
            bool protectedBaseSkipped = false;
            bool forgeChanged = false;
            bool placementChanged = false;

            if (items != null && items.Count > 0)
            {
                foreach (var it in items)
                {
                    if (it == null) continue;
                    if (it.IsBaseElement)
                    {
                        protectedBaseSkipped = true;
                        continue;
                    }
                    if (_discoveredItems.Remove(it))
                    {
                        removedCount++;
                        for (int s = 0; s < ForgeSlots.Length; s++)
                        {
                            if (ForgeSlots[s] == it) { ForgeSlots[s] = null; forgeChanged = true; }
                        }
                    }
                }
            }

            if (creatures != null && creatures.Count > 0)
            {
                foreach (var c in creatures)
                {
                    if (c == null) continue;
                    if (_creatures.Remove(c))
                    {
                        removedCount++;
                        if (SelectedDeployCreature == c) SelectedDeployCreature = _creatures.Count > 0 ? _creatures[0] : null;
                        int removedPlaced = _placedPlayerUnits.RemoveAll(p => p.Creature == c);
                        if (removedPlaced > 0) placementChanged = true;
                    }
                }
            }

            if (placementChanged)
            {
                RecalculateSpentGold();
                _battlefield?.SyncBluePlacedUnits(_placedPlayerUnits);
                OnPlacementChanged?.Invoke();
            }
            if (forgeChanged) OnForgeSlotsChanged?.Invoke();

            if (removedCount > 0)
            {
                _soundService?.PlayClick();
                OnInventoryChanged?.Invoke();
                OnCreaturesChanged?.Invoke();
                OnStatusMessage?.Invoke(protectedBaseSkipped
                    ? $"{removedCount}개 삭제 완료 (기본 4원소는 유지됨)"
                    : $"{removedCount}개 항목을 삭제했습니다.");
            }
            else if (protectedBaseSkipped)
            {
                OnStatusMessage?.Invoke("기본 4원소(불/물/흙/공기)는 삭제할 수 없습니다.");
            }

            return removedCount;
        }

        public void SelectDeployCreature(CreatureData creature)
        {
            if (creature == null) return;
            SelectedDeployCreature = creature;
            _soundService?.PlayClick();
            OnCreaturesChanged?.Invoke();
            OnStatusMessage?.Invoke($"배치 유닛 선택: [{GradeHelper.GetCode(creature.Grade)}] {creature.Name} ({creature.DeployCost}G) — 왼쪽 블루 진영 클릭으로 배치, 우클릭으로 제거!");
        }

        public bool TryPlaceCreatureOnField(CreatureData creature, Vector3 worldPos)
        {
            if (Phase != GamePhase.Preparation || creature == null) return false;
            if (_placedPlayerUnits.Count >= 80)
            {
                OnStatusMessage?.Invoke("최대 배치 가능 유닛(80기)에 도달했습니다.");
                return false;
            }
            if (RemainingGold < creature.DeployCost)
            {
                OnStatusMessage?.Invoke($"골드 부족! 필요: {creature.DeployCost}G / 남은 골드: {RemainingGold}G");
                return false;
            }

            Vector3 clamped = new Vector3(
                Mathf.Clamp(worldPos.x, TabsBattlefield3D.BlueMinX, TabsBattlefield3D.BlueMaxX),
                0f,
                Mathf.Clamp(worldPos.z, TabsBattlefield3D.FieldMinZ, TabsBattlefield3D.FieldMaxZ));

            _placedPlayerUnits.Add(new PlacedUnitData
            {
                InstanceId = Guid.NewGuid().ToString("N").Substring(0, 8),
                Creature = creature,
                WorldPosition = clamped
            });
            RecalculateSpentGold();
            _battlefield?.SyncBluePlacedUnits(_placedPlayerUnits);
            _soundService?.PlayClick();
            OnPlacementChanged?.Invoke();
            return true;
        }

        public void RemovePlacedUnitAt(int index)
        {
            if (Phase != GamePhase.Preparation || index < 0 || index >= _placedPlayerUnits.Count) return;
            _placedPlayerUnits.RemoveAt(index);
            RecalculateSpentGold();
            _battlefield?.SyncBluePlacedUnits(_placedPlayerUnits);
            _soundService?.PlayClick();
            OnPlacementChanged?.Invoke();
        }

        public void ClearAllPlacedUnits()
        {
            if (Phase != GamePhase.Preparation) return;
            _placedPlayerUnits.Clear();
            RecalculateSpentGold();
            _battlefield?.SyncBluePlacedUnits(_placedPlayerUnits);
            _soundService?.PlayClick();
            OnPlacementChanged?.Invoke();
            OnStatusMessage?.Invoke("배치된 모든 아군 유닛을 초기화했습니다.");
        }

        private void RecalculateSpentGold()
        {
            int sum = 0;
            for (int i = 0; i < _placedPlayerUnits.Count; i++)
                if (_placedPlayerUnits[i]?.Creature != null) sum += _placedPlayerUnits[i].Creature.DeployCost;
            SpentGold = sum;
        }

        public void StartCombat(bool forcedByTimer)
        {
            if (Phase != GamePhase.Preparation) return;

            // 배치된 유닛이 없으면 선택된 생명체(없으면 원시 영혼 3기) 자동 긴급 배치
            if (_placedPlayerUnits.Count == 0)
            {
                CreatureData fallbackUnit = SelectedDeployCreature;
                if (fallbackUnit == null)
                {
                    int seed = FallbackRecipeBook.ComputeStableHash("EMERGENCY_" + CurrentWave);
                    CombatStats st = BalanceConfig.AllocateBalancedStats(GradeType.F, StatWeights.Balanced, isCreature: true, seed, out float p, out float mb);
                    fallbackUnit = new CreatureData
                    {
                        Id = "emergency_" + CurrentWave,
                        Name = "원시 영혼",
                        Description = "긴급 소환된 기본 생명체",
                        IngredientSummaries = new[] { "생명력" },
                        AverageApplyIntensity = 0.20f,
                        Grade = GradeType.F,
                        DeployCost = ApplyPowerHelper.GetDeployCost(GradeType.F),
                        Stats = st,
                        Appearance = new CreatureAppearance
                        {
                            Body = BodyPreset.Human, Head = HeadPreset.Round, Scale = 0.90f, Width = 0.94f,
                            Outfit = OutfitPreset.Tunic, Weapon = WeaponPreset.Fists, Offhand = OffhandPreset.None,
                            Headgear = HeadgearPreset.None, Back = BackPreset.None, Aura = AuraPreset.None,
                            ApplyIntensity = 0.20f, PrimaryColorHex = "#4f8df5", SecondaryColorHex = "#244780", AccentColorHex = "#b8d9ff"
                        }.Sanitized(st.AttackSpeed, 0.20f),
                        PowerScore = p,
                        MaxPowerBudget = mb
                    };
                    _creatures.Insert(0, fallbackUnit);
                    SelectedDeployCreature = fallbackUnit;
                    OnCreaturesChanged?.Invoke();
                }

                for (int i = 0; i < 3 && RemainingGold >= fallbackUnit.DeployCost; i++)
                {
                    TryPlaceCreatureOnField(fallbackUnit, new Vector3(-4.6f, 0f, (i - 1) * 2.2f));
                }
            }

            Phase = GamePhase.Combat;
            OnPhaseChanged?.Invoke(Phase);
            OnStatusMessage?.Invoke(forcedByTimer ? "시간 만료! 강제 TABS 부대 전투 개시!" : "TABS 부대 전투 개시!");
            _combatSimulator?.BeginArmyBattle(_placedPlayerUnits, CurrentWaveEnemy, forcedByTimer);
        }

        private void HandleCombatFinished(bool playerWon)
        {
            string civTitle = CurrentWaveEnemy != null ? CurrentWaveEnemy.FullTitle : $"STAGE {CurrentWave}";
            if (playerWon)
            {
                OnStatusMessage?.Invoke($"{civTitle} 정복 완료! 다음 문명에 대비해 부대를 확장하세요.");
            }
            else
            {
                Phase = GamePhase.GameOver;
                OnPhaseChanged?.Invoke(Phase);
                OnStatusMessage?.Invoke($"{civTitle}에게 패배했습니다.");
            }
        }

        public void AdvanceToNextWave()
        {
            if (Phase != GamePhase.Combat) return;
            PrepareWave(CurrentWave + 1);
        }
    }
}
