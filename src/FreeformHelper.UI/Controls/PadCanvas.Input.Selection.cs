using System.Diagnostics;
using Avalonia;
using Avalonia.Threading;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Controls;

public sealed partial class PadCanvas
{
    private void CommitSelectionMutation(
        Action<HashSet<int>, HashSet<int>> mutate,
        bool clearExisting,
        bool invalidateVisual,
        bool notifySelectionChanged,
        Action? afterMutation = null)
    {
        if (clearExisting)
        {
            ResetSelectionSets();
        }

        mutate(_selectionState.SelectedCadIds, _selectionState.SelectedRegularIndices);
        afterMutation?.Invoke();

        if (invalidateVisual)
        {
            InvalidateVisual();
        }

        if (notifySelectionChanged)
        {
            RaiseSelectionChanged();
        }
    }

    private void ResetSelectionSets()
    {
        _selectionState.SelectedCadIds.Clear();
        _selectionState.SelectedRegularIndices.Clear();
    }

    private void ApplyRectangleSelectionResult(
        IReadOnlyCollection<int> cadPadIds,
        IReadOnlyCollection<int> regularPadIndices,
        bool additive,
        bool regularOnly,
        long elapsedMs,
        int cadCandidates,
        int regularCandidates,
        bool usedCadIndex,
        bool usedRegularIndex)
    {
        CommitSelectionMutation(
            (selectedCadIds, selectedRegIdx) =>
            {
                foreach (var id in cadPadIds)
                {
                    selectedCadIds.Add(id);
                }

                foreach (var index in regularPadIndices)
                {
                    selectedRegIdx.Add(index);
                }
            },
            clearExisting: !additive,
            invalidateVisual: false,
            notifySelectionChanged: false,
            afterMutation: () => RecordSelectionPerf(
                elapsedMs: elapsedMs,
                cadCandidates: cadCandidates,
                regularCandidates: regularCandidates,
                selectedCadCount: _selectionState.SelectedCadIds.Count,
                selectedRegularCount: _selectionState.SelectedRegularIndices.Count,
                usedCadIndex: usedCadIndex,
                usedRegularIndex: usedRegularIndex,
                regularOnly: regularOnly,
                additive: additive));
    }

    private void ReplaceSelectionCore(
        IEnumerable<int> cadPadIds,
        IEnumerable<int> regularPadIndices,
        bool invalidateVisual,
        bool notifySelectionChanged,
        Action? afterMutation = null)
    {
        CommitSelectionMutation(
            (selectedCadIds, selectedRegIdx) =>
            {
                foreach (var id in cadPadIds.Distinct())
                {
                    selectedCadIds.Add(id);
                }

                foreach (var index in regularPadIndices.Distinct())
                {
                    selectedRegIdx.Add(index);
                }
            },
            clearExisting: true,
            invalidateVisual: invalidateVisual,
            notifySelectionChanged: notifySelectionChanged,
            afterMutation: afterMutation);
    }

    private bool TryHandleAxisLabelClick(Point screenPoint, bool additive)
    {
        if (_axisLabelHits.Count == 0 || RegularPads is null || RegularPads.Count == 0)
        {
            return false;
        }

        var hit = HitTestAxisLabel(screenPoint);
        if (hit is null)
        {
            return false;
        }

        CancelPendingSingleSelection();
        _selectionState.LastSingleSelectedPad = null;
        ApplyAxisLabelSelection(hit.Value, additive);
        return true;
    }

    private AxisLabelHit? HitTestAxisLabel(Point screenPoint)
    {
        for (var i = _axisLabelHits.Count - 1; i >= 0; i--)
        {
            var hit = _axisLabelHits[i];
            if (hit.Bounds.Contains(screenPoint))
            {
                return hit;
            }
        }

        return null;
    }

    private void ApplyAxisLabelSelection(AxisLabelHit hit, bool additive)
    {
        CommitSelectionMutation(
            (selectedCadIds, selectedRegIdx) =>
            {
                if (RegularPads is not { Count: > 0 })
                {
                    return;
                }

                var axis = hit.Kind switch
                {
                    AxisLabelKind.Row => PadSelectionPolicy.Axis.Row,
                    AxisLabelKind.Column => PadSelectionPolicy.Axis.Column,
                    AxisLabelKind.Ic => PadSelectionPolicy.Axis.Ic,
                    _ => (PadSelectionPolicy.Axis)(-1),
                };
                foreach (var index in PadSelectionPolicy.ResolveAxis(RegularPads, axis, hit.Index))
                {
                    selectedRegIdx.Add(index);
                }
            },
            clearExisting: !additive,
            invalidateVisual: true,
            notifySelectionChanged: true);
    }

