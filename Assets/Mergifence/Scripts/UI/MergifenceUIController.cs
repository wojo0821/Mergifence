using System;
using System.Collections.Generic;
using System.Linq;
using Mergifence.AI;
using Mergifence.Battle3D;
using Mergifence.Core;
using Mergifence.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Mergifence.UI
{
    /// <summary>
    /// 전장(제작칸) 다중 선택 + 통일된 다크-올리브 윈도우 스타일 우클릭 메뉴 +
    /// Ctrl 빨간 삭제 모드(빨간 테두리/커서 + Ctrl+클릭/드래그 일괄 삭제) +
    /// 리사이즈 가능한 중앙 5탭 인벤토리(숫자키 1~5) 컨트롤러.
    /// </summary>
    public class MergifenceUIController : MonoBehaviour
    {
        private enum InventoryTab { All = 1, Creatures = 2, Items = 3, Weapons = 4, Armors = 5 }

        private UIDocument _document;
        private GameStateManager _state;
        private CombatSimulator _combat;
        private LocalAiService _ai;
        private SoundService _sound;
        private TabsBattlefield3D _battlefield;
        private SynthesisCanvasController _canvasController;

        private VisualElement _root;

        // Top Minimal HUD
        private Label _aiStatusPill, _hudBlueSummary;
        private Label _opponentTitle, _hudEnemyGrade, _combatCountLabel, _timerValue;
        private VisualElement _combatHpRow, _hudPlayerHpFill, _hudEnemyHpFill;
        private Button _btnStartCombat, _btnSpeedToggle;
        private Button _btnClearUnits, _btnClearCanvas, _btnToggleCiv, _btnResetCam, _btnMute, _btnHelp;

        // Battlefield & Civ Drawer
        private VisualElement _arenaViewport, _arenaClickSurface, _ctrlDeleteFrame;
        private VisualElement _civFloatCard;
        private Button _btnCloseCiv;
        private Label _synthBusyText;
        private ScrollView _civRoadmap, _combatLog;
        private VisualElement _floatingPopups, _battleResultCard;
        private Label _resultTitle, _resultSub;
        private Button _btnNextWave, _btnRestartGame;

        // Resizable 5-Tab Bottom Inventory
        private Button _tabAll, _tabCreatures, _tabItems, _tabWeapons, _tabArmors;
        private Label _statusMessage, _selectionBadge;
        private VisualElement _inventoryStripShell, _inventoryResizeHandle;
        private ScrollView _inventoryStrip;

        // Marquee, Ctrl Red Cursor, Drag Ghost & Unified Context Menu
        private VisualElement _dragGhostLayer, _marqueeBox, _ctrlCursorRing;
        private VisualElement _contextMenuBackdrop, _invContextMenu;
        private Label _ctxHeader;
        private Button _ctxBtnCreatureize, _ctxBtnWeaponize, _ctxBtnArmorize, _ctxBtnDelete;
        private VisualElement _helpOverlay;
        private Button _btnCloseHelp;
        private Label _dragGhost;

        private InventoryTab _currentTab = InventoryTab.All;
        private ItemData _selectedInventoryItem;
        private readonly Dictionary<ItemData, VisualElement> _itemTileMap = new Dictionary<ItemData, VisualElement>();
        private readonly Dictionary<CreatureData, VisualElement> _unitTileMap = new Dictionary<CreatureData, VisualElement>();

        // Middle-mouse camera pan state
        private bool _isMiddlePanning;
        private int _panPointerId = -1;
        private Vector2 _lastPanPos;

        // Inventory height resize state
        private bool _isResizingInventory;
        private int _resizePointerId = -1;
        private float _resizeStartY;
        private float _resizeStartHeight;

        // Battlefield (Crafting Workspace) Marquee Selection & Ctrl-Delete State
        private bool _isArenaLeftDown;
        private bool _isArenaMarqueeActive;
        private bool _arenaMarqueeIsDelete;
        private int _arenaDragPointerId = -1;
        private Vector2 _arenaDragStartPos;
        private bool _ctrlHeld;
        private Vector2 _lastPointerPanelPos;
        private bool _pointerInsideRoot;

        public void Bind(
            UIDocument doc, GameStateManager state, CombatSimulator combat,
            LocalAiService ai, SoundService sound, TabsBattlefield3D battlefield)
        {
            _document = doc;
            _state = state;
            _combat = combat;
            _ai = ai;
            _sound = sound;
            _battlefield = battlefield;

            if (_document == null || _document.rootVisualElement == null)
            {
                Debug.LogError("[MergifenceUIController] UIDocument가 연결되지 않았습니다.");
                return;
            }

            _root = _document.rootVisualElement;
            _root.style.flexGrow = 1f;
            _root.style.width = Length.Percent(100f);
            _root.style.height = Length.Percent(100f);
            QueryElements();
            SetupBattlefieldSynthesis();
            SetupCameraMarqueeAndPlacementInput();
            SetupInventoryResizeHandle();
            SetupContextMenu();
            WireButtons();
            WireEvents();
            RefreshAllUI();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || _state == null) return;

            bool prep = _state.Phase == GamePhase.Preparation;
            bool ctrlNow = prep && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
            if (ctrlNow != _ctrlHeld)
            {
                _ctrlHeld = ctrlNow;
                ApplyCtrlDeleteVisuals(_ctrlHeld);
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                CloseContextMenu();
                _helpOverlay?.AddToClassList("hidden");
                _canvasController?.ClearSelection();
                return;
            }

            if (!prep) return;

            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SwitchInventoryTab(InventoryTab.All);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SwitchInventoryTab(InventoryTab.Creatures);
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SwitchInventoryTab(InventoryTab.Items);
            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SwitchInventoryTab(InventoryTab.Weapons);
            else if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) SwitchInventoryTab(InventoryTab.Armors);
        }

        private void ApplyCtrlDeleteVisuals(bool active)
        {
            _canvasController?.SetCtrlDeleteMode(active);
            _ctrlDeleteFrame?.EnableInClassList("hidden", !active);

            if (active && _pointerInsideRoot)
            {
                _ctrlCursorRing?.RemoveFromClassList("hidden");
                PositionCtrlCursor(_lastPointerPanelPos);
                _battlefield?.UpdatePlacementCursor(false, Vector3.zero);
            }
            else
            {
                _ctrlCursorRing?.AddToClassList("hidden");
            }

            if (_isArenaMarqueeActive)
            {
                _arenaMarqueeIsDelete = active;
                _marqueeBox?.EnableInClassList("marquee-box-delete", active);
            }
        }

        private void PositionCtrlCursor(Vector2 panelPos)
        {
            if (_ctrlCursorRing == null || _dragGhostLayer == null) return;
            Vector2 lp = _dragGhostLayer.WorldToLocal(panelPos);
            _ctrlCursorRing.style.left = lp.x - 13f;
            _ctrlCursorRing.style.top = lp.y - 13f;
        }

        private void QueryElements()
        {
            _aiStatusPill = _root.Q<Label>("ai-status-pill");
            _hudBlueSummary = _root.Q<Label>("hud-blue-summary");
            _opponentTitle = _root.Q<Label>("opponent-title");
            _hudEnemyGrade = _root.Q<Label>("hud-enemy-grade");
            _combatHpRow = _root.Q<VisualElement>("combat-hp-row");
            _hudPlayerHpFill = _root.Q<VisualElement>("hud-player-hp-fill");
            _combatCountLabel = _root.Q<Label>("combat-count-label");
            _hudEnemyHpFill = _root.Q<VisualElement>("hud-enemy-hp-fill");
            _timerValue = _root.Q<Label>("timer-value");
            _btnStartCombat = _root.Q<Button>("btn-start-combat");
            _btnSpeedToggle = _root.Q<Button>("btn-speed-toggle");

            _btnClearUnits = _root.Q<Button>("btn-clear-units");
            _btnClearCanvas = _root.Q<Button>("btn-clear-canvas");
            _btnToggleCiv = _root.Q<Button>("btn-toggle-civ");
            _btnResetCam = _root.Q<Button>("btn-reset-cam");
            _btnMute = _root.Q<Button>("btn-mute");
            _btnHelp = _root.Q<Button>("btn-help");

            _arenaViewport = _root.Q<VisualElement>("arena-viewport");
            _arenaClickSurface = _root.Q<VisualElement>("arena-click-surface");
            _ctrlDeleteFrame = _root.Q<VisualElement>("ctrl-delete-frame");
            _civFloatCard = _root.Q<VisualElement>("civ-float-card");
            _btnCloseCiv = _root.Q<Button>("btn-close-civ");
            _synthBusyText = _root.Q<Label>("synth-busy-text");

            _civRoadmap = _root.Q<ScrollView>("civ-roadmap");
            _combatLog = _root.Q<ScrollView>("combat-log");
            _floatingPopups = _root.Q<VisualElement>("floating-popups");
            _battleResultCard = _root.Q<VisualElement>("battle-result-card");
            _resultTitle = _root.Q<Label>("result-title");
            _resultSub = _root.Q<Label>("result-sub");
            _btnNextWave = _root.Q<Button>("btn-next-wave");
            _btnRestartGame = _root.Q<Button>("btn-restart-game");

            _tabAll = _root.Q<Button>("tab-all");
            _tabCreatures = _root.Q<Button>("tab-creatures");
            _tabItems = _root.Q<Button>("tab-items");
            _tabWeapons = _root.Q<Button>("tab-weapons");
            _tabArmors = _root.Q<Button>("tab-armors");

            _statusMessage = _root.Q<Label>("status-message");
            _selectionBadge = _root.Q<Label>("selection-badge");
            _inventoryStripShell = _root.Q<VisualElement>("inventory-strip-shell");
            _inventoryResizeHandle = _root.Q<VisualElement>("inventory-resize-handle");
            _inventoryStrip = _root.Q<ScrollView>("inventory-strip");

            _dragGhostLayer = _root.Q<VisualElement>("drag-ghost-layer");
            _marqueeBox = _root.Q<VisualElement>("marquee-box");
            _ctrlCursorRing = _root.Q<VisualElement>("ctrl-cursor-ring");

            _contextMenuBackdrop = _root.Q<VisualElement>("context-menu-backdrop");
            _invContextMenu = _root.Q<VisualElement>("inv-context-menu");
            _ctxHeader = _root.Q<Label>("ctx-header");
            _ctxBtnCreatureize = _root.Q<Button>("ctx-btn-creatureize");
            _ctxBtnWeaponize = _root.Q<Button>("ctx-btn-weaponize");
            _ctxBtnArmorize = _root.Q<Button>("ctx-btn-armorize");
            _ctxBtnDelete = _root.Q<Button>("ctx-btn-delete");

            _helpOverlay = _root.Q<VisualElement>("help-overlay");
            _btnCloseHelp = _root.Q<Button>("btn-close-help");
        }

        private void SetupBattlefieldSynthesis()
        {
            var canvas = _root.Q<VisualElement>("synthesis-canvas");
            var busyBadge = _root.Q<VisualElement>("synth-busy-badge");

            _canvasController = new SynthesisCanvasController(canvas, busyBadge);
            _canvasController.OnChipSelected += SelectInventoryItemInPlace;
            _canvasController.OnSelectionContextMenuRequested += OpenContextMenuAt;
            _canvasController.OnSelectionCountChanged += UpdateSelectionBadge;
            _canvasController.OnChipsDeleted += count =>
            {
                _sound?.PlayClick();
                SetStatusMessage($"전장 칩 {count}개를 삭제했습니다.");
            };
            _canvasController.OnOverlapCombineRequested += (a, b, mergePos) =>
            {
                _ = RunSynthesizeAsync(a, b, mergePos);
            };
        }

        private void SetupCameraMarqueeAndPlacementInput()
        {
            // 전역 마우스 추적 (Ctrl 빨간 커서 링용)
            _root.RegisterCallback<PointerMoveEvent>(evt =>
            {
                _pointerInsideRoot = true;
                _lastPointerPanelPos = evt.position;
                if (_ctrlHeld)
                {
                    _ctrlCursorRing?.RemoveFromClassList("hidden");
                    PositionCtrlCursor(evt.position);
                }
            }, TrickleDown.TrickleDown);

            // 마우스 휠 클릭(button == 2) 드래그 카메라 이동 & 스크롤 줌
            _arenaViewport.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 2 || _battlefield == null) return;
                CloseContextMenu();
                _isMiddlePanning = true;
                _panPointerId = evt.pointerId;
                _lastPanPos = evt.position;
                _arenaViewport.CapturePointer(evt.pointerId);
                _battlefield.UpdatePlacementCursor(false, Vector3.zero);
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);

            _arenaViewport.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_isMiddlePanning || evt.pointerId != _panPointerId || _battlefield == null) return;
                Vector2 delta = (Vector2)evt.position - _lastPanPos;
                _lastPanPos = evt.position;
                _battlefield.PanCameraByScreenDelta(delta);
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);

            _arenaViewport.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isMiddlePanning || evt.pointerId != _panPointerId) return;
                if (_arenaViewport.HasPointerCapture(evt.pointerId)) _arenaViewport.ReleasePointer(evt.pointerId);
                _isMiddlePanning = false;
                _panPointerId = -1;
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);

            _arenaViewport.RegisterCallback<PointerCancelEvent>(_ =>
            {
                _isMiddlePanning = false;
                _panPointerId = -1;
            });

            _arenaViewport.RegisterCallback<WheelEvent>(evt =>
            {
                if (_battlefield == null) return;
                if (!_civFloatCard.ClassListContains("hidden") && _civFloatCard.worldBound.Contains(evt.mousePosition)) return;
                _battlefield.ZoomCamera(evt.delta.y);
                evt.StopPropagation();
            });

            // 전장(제작칸) 포인터 다운:
            // - 우클릭: 선택된 칩이 있으면 컨텍스트 메뉴 / 없으면 배치된 블루 유닛 제거
            // - 좌클릭: 드래그 시작 시 마퀴 다중선택(Ctrl 누르면 빨간 삭제 드래그!), 단순 클릭 시 블루 진영 생명체 배치(Ctrl이면 유닛 삭제!)
            _arenaClickSurface.RegisterCallback<PointerDownEvent>(evt =>
            {
                CloseContextMenu();
                if (_isMiddlePanning || _state.Phase != GamePhase.Preparation || _battlefield == null) return;

                if (evt.button == 1)
                {
                    if (_canvasController.SelectedCount > 0)
                    {
                        OpenContextMenuAt(evt.position);
                        evt.StopPropagation();
                        return;
                    }

                    Vector2 panelSize = new Vector2(_root.resolvedStyle.width, _root.resolvedStyle.height);
                    if (_battlefield.TryRaycastGroundFromPanel(evt.position, panelSize, out Vector3 worldPt, out _))
                    {
                        int hitIdx = _battlefield.FindBlueUnitIndexNear(worldPt);
                        if (hitIdx >= 0) _state.RemovePlacedUnitAt(hitIdx);
                    }
                    return;
                }

                if (evt.button != 0) return;

                _isArenaLeftDown = true;
                _isArenaMarqueeActive = false;
                _arenaMarqueeIsDelete = _ctrlHeld || evt.ctrlKey;
                _arenaDragPointerId = evt.pointerId;
                _arenaDragStartPos = evt.position;
                _arenaClickSurface.CapturePointer(evt.pointerId);
            });

            _arenaClickSurface.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (_isMiddlePanning || _state.Phase != GamePhase.Preparation || _battlefield == null)
                {
                    _battlefield?.UpdatePlacementCursor(false, Vector3.zero);
                    return;
                }

                if (_isArenaLeftDown && evt.pointerId == _arenaDragPointerId)
                {
                    if (!_isArenaMarqueeActive && Vector2.Distance(_arenaDragStartPos, evt.position) >= 7f)
                    {
                        _isArenaMarqueeActive = true;
                        _battlefield.UpdatePlacementCursor(false, Vector3.zero);
                    }

                    if (_isArenaMarqueeActive)
                    {
                        _arenaMarqueeIsDelete = _ctrlHeld || evt.ctrlKey;
                        Rect selRect = UpdateArenaMarqueeRect(_arenaDragStartPos, evt.position, _arenaMarqueeIsDelete);
                        if (_arenaMarqueeIsDelete)
                        {
                            _canvasController.PreviewDeleteChipsInRect(selRect);
                        }
                        else
                        {
                            _canvasController.ClearDeletePreview();
                            _canvasController.SelectChipsInRect(selRect);
                        }
                        evt.StopPropagation();
                        return;
                    }
                }

                // 드래그 중이 아니고 Ctrl 삭제 모드가 아닐 때: 노란 바닥 배치 링 표시
                if (_ctrlHeld || _state.SelectedDeployCreature == null)
                {
                    _battlefield.UpdatePlacementCursor(false, Vector3.zero);
                    return;
                }

                Vector2 panelSize = new Vector2(_root.resolvedStyle.width, _root.resolvedStyle.height);
                if (_battlefield.TryRaycastGroundFromPanel(evt.position, panelSize, out Vector3 worldPt, out bool inBlue))
                    _battlefield.UpdatePlacementCursor(inBlue, worldPt);
                else
                    _battlefield.UpdatePlacementCursor(false, Vector3.zero);
            });

            _arenaClickSurface.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isArenaLeftDown || evt.pointerId != _arenaDragPointerId) return;
                if (_arenaClickSurface.HasPointerCapture(evt.pointerId))
                    _arenaClickSurface.ReleasePointer(evt.pointerId);

                bool wasMarquee = _isArenaMarqueeActive;
                bool wasDeleteDrag = _arenaMarqueeIsDelete || _ctrlHeld || evt.ctrlKey;
                Vector2 startPos = _arenaDragStartPos;

                _isArenaLeftDown = false;
                _isArenaMarqueeActive = false;
                _arenaDragPointerId = -1;
                HideMarqueeBox();

                if (wasMarquee)
                {
                    Rect selRect = Rect.MinMaxRect(
                        Mathf.Min(startPos.x, evt.position.x),
                        Mathf.Min(startPos.y, evt.position.y),
                        Mathf.Max(startPos.x, evt.position.x),
                        Mathf.Max(startPos.y, evt.position.y));

                    if (wasDeleteDrag)
                    {
                        int deletedChips = _canvasController.DeleteChipsInRect(selRect);
                        int deletedUnits = DeleteBlueUnitsInPanelRect(selRect);
                        if (deletedChips == 0 && deletedUnits > 0)
                            SetStatusMessage($"배치된 아군 유닛 {deletedUnits}기를 삭제하고 골드를 환불받았습니다.");
                    }
                    else
                    {
                        _canvasController.SelectChipsInRect(selRect);
                    }
                    evt.StopPropagation();
                    return;
                }

                // 단순 좌클릭 (드래그 아님)
                if (_state.Phase != GamePhase.Preparation || _battlefield == null) return;

                Vector2 panelSize = new Vector2(_root.resolvedStyle.width, _root.resolvedStyle.height);
                if (!_battlefield.TryRaycastGroundFromPanel(evt.position, panelSize, out Vector3 worldPt, out bool inBlue))
                {
                    _canvasController.ClearSelection();
                    return;
                }

                // Ctrl + 좌클릭 on 배치된 블루 유닛: 해당 유닛 즉시 삭제!
                if (wasDeleteDrag)
                {
                    int hitIdx = _battlefield.FindBlueUnitIndexNear(worldPt);
                    if (hitIdx >= 0)
                    {
                        _state.RemovePlacedUnitAt(hitIdx);
                        SetStatusMessage("배치된 유닛을 삭제하고 골드를 환불받았습니다.");
                    }
                    return;
                }

                // 일반 빈 땅 클릭: 칩 선택 해제 + 블루 구역이면 선택된 생명체 직접 배치!
                _canvasController.ClearSelection();
                if (inBlue)
                {
                    if (_state.SelectedDeployCreature == null)
                    {
                        SetStatusMessage("하단 아이템을 전장에 꺼내 드래그 선택 후 우클릭 -> '생명체화'로 생명체를 만드세요!");
                        return;
                    }
                    _state.TryPlaceCreatureOnField(_state.SelectedDeployCreature, worldPt);
                }
            });

            _arenaClickSurface.RegisterCallback<PointerCancelEvent>(_ =>
            {
                _isArenaLeftDown = false;
                _isArenaMarqueeActive = false;
                _arenaDragPointerId = -1;
                HideMarqueeBox();
                _canvasController?.ClearDeletePreview();
            });

            _arenaClickSurface.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                _battlefield?.UpdatePlacementCursor(false, Vector3.zero);
            });
        }

        private int DeleteBlueUnitsInPanelRect(Rect panelRect)
        {
            if (_battlefield == null) return 0;
            float rootW = _root.resolvedStyle.width;
            float rootH = _root.resolvedStyle.height;
            if (float.IsNaN(rootW) || rootW < 10f || float.IsNaN(rootH) || rootH < 10f) return 0;

            var indices = new List<int>();
            var fighters = _battlefield.BlueFighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                if (fighters[i] == null) continue;
                Vector2 norm = _battlefield.WorldToPanelNormalized(fighters[i].transform.position + Vector3.up * 0.7f);
                Vector2 pt = new Vector2(norm.x * rootW, norm.y * rootH);
                if (panelRect.Contains(pt)) indices.Add(i);
            }
            for (int i = indices.Count - 1; i >= 0; i--)
                _state.RemovePlacedUnitAt(indices[i]);
            return indices.Count;
        }

        private Rect UpdateArenaMarqueeRect(Vector2 startPanel, Vector2 curPanel, bool isDeleteMode)
        {
            Vector2 a = _dragGhostLayer.WorldToLocal(startPanel);
            Vector2 b = _dragGhostLayer.WorldToLocal(curPanel);
            float x = Mathf.Min(a.x, b.x);
            float y = Mathf.Min(a.y, b.y);
            float w = Mathf.Abs(a.x - b.x);
            float h = Mathf.Abs(a.y - b.y);

            _marqueeBox.RemoveFromClassList("hidden");
            _marqueeBox.EnableInClassList("marquee-box-delete", isDeleteMode);
            _marqueeBox.style.left = x;
            _marqueeBox.style.top = y;
            _marqueeBox.style.width = Mathf.Max(2f, w);
            _marqueeBox.style.height = Mathf.Max(2f, h);

            return Rect.MinMaxRect(
                Mathf.Min(startPanel.x, curPanel.x),
                Mathf.Min(startPanel.y, curPanel.y),
                Mathf.Max(startPanel.x, curPanel.x),
                Mathf.Max(startPanel.y, curPanel.y));
        }

        private void HideMarqueeBox()
        {
            _marqueeBox?.AddToClassList("hidden");
            _marqueeBox?.RemoveFromClassList("marquee-box-delete");
        }

        // =====================================================================
        // RESIZABLE BOTTOM INVENTORY HANDLE
        // =====================================================================

        private void SetupInventoryResizeHandle()
        {
            _inventoryResizeHandle.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                CloseContextMenu();
                _isResizingInventory = true;
                _resizePointerId = evt.pointerId;
                _resizeStartY = evt.position.y;
                _resizeStartHeight = _inventoryStripShell.resolvedStyle.height;
                if (float.IsNaN(_resizeStartHeight) || _resizeStartHeight < 96f) _resizeStartHeight = 116f;
                _inventoryResizeHandle.CapturePointer(evt.pointerId);
                evt.StopPropagation();
            });

            _inventoryResizeHandle.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_isResizingInventory || evt.pointerId != _resizePointerId) return;
                float maxHeight = Mathf.Max(260f, _root.resolvedStyle.height * 0.62f);
                float nextHeight = Mathf.Clamp(_resizeStartHeight + (_resizeStartY - evt.position.y), 96f, maxHeight);
                _inventoryStripShell.style.height = nextHeight;
                evt.StopPropagation();
            });

            _inventoryResizeHandle.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isResizingInventory || evt.pointerId != _resizePointerId) return;
                if (_inventoryResizeHandle.HasPointerCapture(evt.pointerId))
                    _inventoryResizeHandle.ReleasePointer(evt.pointerId);
                _isResizingInventory = false;
                _resizePointerId = -1;
                evt.StopPropagation();
            });

            _inventoryResizeHandle.RegisterCallback<PointerCancelEvent>(_ =>
            {
                _isResizingInventory = false;
                _resizePointerId = -1;
            });
        }

        // =====================================================================
        // UNIFIED DARK-OLIVE WINDOWS STYLE CONTEXT MENU (BATTLEFIELD CRAFTING CHIPS)
        // =====================================================================

        private void SetupContextMenu()
        {
            _contextMenuBackdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (_invContextMenu.worldBound.Contains(evt.position)) return;
                CloseContextMenu();
                evt.StopPropagation();
            });

            _ctxBtnCreatureize.clicked += () =>
            {
                var items = _canvasController.GetSelectedItems();
                if (!CanCreatureizeChips(items)) return;
                CloseContextMenu();
                _canvasController.DeleteSelectedChips();
                _ = RunForgeFromSelectionAsync(items);
            };

            _ctxBtnWeaponize.clicked += () =>
            {
                var items = _canvasController.GetSelectedItems();
                if (!CanSingleChipAction(items)) return;
                Vector2? pos = _canvasController.GetSelectionCenterLocal();
                CloseContextMenu();
                _canvasController.DeleteSelectedChips();
                _ = RunWeaponizeAsync(items[0], pos);
            };

            _ctxBtnArmorize.clicked += () =>
            {
                var items = _canvasController.GetSelectedItems();
                if (!CanSingleChipAction(items)) return;
                Vector2? pos = _canvasController.GetSelectionCenterLocal();
                CloseContextMenu();
                _canvasController.DeleteSelectedChips();
                _ = RunArmorizeAsync(items[0], pos);
            };

            _ctxBtnDelete.clicked += () =>
            {
                CloseContextMenu();
                _canvasController.DeleteSelectedChips();
            };
        }

        private bool CanCreatureizeChips(IReadOnlyList<ItemData> items) =>
            _state.Phase == GamePhase.Preparation && !_state.IsSynthesizing && items.Count >= 1 && items.Count <= 3;

        private bool CanSingleChipAction(IReadOnlyList<ItemData> items) =>
            _state.Phase == GamePhase.Preparation && !_state.IsSynthesizing && items.Count == 1;

        private void OpenContextMenuAt(Vector2 panelPos)
        {
            var items = _canvasController.GetSelectedItems();
            int count = items.Count;
            if (count == 0) return;

            bool canCreatureize = CanCreatureizeChips(items);
            bool canSingle = CanSingleChipAction(items);

            _ctxHeader.text = count > 3
                ? $"선택된 칩: {count}개 (3개 초과)"
                : $"선택된 칩: {count}개";

            _ctxBtnCreatureize.text = count > 3 ? "생명체화  (3개 초과)" : $"생명체화  ({count}/3)";
            SetContextButtonEnabled(_ctxBtnCreatureize, canCreatureize);

            _ctxBtnWeaponize.text = count > 1 ? "무기화  (1개만 가능)" : "무기화";
            SetContextButtonEnabled(_ctxBtnWeaponize, canSingle);

            _ctxBtnArmorize.text = count > 1 ? "갑옷화  (1개만 가능)" : "갑옷화";
            SetContextButtonEnabled(_ctxBtnArmorize, canSingle);

            _ctxBtnDelete.text = $"삭제  ({count}개)";
            SetContextButtonEnabled(_ctxBtnDelete, _state.Phase == GamePhase.Preparation);

            _contextMenuBackdrop.RemoveFromClassList("hidden");

            float rootW = _root.resolvedStyle.width;
            float rootH = _root.resolvedStyle.height;
            if (float.IsNaN(rootW) || rootW < 300f) rootW = 1920f;
            if (float.IsNaN(rootH) || rootH < 200f) rootH = 1080f;

            const float menuW = 224f;
            const float menuH = 192f;
            float x = Mathf.Clamp(panelPos.x, 8f, Mathf.Max(8f, rootW - menuW - 8f));
            float y = panelPos.y + menuH > rootH - 8f
                ? Mathf.Max(8f, panelPos.y - menuH)
                : Mathf.Max(8f, panelPos.y);

            _invContextMenu.style.left = x;
            _invContextMenu.style.top = y;
        }

        private static void SetContextButtonEnabled(Button btn, bool enabled)
        {
            btn.SetEnabled(enabled);
            btn.EnableInClassList("win-ctx-item-disabled", !enabled);
        }

        private void CloseContextMenu() => _contextMenuBackdrop?.AddToClassList("hidden");

        private void UpdateSelectionBadge(int count)
        {
            if (count > 0)
            {
                _selectionBadge.RemoveFromClassList("hidden");
                _selectionBadge.text = $"전장 칩 {count}개 선택 · 우클릭 메뉴";
            }
            else
            {
                _selectionBadge.AddToClassList("hidden");
            }
        }

        // =====================================================================
        // BUTTONS, TABS (1~5), & EVENTS
        // =====================================================================

        private void WireButtons()
        {
            _btnStartCombat.clicked += () => { CloseContextMenu(); _state.StartCombat(forcedByTimer: false); };
            _btnClearUnits.clicked += () => _state.ClearAllPlacedUnits();
            _btnClearCanvas.clicked += () => _canvasController.ClearAll();
            _btnResetCam.clicked += () => _battlefield?.ResetCamera();
            _btnHelp.clicked += () => _helpOverlay.RemoveFromClassList("hidden");
            _btnCloseHelp.clicked += () => _helpOverlay.AddToClassList("hidden");

            _btnMute.clicked += () =>
            {
                _sound?.ToggleMute();
                _btnMute.text = (_sound != null && _sound.IsMuted) ? "음소거" : "소리";
            };

            _btnSpeedToggle.clicked += () =>
            {
                float next = _combat.SpeedMultiplier < 1.5f ? 2f : 1f;
                _combat.SetSpeedMultiplier(next);
                _btnSpeedToggle.text = $"배속 {next:0}x";
            };

            _btnToggleCiv.clicked += () => _civFloatCard.ToggleInClassList("hidden");
            _btnCloseCiv.clicked += () => _civFloatCard.AddToClassList("hidden");

            _tabAll.clicked += () => SwitchInventoryTab(InventoryTab.All);
            _tabCreatures.clicked += () => SwitchInventoryTab(InventoryTab.Creatures);
            _tabItems.clicked += () => SwitchInventoryTab(InventoryTab.Items);
            _tabWeapons.clicked += () => SwitchInventoryTab(InventoryTab.Weapons);
            _tabArmors.clicked += () => SwitchInventoryTab(InventoryTab.Armors);

            _btnNextWave.clicked += () =>
            {
                _battleResultCard.AddToClassList("hidden");
                _inventoryStripShell.RemoveFromClassList("hidden");
                _canvasController.SetChipsVisible(true);
                _state.AdvanceToNextWave();
            };

            _btnRestartGame.clicked += () =>
            {
                _battleResultCard.AddToClassList("hidden");
                _inventoryStripShell.RemoveFromClassList("hidden");
                _canvasController.ClearAll();
                _canvasController.SetChipsVisible(true);
                _selectedInventoryItem = null;
                _state.StartNewRun();
                RefreshAllUI();
            };
        }

        private void WireEvents()
        {
            _state.OnInventoryChanged += RefreshBottomInventory;
            _state.OnCreaturesChanged += () =>
            {
                RefreshBottomInventory();
                RefreshTopSummary();
            };
            _state.OnPlacementChanged += RefreshTopSummary;
            _state.OnStatusMessage += SetStatusMessage;
            _state.OnPrepTimerTick += UpdateTimerUI;
            _state.OnPhaseChanged += HandlePhaseChanged;
            _state.OnWaveEnemyUpdated += _ =>
            {
                RefreshTopSummary();
                RefreshCivilizationRoadmap();
            };

            if (_ai != null)
            {
                _ai.OnStatusChanged += UpdateAiStatusPill;
                UpdateAiStatusPill(_ai.Status, _ai.StatusDetail);
            }

            if (_combat != null)
            {
                _combat.OnCombatStarted += HandleCombatStarted;
                _combat.OnCombatTick += HandleCombatTick;
                _combat.OnAttackResolved += HandleAttackResolved;
                _combat.OnCombatFinished += HandleCombatFinished;
            }
        }

        private void SwitchInventoryTab(InventoryTab tab)
        {
            CloseContextMenu();
            _currentTab = tab;
            _tabAll.EnableInClassList("inv-tab-active", tab == InventoryTab.All);
            _tabCreatures.EnableInClassList("inv-tab-active", tab == InventoryTab.Creatures);
            _tabItems.EnableInClassList("inv-tab-active", tab == InventoryTab.Items);
            _tabWeapons.EnableInClassList("inv-tab-active", tab == InventoryTab.Weapons);
            _tabArmors.EnableInClassList("inv-tab-active", tab == InventoryTab.Armors);
            RefreshBottomInventory();
        }

        private async System.Threading.Tasks.Task RunSynthesizeAsync(ItemData a, ItemData b, Vector2? spawnPos)
        {
            _synthBusyText.text = "AI 합성 중...";
            _canvasController.SetBusy(true);
            try
            {
                SynthesisOutcome outcome = await _state.SynthesizeAsync(a, b);
                if (outcome != null && outcome.Item != null)
                {
                    _canvasController.SpawnChip(outcome.Item, spawnPos);
                    SelectInventoryItemInPlace(outcome.Item);
                }
            }
            finally { _canvasController.SetBusy(false); }
        }

        private async System.Threading.Tasks.Task RunWeaponizeAsync(ItemData source, Vector2? spawnPos)
        {
            _synthBusyText.text = "무기화 중...";
            _canvasController.SetBusy(true);
            try
            {
                SynthesisOutcome outcome = await _state.WeaponizeItemAsync(source);
                if (outcome != null && outcome.Item != null)
                {
                    _canvasController.SpawnChip(outcome.Item, spawnPos);
                    SelectInventoryItemInPlace(outcome.Item);
                }
            }
            finally { _canvasController.SetBusy(false); }
        }

        private async System.Threading.Tasks.Task RunArmorizeAsync(ItemData source, Vector2? spawnPos)
        {
            _synthBusyText.text = "갑옷화 중...";
            _canvasController.SetBusy(true);
            try
            {
                SynthesisOutcome outcome = await _state.ArmorizeItemAsync(source);
                if (outcome != null && outcome.Item != null)
                {
                    _canvasController.SpawnChip(outcome.Item, spawnPos);
                    SelectInventoryItemInPlace(outcome.Item);
                }
            }
            finally { _canvasController.SetBusy(false); }
        }

        private async System.Threading.Tasks.Task RunForgeFromSelectionAsync(IReadOnlyList<ItemData> ingredients)
        {
            _synthBusyText.text = "3D 생명체화 중 (<2초)...";
            _canvasController.SetBusy(true);
            try
            {
                SynthesisOutcome outcome = await _state.ForgeCreatureFromItemsAsync(ingredients);
                if (outcome != null && outcome.Creature != null)
                {
                    SwitchInventoryTab(InventoryTab.Creatures);
                }
            }
            finally { _canvasController.SetBusy(false); }
        }

        // =====================================================================
        // BOTTOM INVENTORY GRID (DRAG ITEMS UP TO BATTLEFIELD / CLICK CREATURE TO PLACE)
        // =====================================================================

        private void RefreshAllUI()
        {
            RefreshBottomInventory();
            RefreshTopSummary();
            RefreshCivilizationRoadmap();
            UpdateTimerUI(_state.PrepTimeRemaining, _state.PrepTimeTotal);
        }

        private void RefreshBottomInventory()
        {
            _inventoryStrip.Clear();
            _itemTileMap.Clear();
            _unitTileMap.Clear();

            int creatureCount = _state.Creatures.Count;
            int materialCount = _state.DiscoveredItems.Count(x => x.Role == ItemRole.Essence);
            int weaponCount = _state.DiscoveredItems.Count(x => x.Role == ItemRole.Weapon);
            int armorCount = _state.DiscoveredItems.Count(x => x.Role == ItemRole.Armor);
            int allCount = creatureCount + _state.DiscoveredItems.Count;

            _tabAll.text = $"1 전체({allCount})";
            _tabCreatures.text = $"2 생명체({creatureCount})";
            _tabItems.text = $"3 아이템({materialCount})";
            _tabWeapons.text = $"4 무기({weaponCount})";
            _tabArmors.text = $"5 갑옷({armorCount})";

            bool showCreatures = _currentTab == InventoryTab.All || _currentTab == InventoryTab.Creatures;
            bool showEssence = _currentTab == InventoryTab.All || _currentTab == InventoryTab.Items;
            bool showWeapons = _currentTab == InventoryTab.All || _currentTab == InventoryTab.Weapons;
            bool showArmors = _currentTab == InventoryTab.All || _currentTab == InventoryTab.Armors;

            int shown = 0;

            if (showCreatures)
            {
                foreach (CreatureData c in _state.Creatures)
                {
                    var tile = BuildUnitTile(c);
                    _unitTileMap[c] = tile;
                    _inventoryStrip.Add(tile);
                    shown++;
                }
            }

            foreach (ItemData item in _state.DiscoveredItems)
            {
                bool match = (item.Role == ItemRole.Essence && showEssence)
                          || (item.Role == ItemRole.Weapon && showWeapons)
                          || (item.Role == ItemRole.Armor && showArmors);
                if (!match) continue;

                var tile = BuildItemTile(item);
                _itemTileMap[item] = tile;
                _inventoryStrip.Add(tile);
                shown++;
            }

            if (shown == 0)
            {
                string emptyMsg = _currentTab switch
                {
                    InventoryTab.Creatures => "생명체가 없습니다. 아이템을 전장에 꺼내 1~3개 드래그 선택 후 우클릭 -> '생명체화'!",
                    InventoryTab.Weapons => "무기가 없습니다. 전장 칩 1개 선택 후 우클릭 -> '무기화'!",
                    InventoryTab.Armors => "갑옷이 없습니다. 전장 칩 1개 선택 후 우클릭 -> '갑옷화'!",
                    _ => "표시할 항목이 없습니다."
                };
                var emptyLbl = new Label(emptyMsg);
                emptyLbl.style.color = new Color(0.90f, 0.93f, 0.85f);
                emptyLbl.style.marginLeft = 8;
                emptyLbl.style.marginTop = 22;
                _inventoryStrip.Add(emptyLbl);
            }
        }

        private VisualElement BuildItemTile(ItemData item)
        {
            var tile = new VisualElement();
            tile.AddToClassList("inv-tile");
            tile.AddToClassList($"border-{GradeHelper.GetUssClass(item.Grade)}");
            if (_selectedInventoryItem == item) tile.AddToClassList("inv-tile-selected");

            var top = new VisualElement();
            top.AddToClassList("tile-top-row");

            var grade = new Label(GradeHelper.GetCode(item.Grade));
            grade.AddToClassList("grade-pill");
            grade.AddToClassList(GradeHelper.GetUssClass(item.Grade));

            var role = new Label(ApplyPowerHelper.GetRoleTag(item.Role));
            role.AddToClassList("tile-role");
            if (item.Role == ItemRole.Weapon) role.AddToClassList("tile-role-weapon");
            else if (item.Role == ItemRole.Armor) role.AddToClassList("tile-role-armor");

            top.Add(grade);
            top.Add(role);

            var nameLbl = new Label(item.Name);
            nameLbl.AddToClassList("tile-name");

            var subLbl = new Label($"적용력 Lv.{item.ApplyPowerLevel} ({item.ExpressionPercent}%)");
            subLbl.AddToClassList("tile-sub");

            tile.Add(top);
            tile.Add(nameLbl);
            tile.Add(subLbl);

            bool dragging = false;
            Vector2 startPos = Vector2.zero;
            int capturedId = -1;

            tile.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                CloseContextMenu();

                // Ctrl + 좌클릭 on 인벤토리 아이템: 즉시 삭제 (기본 4원소 제외)
                if (_ctrlHeld || evt.ctrlKey)
                {
                    _state.DeleteSelection(new[] { item }, null);
                    evt.StopPropagation();
                    return;
                }

                SelectInventoryItemInPlace(item);

                if (evt.clickCount >= 2)
                {
                    _canvasController.SpawnChip(item);
                    evt.StopPropagation();
                    return;
                }

                startPos = evt.position;
                dragging = false;
                capturedId = evt.pointerId;
                tile.CapturePointer(evt.pointerId);
                evt.StopPropagation();
            });

            tile.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (capturedId != evt.pointerId || !tile.HasPointerCapture(evt.pointerId)) return;
                if (!dragging)
                {
                    if (Vector2.Distance(startPos, evt.position) < 6f) return;
                    dragging = true;
                    CreateDragGhost(item);
                }
                if (_dragGhost != null)
                {
                    Vector2 lp = _dragGhostLayer.WorldToLocal(evt.position);
                    _dragGhost.style.left = lp.x - 45f;
                    _dragGhost.style.top = lp.y - 16f;
                }
                _canvasController.SetDropHighlight(_canvasController.ContainsWorldPoint(evt.position));
                evt.StopPropagation();
            });

            tile.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (capturedId != evt.pointerId) return;
                if (tile.HasPointerCapture(evt.pointerId)) tile.ReleasePointer(evt.pointerId);
                capturedId = -1;
                bool wasDragging = dragging;
                dragging = false;
                DestroyDragGhost();
                _canvasController.SetDropHighlight(false);

                if (wasDragging && _canvasController.ContainsWorldPoint(evt.position))
                {
                    _canvasController.HandleExternalDrop(item, evt.position);
                }
                evt.StopPropagation();
            });

            tile.RegisterCallback<PointerCancelEvent>(_ =>
            {
                capturedId = -1;
                dragging = false;
                DestroyDragGhost();
                _canvasController.SetDropHighlight(false);
            });

            return tile;
        }

        private VisualElement BuildUnitTile(CreatureData c)
        {
            var tile = new VisualElement();
            tile.AddToClassList("inv-tile");
            tile.AddToClassList($"border-{GradeHelper.GetUssClass(c.Grade)}");
            if (_state.SelectedDeployCreature == c) tile.AddToClassList("inv-tile-selected");

            var top = new VisualElement();
            top.AddToClassList("tile-top-row");

            var grade = new Label(GradeHelper.GetCode(c.Grade));
            grade.AddToClassList("grade-pill");
            grade.AddToClassList(GradeHelper.GetUssClass(c.Grade));

            var cost = new Label($"생명체 {c.DeployCost}G");
            cost.AddToClassList("tile-role");
            cost.AddToClassList("tile-role-unit");

            top.Add(grade);
            top.Add(cost);

            var nameLbl = new Label(c.Name);
            nameLbl.AddToClassList("tile-name");

            var subLbl = new Label($"HP {c.Stats.Hp:0} · 공 {c.Stats.Attack:0}");
            subLbl.AddToClassList("tile-sub");

            tile.Add(top);
            tile.Add(nameLbl);
            tile.Add(subLbl);

            tile.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                CloseContextMenu();

                // Ctrl + 좌클릭 on 인벤토리 생명체: 즉시 삭제!
                if (_ctrlHeld || evt.ctrlKey)
                {
                    _state.DeleteSelection(null, new[] { c });
                    evt.StopPropagation();
                    return;
                }

                _state.SelectDeployCreature(c);
                foreach (var kv in _unitTileMap)
                    kv.Value.EnableInClassList("inv-tile-selected", kv.Key == c);
                evt.StopPropagation();
            });

            return tile;
        }

        private void SelectInventoryItemInPlace(ItemData item)
        {
            if (_selectedInventoryItem != null && _itemTileMap.TryGetValue(_selectedInventoryItem, out var prev))
                prev.RemoveFromClassList("inv-tile-selected");
            _selectedInventoryItem = item;
            if (_selectedInventoryItem != null && _itemTileMap.TryGetValue(_selectedInventoryItem, out var cur))
                cur.AddToClassList("inv-tile-selected");
        }

        private void CreateDragGhost(ItemData item)
        {
            DestroyDragGhost();
            _dragGhost = new Label($"{item.DisplayTitle} (Lv.{item.ApplyPowerLevel})");
            _dragGhost.AddToClassList("drag-ghost");
            _dragGhost.pickingMode = PickingMode.Ignore;
            _dragGhostLayer.Add(_dragGhost);
        }

        private void DestroyDragGhost()
        {
            if (_dragGhost != null) { _dragGhost.RemoveFromHierarchy(); _dragGhost = null; }
        }

        // =====================================================================
        // TOP HUD, TIMER, COMBAT EVENTS
        // =====================================================================

        private void RefreshTopSummary()
        {
            _hudBlueSummary.text = $"블루 {_state.PlacedPlayerUnits.Count}기 · {_state.RemainingGold}G";
            _hudPlayerHpFill.style.width = Length.Percent(100f);

            EnemyData enemy = _state.CurrentWaveEnemy;
            if (enemy != null)
            {
                _opponentTitle.text = $"대결 상대 · {enemy.EraName} ({enemy.CivilizationName} {enemy.UnitCount}기)";
                SetGradePill(_hudEnemyGrade, enemy.Grade);
                _hudEnemyHpFill.style.width = Length.Percent(100f);
                _combatCountLabel.text = $"{_state.PlacedPlayerUnits.Count} vs {enemy.UnitCount}";
            }
        }

        private void RefreshCivilizationRoadmap()
        {
            _civRoadmap.Clear();
            int current = _state.CurrentWave;
            int total = Math.Max(CombatSimulator.TotalDefinedCivilizations, current + 1);
            for (int i = 1; i <= total; i++)
            {
                string tag = i < current ? "[정복] " : i == current ? "[현재] " : "";
                var node = new Label($"{tag}{i}. {CombatSimulator.GetCivilizationLabel(i)}");
                node.AddToClassList("civ-node");
                if (i < current) node.AddToClassList("civ-node-cleared");
                else if (i == current) node.AddToClassList("civ-node-current");
                _civRoadmap.Add(node);
            }
        }

        private void UpdateTimerUI(float remaining, float total)
        {
            int sec = Mathf.CeilToInt(remaining);
            _timerValue.text = $"{sec / 60:00}:{sec % 60:00}";
            _timerValue.EnableInClassList("timer-text-urgent", remaining <= 15f);
        }

        private void UpdateAiStatusPill(AiStatus status, string detail)
        {
            _aiStatusPill.text = detail;
            _aiStatusPill.RemoveFromClassList("ai-pill-init");
            _aiStatusPill.RemoveFromClassList("ai-pill-ready");
            _aiStatusPill.RemoveFromClassList("ai-pill-busy");
            _aiStatusPill.RemoveFromClassList("ai-pill-fallback");
            _aiStatusPill.AddToClassList(status switch
            {
                AiStatus.Ready => "ai-pill-ready",
                AiStatus.Busy => "ai-pill-busy",
                AiStatus.FallbackOnly => "ai-pill-fallback",
                _ => "ai-pill-init"
            });
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            bool prep = phase == GamePhase.Preparation;
            _btnStartCombat.EnableInClassList("hidden", !prep);
            _btnSpeedToggle.EnableInClassList("hidden", phase != GamePhase.Combat);
            _combatHpRow.EnableInClassList("hidden", prep);
            _btnClearUnits.SetEnabled(prep);

            if (!prep)
            {
                _ctrlHeld = false;
                ApplyCtrlDeleteVisuals(false);
            }

            if (prep)
            {
                _battleResultCard.AddToClassList("hidden");
                _inventoryStripShell.RemoveFromClassList("hidden");
                _canvasController.SetChipsVisible(true);
                RefreshAllUI();
            }
        }

        private void HandleCombatStarted(EnemyData enemy, int blueUnitCount, bool forcedByTimer)
        {
            CloseContextMenu();
            _canvasController.ClearSelection();
            _battleResultCard.AddToClassList("hidden");
            _inventoryStripShell.AddToClassList("hidden");
            _canvasController.SetChipsVisible(false);
            _combatLog.Clear();
            _btnSpeedToggle.text = $"배속 {_combat.SpeedMultiplier:0}x";

            AppendCombatLog($"=== STAGE {enemy.Wave} ({(forcedByTimer ? "강제전투" : "개시")}): 블루 {blueUnitCount}기 vs {enemy.CivilizationName} {enemy.UnitCount}기 ===", "log-entry");
            SetStatusMessage("전투 진행 중! 휠 클릭 드래그로 전장을 둘러보세요");
        }

        private void HandleCombatTick(CombatSnapshot snap)
        {
            _combatCountLabel.text = $"{snap.BlueAlive} vs {snap.RedAlive}";
            _hudBlueSummary.text = $"블루 {snap.BlueAlive}/{snap.BlueTotal}기";
            _hudPlayerHpFill.style.width = Length.Percent(snap.BlueMaxHpSum > 0 ? Mathf.Clamp01(snap.BlueHpSum / snap.BlueMaxHpSum) * 100f : 0f);
            _hudEnemyHpFill.style.width = Length.Percent(snap.RedMaxHpSum > 0 ? Mathf.Clamp01(snap.RedHpSum / snap.RedMaxHpSum) * 100f : 0f);
        }

        private void HandleAttackResolved(CombatAttackEvent ev)
        {
            string logClass = !ev.IsHit ? "log-miss" : ev.IsCrit ? "log-crit" : ev.PlayerAttacked ? "log-hit-player" : "log-hit-enemy";
            AppendCombatLog(ev.Message, logClass);
            if (ev.IsHit) _sound?.PlayClick();

            if (_battlefield != null)
            {
                Vector2 norm = _battlefield.WorldToPanelNormalized(ev.VictimHeadWorldPos);
                string txt = !ev.IsHit ? "MISS" : (ev.IsCrit ? $"CRIT -{ev.Damage}!" : $"-{ev.Damage}");
                SpawnWorldPopup(txt, norm, ev.IsCrit, !ev.IsHit);
            }
        }

        private void SpawnWorldPopup(string text, Vector2 normViewportPos, bool isCrit, bool isMiss)
        {
            var popup = new Label(text);
            popup.AddToClassList("world-popup");
            if (isCrit) popup.AddToClassList("world-popup-crit");
            else if (isMiss) popup.AddToClassList("world-popup-miss");
            popup.pickingMode = PickingMode.Ignore;

            popup.style.left = Length.Percent(Mathf.Clamp(normViewportPos.x * 100f + UnityEngine.Random.Range(-1.5f, 1.5f), 6f, 94f));
            popup.style.top = Length.Percent(Mathf.Clamp(normViewportPos.y * 100f, 10f, 84f));

            _floatingPopups.Add(popup);
            popup.schedule.Execute(() => popup.AddToClassList("world-popup-rise")).ExecuteLater(20);
            popup.schedule.Execute(() => popup.RemoveFromHierarchy()).ExecuteLater(640);
        }

        private void HandleCombatFinished(bool playerWon)
        {
            _battleResultCard.RemoveFromClassList("hidden");
            EnemyData enemy = _state.CurrentWaveEnemy;
            string civTitle = enemy != null ? enemy.FullTitle : $"STAGE {_state.CurrentWave}";

            if (playerWon)
            {
                EnemyData next = CombatSimulator.GenerateWaveEnemy(_state.CurrentWave + 1);
                _resultTitle.text = $"{civTitle} 정복!";
                _resultSub.text = $"다음 문명: {next.FullTitle} ({next.UnitCount}기 · {GradeHelper.GetKoreanLabel(next.Grade)})";
                _btnNextWave.text = $"다음 문명({next.EraName})";
                _btnNextWave.RemoveFromClassList("hidden");
                _btnRestartGame.AddToClassList("hidden");
                AppendCombatLog($"승리! {civTitle} 전멸!", "log-crit");
            }
            else
            {
                _resultTitle.text = $"{civTitle}에게 패배";
                _resultSub.text = $"도달 STAGE {_state.CurrentWave} · 발견 {_state.DiscoveredItems.Count}종 · 합성 {_state.TotalSyntheses}회 · 최고 {GradeHelper.GetKoreanLabel(_state.HighestGradeFound)}";
                _btnNextWave.AddToClassList("hidden");
                _btnRestartGame.RemoveFromClassList("hidden");
                AppendCombatLog($"패배: {civTitle}", "log-hit-enemy");
            }
        }

        private void AppendCombatLog(string text, string cssClass)
        {
            var entry = new Label(text);
            entry.AddToClassList("log-entry");
            if (!string.IsNullOrEmpty(cssClass)) entry.AddToClassList(cssClass);
            _combatLog.Add(entry);
            _combatLog.schedule.Execute(() => _combatLog.ScrollTo(entry));
        }

        private static void SetGradePill(Label label, GradeType grade)
        {
            label.text = GradeHelper.GetCode(grade);
            for (int i = GradeHelper.MinGradeIndex; i <= GradeHelper.MaxGradeIndex; i++)
                label.RemoveFromClassList(GradeHelper.GetUssClass((GradeType)i));
            label.AddToClassList(GradeHelper.GetUssClass(grade));
        }

        private void SetStatusMessage(string msg)
        {
            if (_statusMessage != null) _statusMessage.text = msg;
        }
    }
}
