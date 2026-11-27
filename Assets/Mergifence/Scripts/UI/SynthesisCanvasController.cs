using System;
using System.Collections.Generic;
using Mergifence.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mergifence.UI
{
    /// <summary>
    /// 3D 전장 위 제작 레이어(인피니티 크래프트 합성 칩 + 다중 선택 + Ctrl 빨간 삭제 모드 + 우클릭 컨텍스트 메뉴 지원).
    /// </summary>
    public class SynthesisCanvasController
    {
        public class CanvasChip
        {
            public ItemData Item;
            public VisualElement Root;
            public Vector2 Position;
        }

        private readonly VisualElement _canvas;
        private readonly VisualElement _busyBadge;
        private readonly List<CanvasChip> _chips = new List<CanvasChip>();
        private readonly HashSet<CanvasChip> _selectedChips = new HashSet<CanvasChip>();
        private readonly HashSet<CanvasChip> _deletePreviewChips = new HashSet<CanvasChip>();

        private CanvasChip _draggingChip;
        private CanvasChip _hoveredTarget;
        private Vector2 _pointerOffsetInCanvas;
        private int _dragPointerId = -1;
        private int _spawnCounter;
        private bool _ctrlDeleteMode;

        public event Action<ItemData, ItemData, Vector2> OnOverlapCombineRequested;
        public event Action<ItemData> OnChipSelected;
        public event Action<Vector2> OnSelectionContextMenuRequested;
        public event Action<int> OnSelectionCountChanged;
        public event Action<int> OnChipsDeleted;

        public int SelectedCount => _selectedChips.Count;

        public SynthesisCanvasController(VisualElement canvas, VisualElement busyBadge)
        {
            _canvas = canvas;
            _busyBadge = busyBadge;
        }

        public void SetBusy(bool busy) => _busyBadge?.EnableInClassList("hidden", !busy);
        public void SetDropHighlight(bool active) => _canvas?.EnableInClassList("synthesis-canvas-drop-active", active);
        public bool ContainsWorldPoint(Vector2 panelPos) => _canvas != null && _canvas.worldBound.Contains(panelPos);

        public void SetCtrlDeleteMode(bool active)
        {
            if (_ctrlDeleteMode == active) return;
            _ctrlDeleteMode = active;
            if (!active) ClearDeletePreview();
        }

        public void SetChipsVisible(bool visible)
        {
            for (int i = 0; i < _chips.Count; i++)
                _chips[i].Root.EnableInClassList("hidden", !visible);
        }

        public List<ItemData> GetSelectedItems()
        {
            var list = new List<ItemData>(_selectedChips.Count);
            for (int i = 0; i < _chips.Count; i++)
            {
                if (_selectedChips.Contains(_chips[i]) && _chips[i].Item != null)
                    list.Add(_chips[i].Item);
            }
            return list;
        }

        public Vector2? GetSelectionCenterLocal()
        {
            if (_selectedChips.Count == 0) return null;
            Vector2 sum = Vector2.zero;
            int n = 0;
            foreach (var c in _selectedChips) { sum += c.Position; n++; }
            return n > 0 ? sum / n : (Vector2?)null;
        }

        public bool HasChipAtPanelPosition(Vector2 panelPos) => FindChipAtPanelPosition(panelPos) != null;

        public void ClearSelection()
        {
            if (_selectedChips.Count == 0) return;
            foreach (var c in _selectedChips) c.Root.RemoveFromClassList("craft-chip-selected");
            _selectedChips.Clear();
            OnSelectionCountChanged?.Invoke(0);
        }

        public void SelectChipsInRect(Rect panelRect)
        {
            foreach (var c in _selectedChips) c.Root.RemoveFromClassList("craft-chip-selected");
            _selectedChips.Clear();

            for (int i = 0; i < _chips.Count; i++)
            {
                var c = _chips[i];
                if (c.Root.ClassListContains("hidden")) continue;
                if (panelRect.Overlaps(c.Root.worldBound))
                {
                    _selectedChips.Add(c);
                    c.Root.AddToClassList("craft-chip-selected");
                }
            }
            OnSelectionCountChanged?.Invoke(_selectedChips.Count);
        }

        public void PreviewDeleteChipsInRect(Rect panelRect)
        {
            ClearDeletePreview();
            for (int i = 0; i < _chips.Count; i++)
            {
                var c = _chips[i];
                if (c.Root.ClassListContains("hidden")) continue;
                if (panelRect.Overlaps(c.Root.worldBound))
                {
                    _deletePreviewChips.Add(c);
                    c.Root.AddToClassList("craft-chip-delete-target");
                }
            }
        }

        public void ClearDeletePreview()
        {
            if (_deletePreviewChips.Count == 0) return;
            foreach (var c in _deletePreviewChips) c.Root.RemoveFromClassList("craft-chip-delete-target");
            _deletePreviewChips.Clear();
        }

        public int DeleteChipsInRect(Rect panelRect)
        {
            ClearDeletePreview();
            var toRemove = new List<CanvasChip>();
            for (int i = 0; i < _chips.Count; i++)
            {
                var c = _chips[i];
                if (c.Root.ClassListContains("hidden")) continue;
                if (panelRect.Overlaps(c.Root.worldBound)) toRemove.Add(c);
            }
            for (int i = 0; i < toRemove.Count; i++) RemoveChip(toRemove[i]);
            if (toRemove.Count > 0) OnChipsDeleted?.Invoke(toRemove.Count);
            return toRemove.Count;
        }

        public int DeleteSelectedChips()
        {
            if (_selectedChips.Count == 0) return 0;
            var toRemove = new List<CanvasChip>(_selectedChips);
            for (int i = 0; i < toRemove.Count; i++) RemoveChip(toRemove[i]);
            OnChipsDeleted?.Invoke(toRemove.Count);
            return toRemove.Count;
        }

        public void SpawnChip(ItemData item, Vector2? localPosition = null)
        {
            if (item == null || _canvas == null) return;

            Vector2 pos;
            if (localPosition.HasValue)
            {
                pos = ClampPosition(localPosition.Value);
            }
            else
            {
                float w = _canvas.resolvedStyle.width;
                float h = _canvas.resolvedStyle.height;
                if (float.IsNaN(w) || w < 300f) w = 1200f;
                if (float.IsNaN(h) || h < 200f) h = 500f;

                float x = w * 0.42f + ((_spawnCounter % 3) - 1) * 140f;
                float y = h * 0.34f + ((_spawnCounter / 3) % 3) * 52f;
                pos = ClampPosition(new Vector2(x, y));
                _spawnCounter++;
            }

            var chipRoot = new VisualElement();
            chipRoot.AddToClassList("craft-chip");

            var gradeLabel = new Label($"{GradeHelper.GetCode(item.Grade)} Lv{item.ApplyPowerLevel}");
            gradeLabel.AddToClassList("craft-chip-grade");
            gradeLabel.style.color = GradeHelper.GetColor(item.Grade);

            var nameLabel = new Label(item.DisplayTitle);
            nameLabel.AddToClassList("craft-chip-label");

            var closeBtn = new Button { text = "x" };
            closeBtn.AddToClassList("craft-chip-close");

            chipRoot.Add(gradeLabel);
            chipRoot.Add(nameLabel);
            chipRoot.Add(closeBtn);

            chipRoot.style.left = pos.x;
            chipRoot.style.top = pos.y;

            var chip = new CanvasChip { Item = item, Root = chipRoot, Position = pos };
            closeBtn.clicked += () => RemoveChip(chip);
            RegisterChipHandlers(chip);

            _chips.Add(chip);
            _canvas.Add(chipRoot);
        }

        public void HandleExternalDrop(ItemData item, Vector2 panelPosition)
        {
            if (item == null || !ContainsWorldPoint(panelPosition)) return;
            Vector2 localPos = _canvas.WorldToLocal(panelPosition) - new Vector2(55f, 16f);

            CanvasChip hit = FindChipAtPanelPosition(panelPosition);
            if (hit != null)
            {
                Vector2 mergePos = hit.Position;
                ItemData targetItem = hit.Item;
                RemoveChip(hit);
                OnOverlapCombineRequested?.Invoke(item, targetItem, mergePos);
                return;
            }

            SpawnChip(item, localPos);
        }

        public void ClearAll()
        {
            for (int i = 0; i < _chips.Count; i++) _chips[i].Root.RemoveFromHierarchy();
            _chips.Clear();
            _selectedChips.Clear();
            _deletePreviewChips.Clear();
            _draggingChip = null;
            _hoveredTarget = null;
            _spawnCounter = 0;
            OnSelectionCountChanged?.Invoke(0);
        }

        private void RemoveChip(CanvasChip chip)
        {
            if (chip == null) return;
            if (_draggingChip == chip) _draggingChip = null;
            if (_hoveredTarget == chip) _hoveredTarget = null;
            bool wasSelected = _selectedChips.Remove(chip);
            _deletePreviewChips.Remove(chip);
            chip.Root.RemoveFromHierarchy();
            _chips.Remove(chip);
            if (wasSelected) OnSelectionCountChanged?.Invoke(_selectedChips.Count);
        }

        private void RegisterChipHandlers(CanvasChip chip)
        {
            chip.Root.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (_ctrlDeleteMode) chip.Root.AddToClassList("craft-chip-delete-target");
            });

            chip.Root.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (!_deletePreviewChips.Contains(chip)) chip.Root.RemoveFromClassList("craft-chip-delete-target");
            });

            chip.Root.RegisterCallback<PointerDownEvent>(evt =>
            {
                // 우클릭: 선택 유지(미선택이면 단일 선택) 후 전장 우클릭 컨텍스트 메뉴 열기!
                if (evt.button == 1)
                {
                    if (!_selectedChips.Contains(chip))
                    {
                        ClearSelection();
                        _selectedChips.Add(chip);
                        chip.Root.AddToClassList("craft-chip-selected");
                        OnSelectionCountChanged?.Invoke(_selectedChips.Count);
                    }
                    OnSelectionContextMenuRequested?.Invoke(evt.position);
                    evt.StopPropagation();
                    return;
                }

                if (evt.button != 0 || evt.target is Button) return;

                // Ctrl + 좌클릭: 해당 칩 즉시 삭제!
                if (_ctrlDeleteMode || evt.ctrlKey)
                {
                    RemoveChip(chip);
                    OnChipsDeleted?.Invoke(1);
                    evt.StopPropagation();
                    return;
                }

                // 일반 좌클릭: 칩 선택 및 드래그 이동(다른 칩에 겹치면 합성)
                if (!_selectedChips.Contains(chip))
                {
                    ClearSelection();
                    _selectedChips.Add(chip);
                    chip.Root.AddToClassList("craft-chip-selected");
                    OnSelectionCountChanged?.Invoke(_selectedChips.Count);
                }

                _draggingChip = chip;
                _dragPointerId = evt.pointerId;
                chip.Root.CapturePointer(evt.pointerId);
                chip.Root.BringToFront();
                chip.Root.AddToClassList("craft-chip-dragging");

                Vector2 localPointer = _canvas.WorldToLocal(evt.position);
                _pointerOffsetInCanvas = localPointer - chip.Position;

                OnChipSelected?.Invoke(chip.Item);
                evt.StopPropagation();
            });

            chip.Root.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (_draggingChip != chip || evt.pointerId != _dragPointerId) return;
                Vector2 localPointer = _canvas.WorldToLocal(evt.position);
                chip.Position = ClampPosition(localPointer - _pointerOffsetInCanvas);
                chip.Root.style.left = chip.Position.x;
                chip.Root.style.top = chip.Position.y;
                UpdateHoverTarget(chip);
                evt.StopPropagation();
            });

            chip.Root.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (_draggingChip != chip || evt.pointerId != _dragPointerId) return;
                if (chip.Root.HasPointerCapture(evt.pointerId)) chip.Root.ReleasePointer(evt.pointerId);
                FinishChipDrag(chip);
                evt.StopPropagation();
            });

            chip.Root.RegisterCallback<PointerCancelEvent>(_ =>
            {
                if (_draggingChip != chip) return;
                chip.Root.RemoveFromClassList("craft-chip-dragging");
                _hoveredTarget?.Root.RemoveFromClassList("craft-chip-target");
                _hoveredTarget = null;
                _draggingChip = null;
                _dragPointerId = -1;
            });
        }

        private void UpdateHoverTarget(CanvasChip dragged)
        {
            CanvasChip newTarget = FindOverlappingChip(dragged);
            if (_hoveredTarget == newTarget) return;
            _hoveredTarget?.Root.RemoveFromClassList("craft-chip-target");
            _hoveredTarget = newTarget;
            _hoveredTarget?.Root.AddToClassList("craft-chip-target");
        }

        private void FinishChipDrag(CanvasChip dragged)
        {
            dragged.Root.RemoveFromClassList("craft-chip-dragging");
            CanvasChip target = FindOverlappingChip(dragged);
            _hoveredTarget?.Root.RemoveFromClassList("craft-chip-target");
            _hoveredTarget = null;
            _draggingChip = null;
            _dragPointerId = -1;

            if (target != null)
            {
                Vector2 mergePos = (dragged.Position + target.Position) * 0.5f;
                ItemData itemA = dragged.Item;
                ItemData itemB = target.Item;
                RemoveChip(dragged);
                RemoveChip(target);
                OnOverlapCombineRequested?.Invoke(itemA, itemB, mergePos);
            }
        }

        private CanvasChip FindOverlappingChip(CanvasChip dragged)
        {
            Rect dragRect = dragged.Root.worldBound;
            Vector2 center = dragRect.center;
            CanvasChip best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _chips.Count; i++)
            {
                CanvasChip other = _chips[i];
                if (other == dragged || other.Root.ClassListContains("hidden")) continue;
                Rect r = other.Root.worldBound;
                if (!dragRect.Overlaps(r)) continue;
                float d = (r.center - center).sqrMagnitude;
                if (d < bestDistSq) { bestDistSq = d; best = other; }
            }
            return best;
        }

        private CanvasChip FindChipAtPanelPosition(Vector2 panelPos)
        {
            for (int i = _chips.Count - 1; i >= 0; i--)
            {
                if (_chips[i].Root.ClassListContains("hidden")) continue;
                if (_chips[i].Root.worldBound.Contains(panelPos)) return _chips[i];
            }
            return null;
        }

        private Vector2 ClampPosition(Vector2 raw)
        {
            float w = _canvas.resolvedStyle.width;
            float h = _canvas.resolvedStyle.height;
            if (float.IsNaN(w) || w < 300f) w = 1400f;
            if (float.IsNaN(h) || h < 200f) h = 650f;
            return new Vector2(Mathf.Clamp(raw.x, 12f, Mathf.Max(20f, w - 150f)), Mathf.Clamp(raw.y, 12f, Mathf.Max(20f, h - 46f)));
        }
    }
}