    // Defines the kind of item hit during a hit test.
    internal enum HitKind { None, Cad, Regular }

    // Represents the result of a hit test, indicating the type of item and its ID/index.
    internal readonly record struct HitResult(HitKind kind, int idOrIndex);

    /// <summary>
    /// Performs a hit test at the given screen point to identify which pad (if any) was clicked.
    /// Prioritizes CAD pads over regular pads, and smaller pads over larger overlapping ones.
    /// </summary>
    /// <param name="screenPoint">The point in screen coordinates.</param>
    /// <param name="regularOnly">If true, hit-test runs in regular-only mode (CAD is ignored).</param>
    /// <returns>A <see cref="HitResult"/> indicating the hit item.</returns>
    private HitResult HitTest(Point screenPoint, bool regularOnly = false) =>
        ResolveHit(screenPoint, regularOnly, previousClick: null);

    // Sensor and regular pads win over a reference pad. A second click at the same position reaches the covered
    // reference pad. A double click still opens the pad on top.
    private HitResult HitTestClick(Point point, bool regularOnly) =>
        ResolveHit(point, regularOnly, _selectionState.LastClickPosition);

    private HitResult ResolveHit(Point point, bool regularOnly, Point? previousClick)
    {
        var world = ScreenToWorld(point);
        EnsureSelectionIndexes(regularOnly: false, showRegular: ShowRegular);
        var hit = PadCanvasSelectionEngine.HitTest(world, CreateQueryState(ShowCad, ShowRegular), regularOnly);
        if (regularOnly || !ShowCad || ReferencePads is not { Count: > 0 } pads) return hit;

        // A delayed single selection keeps the old Shift anchor. Use the accepted selection for click-through.
        if (hit.kind != HitKind.None && (previousClick is not { } last || ExceedsDragThreshold(point, last) ||
            _selectionState.SelectedCount != 1 || !IsHitSelected(hit))) return hit;

        var reference = PadCanvasSelectionEngine.TryHitCadByCandidates(world, pads.Values);
        return reference.kind == HitKind.Cad ? reference : hit;
    }

    private void EnsureSelectionIndexes(bool regularOnly, bool showRegular)
    {
        if (!regularOnly && ShowCad && CadPads is { Count: > 0 })
        {
            EnsureCadSpatialIndex();
        }

        if (showRegular && RegularPads is { Count: > 0 })
        {
            EnsureRegularSpatialIndex();
        }
    }

    private HitResult HitTestForHoverDebug(Point screenPoint, bool regularOnly = false)
    {
        var world = ScreenToWorld(screenPoint);
        if (regularOnly)
        {
            EnsureSelectionIndexes(regularOnly: true, showRegular: true);
            return PadCanvasSelectionEngine.HitTest(world, CreateQueryState(showCad: false, showRegular: true), regularOnly: true);
        }

        return HitTest(screenPoint, regularOnly: false);
    }

    /// <summary>
    /// Applies a selection change based on a hit test result and modifiers.
    /// </summary>
    /// <param name="hit">The result of the hit test.</param>
    /// <param name="toggle">If true, selection is toggled; otherwise, item is selected.</param>
    /// <param name="additive">If true, selection is added/removed; otherwise, it's a new selection.</param>
    private void ApplyHitSelection(HitResult hit, bool toggle, bool additive)
    {
        CommitSelectionMutation(
            (selectedCadIds, selectedRegIdx) =>
            {
                if (hit.kind == HitKind.Cad)
                {
                    if (toggle && selectedCadIds.Contains(hit.idOrIndex))
                    {
                        selectedCadIds.Remove(hit.idOrIndex);
                    }
                    else
                    {
                        selectedCadIds.Add(hit.idOrIndex);
                    }
                }
                else if (hit.kind == HitKind.Regular)
                {
                    if (toggle && selectedRegIdx.Contains(hit.idOrIndex))
                    {
                        selectedRegIdx.Remove(hit.idOrIndex);
                    }
                    else
                    {
                        selectedRegIdx.Add(hit.idOrIndex);
                    }
                }
            },
            clearExisting: !additive,
            invalidateVisual: true,
            notifySelectionChanged: true);
    }

    /// <summary>
    /// Applies an extend selection, selecting all pads between an anchor pad and a current hit pad.    
    /// This clears existing selections and then selects the range.
    /// </summary>
    /// <param name="anchorHit">The result of the hit test for the anchor pad (last single selected).</param>
    /// <param name="currentHit">The result of the hit test for the currently clicked pad.</param>      
    private void ApplyExtendSelection(HitResult anchorHit, HitResult currentHit)
    {
        // Determine the bounding rectangle covering both anchor and current hit.
        Point anchorCenter = GetPadCenter(anchorHit);
        Point currentCenter = GetPadCenter(currentHit);

        var worldRect = PadSelectionPolicy.ExtendBounds(
            new Point2(anchorCenter.X, anchorCenter.Y), new Point2(currentCenter.X, currentCenter.Y));

        SelectPadsInWorldRect(worldRect, additive: false);

        InvalidateVisual();
        RaiseSelectionChanged();
    }
    // Helper method to get the center of a pad.
    private Point GetPadCenter(HitResult hit)
    {
        if (hit.kind == HitKind.Cad)
        {
            foreach (var cad in CanvasCadPads)
            {
                if (cad.Id != hit.idOrIndex)
                {
                    continue;
                }

                return new Point(
                    (cad.Bounds.MinX + cad.Bounds.MaxX) / 2,
                    (cad.Bounds.MinY + cad.Bounds.MaxY) / 2);
            }
        }
        else if (hit.kind == HitKind.Regular && RegularPads is { Count: > 0 })
        {
            foreach (var pad in RegularPads)
            {
                if (pad.Index != hit.idOrIndex)
                {
                    continue;
                }

                return new Point(
                    (pad.Bounds.MinX + pad.Bounds.MaxX) / 2,
                    (pad.Bounds.MinY + pad.Bounds.MaxY) / 2);
            }
        }

        return new Point(0, 0);
    }

    /// <summary>
    /// Handles double-click events, which typically trigger a context menu or specific action for the clicked item.
    /// </summary>
    /// <param name="screenPoint">The screen coordinates of the double click.</param>
    /// <returns>True if the double click was handled, false otherwise.</returns>
    private bool HandleDoubleClick(Point screenPoint)
    {
        var hit = HitTest(screenPoint);
        if (hit.kind == HitKind.None)
        {
            ClearSelectionInternal(); // Clear selection if double-clicked on empty space.
            InvalidateVisual();
            return true;
        }

        CancelPendingSingleSelection(); // Cancel any pending single selections.
        var alreadySelected = IsHitSelected(hit);
        // If the item is not selected, or it's the only selected item, select it.
        if (!alreadySelected || _selectionState.SelectedCount <= 1)
        {
            ApplyHitSelection(hit, toggle: false, additive: false);
        }

        if (hit.kind == HitKind.Cad && ReferencePads?.ContainsKey(hit.idOrIndex) == true)
        {
            _selectionState.LastSingleSelectedPad = hit;
            return true;
        }

        // Raise context menu events based on the type of double-clicked item.
        if (hit.kind == HitKind.Cad && CadPads is { Count: > 0 })
        {
            var cad = CadPads.FirstOrDefault(p => p.Id == hit.idOrIndex);
            if (cad is not null)
            {
                CadPadContextRequested?.Invoke(this, new CadPadContextRequestedEventArgs(cad));
                return true;
            }
        }

        if (hit.kind == HitKind.Regular && RegularPads is { Count: > 0 })
        {
            var pad = RegularPads.FirstOrDefault(p => p.Index == hit.idOrIndex);
            if (pad is not null)
            {
                RegularPadActivated?.Invoke(this, new RegularPadContextRequestedEventArgs(pad));
                RegularPadContextRequested?.Invoke(this, new RegularPadContextRequestedEventArgs(pad));
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Schedules a single selection event after a short delay.
    /// This is used to differentiate between a click for selection and the start of a drag.
    /// </summary>
    private void SchedulePendingSingleSelection(HitResult hit)
    {
        CancelPendingSingleSelection(); // Ensure no other pending selection is active.

        _selectionState.PendingSingleHit = hit;
        _selectionState.PendingSelectionVersion = _selectionState.SelectionVersion; // Capture current selection version.
        _selectionState.PendingSingleTimer = new DispatcherTimer { Interval = _pendingSingleSelectionDelay };
        _selectionState.PendingSingleTimer.Tick += (_, _) =>
        {
            _selectionState.PendingSingleTimer?.Stop();
            _selectionState.PendingSingleTimer = null;
            ApplyPendingSingleSelection(); // Execute the pending selection after delay.
        };
        _selectionState.PendingSingleTimer.Start();
    }

    /// <summary>
    /// Cancels any currently scheduled single selection.
    /// </summary>
    private void CancelPendingSingleSelection()
    {
        _selectionState.PendingSingleTimer?.Stop();
        _selectionState.PendingSingleTimer = null;
        _selectionState.PendingSingleHit = null;
    }

    /// <summary>
    /// Applies the pending single selection if it's still valid (i.e., no other selection changes occurred).
    /// </summary>
    private void ApplyPendingSingleSelection()
    {
        if (_selectionState.PendingSingleHit is null) return;

        // If the selection changed since this pending selection was scheduled, invalidate it.
        if (_selectionState.SelectionVersion != _selectionState.PendingSelectionVersion)
        {
            _selectionState.PendingSingleHit = null;
            return;
        }

        var hit = _selectionState.PendingSingleHit.Value;
        _selectionState.PendingSingleHit = null;
        var position = _selectionState.LastClickPosition;
        ApplyHitSelection(hit, toggle: false, additive: false);
        _selectionState.LastClickPosition = position;
    }

    /// <summary>
    /// Checks if the item identified by <see cref="HitResult"/> is currently selected.
    /// </summary>
    /// <param name="hit">The hit test result.</param>
    /// <returns>True if the item is selected, false otherwise.</returns>
    private bool IsHitSelected(HitResult hit)
    {
        if (hit.kind == HitKind.Cad)
        {
            return _selectionState.SelectedCadIds.Contains(hit.idOrIndex);
        }

        if (hit.kind == HitKind.Regular)
        {
            return _selectionState.SelectedRegularIndices.Contains(hit.idOrIndex);
        }

        return false;
    }

    /// <summary>
    /// Applies a box selection to pads within the specified screen rectangle.
    /// </summary>
    /// <param name="screenRect">The selection rectangle in screen coordinates.</param>
    /// <param name="additive">If true, adds to existing selection; otherwise, clears previous selection.</param>
    /// <param name="regularOnly">If true, only regular pads are selected inside the box.</param>
    private void ApplyBoxSelection(Rect screenRect, bool additive, bool regularOnly)
    {
        // Convert screen rectangle corners to world coordinates.
        var worldA = ScreenToWorld(screenRect.TopLeft);
        var worldB = ScreenToWorld(screenRect.BottomRight);

        // Create a world-coordinate rectangle from the converted points.
        var wRect = new Rect2(
            Math.Min(worldA.X, worldB.X),
            Math.Min(worldA.Y, worldB.Y),
            Math.Max(worldA.X, worldB.X),
            Math.Max(worldA.Y, worldB.Y));

        SelectPadsInWorldRect(wRect, additive, regularOnly);
    }

    /// <summary>
    /// Selects all pads within the specified world-coordinate rectangle.
    /// </summary>
    /// <param name="wRect">The selection rectangle in world coordinates.</param>
    /// <param name="additive">If true, adds to existing selection; otherwise, clears previous selection.</param>
    /// <param name="regularOnly">If true, only regular pads are selected inside the rectangle.</param>
    private void SelectPadsInWorldRect(Rect2 wRect, bool additive, bool regularOnly = false)
    {
        var stopwatch = Stopwatch.StartNew();
        EnsureSelectionIndexes(regularOnly, ShowRegular);
        var result = PadCanvasSelectionEngine.SelectPadsInWorldRect(wRect, CreateQueryState(ShowCad, ShowRegular), regularOnly);
        if (!regularOnly && ReferenceFallback(result.CadIds.Count, result.RegularIndices.Count) is { } pads &&
            (!additive || (_selectionState.SelectedRegularIndices.Count == 0 && _selectionState.SelectedCadIds.All(pads.ContainsKey))))
        {
            result.CadIds = PadCanvasSelectionEngine.IntersectingCadIds(pads.Values, wRect).ToArray();
            result.CadCandidates += pads.Count;
        }

        stopwatch.Stop();
        ApplyRectangleSelectionResult(
            result.CadIds,
            result.RegularIndices,
            additive,
            regularOnly,
            stopwatch.ElapsedMilliseconds,
            result.CadCandidates,
            result.RegularCandidates,
            result.UsedCadIndex,
            result.UsedRegularIndex);
    }

    /// <summary>
    /// Clears all currently selected CAD and regular pads internally.
    /// </summary>
    private void ClearSelectionInternal(bool notify = true)
    {
        CommitSelectionMutation(
            static (_, _) => { },
            clearExisting: true,
            invalidateVisual: false,
            notifySelectionChanged: notify,
            afterMutation: () => RecordSelectionPerf(
                elapsedMs: 0,
                cadCandidates: 0,
                regularCandidates: 0,
                selectedCadCount: 0,
                selectedRegularCount: 0,
                usedCadIndex: false,
                usedRegularIndex: false,
                regularOnly: false,
                additive: false));
    }

    /// <summary>
    /// Public method to clear all selections and trigger a redraw.
    /// </summary>
    public void ClearSelection()
    {
        ClearSelectionInternal();
        InvalidateVisual();
    }

    /// <summary>
    /// Public method to programmatically set the current selection of pads.
    /// </summary>
    /// <param name="cadPadIds">The IDs of CAD pads to select.</param>
    /// <param name="regularPadIndices">The indices of regular pads to select.</param>
    public void SetSelection(IEnumerable<int> cadPadIds, IEnumerable<int> regularPadIndices)
    {
        ReplaceSelectionCore(
            cadPadIds,
            regularPadIndices,
            invalidateVisual: true,
            notifySelectionChanged: true,
            afterMutation: () => RecordSelectionPerf(
                elapsedMs: 0,
                cadCandidates: _selectionState.SelectedCadIds.Count,
                regularCandidates: _selectionState.SelectedRegularIndices.Count,
                selectedCadCount: _selectionState.SelectedCadIds.Count,
                selectedRegularCount: _selectionState.SelectedRegularIndices.Count,
                usedCadIndex: false,
                usedRegularIndex: false,
                regularOnly: false,
                additive: false));
    }

    private IReadOnlyDictionary<int, CadPad>? ReferenceFallback(int sensorCount, int regularCount) =>
        sensorCount == 0 && regularCount == 0 && ShowCad ? ReferencePads : null;

    /// <summary>Selects all sensor and regular pads, or visible references when both lists are empty.</summary>
    public void SelectAllPads()
    {
        var references = ReferenceFallback(CadPads?.Count ?? 0, RegularPads?.Count ?? 0);
        SetSelection(references?.Keys ?? CadPads?.Select(static pad => pad.Id) ?? [],
            RegularPads?.Select(static pad => pad.Index) ?? []);
    }

    /// <summary>
    /// Raises the <see cref="SelectionChanged"/> event, incrementing the selection version.
    /// </summary>
    private void RaiseSelectionChanged()
    {
        _selectionState.LastClickPosition = null;
        _selectionState.SelectionVersion++; // Increment version to invalidate old pending selections.
        OnVisibleDrawSelectionChanged();
        SelectionChanged?.Invoke(this, new PadCanvasSelectionChangedEventArgs(_selectionState.SelectedCadIds, _selectionState.SelectedRegularIndices));
    }

    /// <summary>
    /// Event arguments for when a context menu is requested for a regular pad.
    /// </summary>
    public sealed class RegularPadContextRequestedEventArgs : EventArgs
    {
        public RegularPadContextRequestedEventArgs(RegularPad pad) => Pad = pad;
        public RegularPad Pad { get; }
    }

    /// <summary>
    /// Event arguments for when a context menu is requested for a CAD pad.
    /// </summary>
    public sealed class CadPadContextRequestedEventArgs : EventArgs
    {
        public CadPadContextRequestedEventArgs(CadPad pad) => Pad = pad;
        public CadPad Pad { get; }
    }
}
