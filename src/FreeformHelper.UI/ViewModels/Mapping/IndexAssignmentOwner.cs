// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.ViewModels.Undo;

namespace FreeformHelper.UI.ViewModels;

// UI thread only. Maps and groups are accepted results; Step4 retains its own notifications.
internal sealed class IndexAssignmentOwner
{
    private readonly IndexAssignmentInputs _inputs;
    private readonly IndexAssignmentPorts _ports;
    private readonly IndexMappingEffects _effects;
    private readonly IndexMappingNotifications _notifications;
    private Step4IndexState? _step4Index;
    private Dictionary<int, List<CadOutputFwDiffIndexAssignmentService.RowGroup>> _rowsByIc = [];

    public IndexAssignmentOwner(IndexAssignmentInputs inputs, IndexAssignmentPorts ports,
        IndexMappingEffects effects, IndexMappingNotifications notifications)
    {
        _inputs = inputs;
        _ports = ports;
        _effects = effects;
        _notifications = notifications;
        Settings = new(inputs, ports, effects, notifications, Maps.IcIndexByCadId);
    }

    public CadIndexMaps Maps { get; } = new();
    public FwAssignmentSettingsViewModel Settings { get; }
    public ObservableCollection<int> OverrideHintCadIds { get; private set; } = new();
    public ObservableCollection<int> AnchorHintCadIds { get; private set; } = new();
    public Step4IndexState Step4Index => _step4Index ??= new Step4IndexState(OnStep4ShiftDeltaChanged);
    public IReadOnlyList<Step4DuplicateDiffGroupViewModel> Step4DuplicateDiffGroups => Step4Index.DuplicateGroups.Groups;
    public bool HasStep4DuplicateDiffGroups => Step4DuplicateDiffGroups.Count > 0;

    private Dictionary<int, int> _cadOutputFwDiffIndexByCadId => Maps.OutputFwDiffIndexByCadId;
    private Dictionary<int, int> _cadDisplayIndexByCadId => Maps.DisplayIndexByCadId;
    private Dictionary<int, int> _cadIcIndexByCadId => Maps.IcIndexByCadId;

    public bool CanOffsetSelectedCadOutputFwDiffIndices =>
        DxfDiffShiftService.CanOffset(_inputs.SelectedCadIds(), _cadOutputFwDiffIndexByCadId, Step4Index.ShiftDelta);

    public string Step4DiffShiftSelectionSummary
    {
        get
        {
            var workflowSnapshot = _ports.ReadSnapshot();
            return DxfDiffShiftService.BuildSelectionSummary(
                _inputs.SelectedCadIds(), workflowSnapshot.CadOutputFwDiffIndexByCadId, Step4Index.ShiftDelta);
        }
    }

    public int? GetCadOutputFwDiffIndexOverride(int cadPadId)
    {
        return _inputs.Project().CadOutputFwDiffIndexOverrides.TryGetValue(cadPadId, out var index)
            ? index
            : null;
    }

    public void PushOverrideUndo(Action undo, string description) =>
        _effects.PushUndo(UndoOwner.ForDrawing(undo), description);

    public void SetCadOutputFwDiffIndexOverride(int cadPadId, int targetIndex)
    {
        var overrides = _inputs.Project().CadOutputFwDiffIndexOverrides;
        var result = DxfOverrideService.SetOverride(cadPadId, targetIndex, overrides, _cadIcIndexByCadId);
        if (!result.Changed)
        {
            return;
        }

        PushOverrideUndo(() =>
        {
            if (result.HadPrevious)
            {
                overrides[cadPadId] = result.PreviousIndex;
            }
            else
            {
                overrides.Remove(cadPadId);
            }

            foreach (var pair in result.ReplacedOverrides)
            {
                overrides[pair.Key] = pair.Value;
            }

            RefreshAfterIndexEdit();
        }, "CAD Output FW Diff override");

        RefreshAfterIndexEdit();
        _effects.Status(result.Message);
    }

    public void ClearCadOutputFwDiffIndexOverride(int cadPadId)
    {
        _effects.Status(ClearOverrides(cadPadId, includeMapping: false)
            ? $"CAD Output FW Diff override cleared: CAD {cadPadId}."
            : $"CAD Output FW Diff override clear: CAD {cadPadId} has no override.");
    }

    public bool ClearOverrides(int cadPadId, bool includeMapping)
    {
        var project = _inputs.Project();
        var diff = DxfOverrideService.ClearOverride(cadPadId, project.CadOutputFwDiffIndexOverrides);
        var mapping = includeMapping ? DxfOverrideService.ClearOverride(cadPadId, project.DxfRegularMappingOverrides) : default;
        if (!diff.HadPrevious && !mapping.HadPrevious) return false;

        Action refresh = diff.HadPrevious ? RefreshAfterIndexEdit : RefreshAfterMappingEdit;

        PushOverrideUndo(() =>
        {
            if (mapping.HadPrevious) project.DxfRegularMappingOverrides[cadPadId] = mapping.PreviousIndex;
            if (diff.HadPrevious) project.CadOutputFwDiffIndexOverrides[cadPadId] = diff.PreviousIndex;
            refresh();
        }, mapping.HadPrevious ? "Mapping override clear" : "CAD Output FW Diff override clear");

        refresh();
        return true;
    }

    public void RefreshAfterMappingEdit()
    {
        _effects.InvalidateDownstream();
        _effects.MarkUnsaved();
    }

    public bool IsCadOutputFwDiffIndexAnchorCadPad(int cadPadId)
    {
        return DxfOverrideService.IsAnchor(cadPadId, _cadIcIndexByCadId, _inputs.Project().CadOutputFwDiffIndexAnchorCadPadByIc);
    }

    public void SetCadOutputFwDiffIndexAnchorCadPad(int cadPadId)
    {
        if (!_cadIcIndexByCadId.TryGetValue(cadPadId, out var icIndex))
        {
            _effects.Status($"CAD Output FW Diff anchor ignored: CAD {cadPadId} is not visible.");
            return;
        }

        if (_inputs.Project().CadOutputFwDiffIndexAnchorCadPadByIc.TryGetValue(icIndex, out var currentAnchor) &&
            currentAnchor == cadPadId)
        {
            return;
        }

        Settings.CadOutputFwDiffIndexAnchorCadId = cadPadId;
    }

    public void ClearCadOutputFwDiffIndexAnchorCadPad(int cadPadId)
    {
        if (!_cadIcIndexByCadId.TryGetValue(cadPadId, out var icIndex))
        {
            _effects.Status($"CAD Output FW Diff anchor clear ignored: CAD {cadPadId} is not visible.");
            return;
        }

        var anchors = _inputs.Project().CadOutputFwDiffIndexAnchorCadPadByIc;
        if (!anchors.Remove(icIndex, out var anchor))
        {
            _effects.Status($"CAD Output FW Diff anchor clear: IC {icIndex + 1} has no anchor.");
            return;
        }

        var selected = Settings.CadOutputFwDiffIndexAnchorCadId;
        PushOverrideUndo(() =>
        {
            anchors[icIndex] = anchor;
            Settings.SetAnchorSelection(selected);
            RefreshAfterIndexEdit();
        }, "CAD Output FW Diff anchor clear");

        // Keep the stored selection in step with the project anchors, so selecting the same CAD again commits it.
        if (selected == anchor)
        {
            Settings.ResetAnchorSelection();
        }

        RefreshAfterIndexEdit();
        _effects.Status($"CAD Output FW Diff anchor cleared: IC {icIndex + 1} uses scan-order first CAD.");
    }

    private void RefreshAfterIndexEdit()
    {
        UpdateCadOutputFwDiffIndexing(_inputs.CadPads().ToList());
        _effects.InvalidateDownstream();
        _effects.NotifySourceChanged();
        _effects.MarkUnsaved();
    }

    public bool TryGetCadOutputFwDiffIndex(int cadPadId, out int dxfIndex)
    {
        return _cadOutputFwDiffIndexByCadId.TryGetValue(cadPadId, out dxfIndex);
    }

    public bool TryGetCadIcIndex(int cadPadId, out int icIndex)
    {
        return _cadIcIndexByCadId.TryGetValue(cadPadId, out icIndex);
    }

    public bool TryGetCadDisplayIndex(int cadPadId, out int displayIndex)
    {
        return _cadDisplayIndexByCadId.TryGetValue(cadPadId, out displayIndex);
    }

    public void SetLatestCadOutputFwDiffAssignmentDecisions(IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> decisions)
    {
        Maps.LatestAssignmentDecisionsByCadId = decisions;
        _ports.InvalidateSnapshot();
    }

    internal int OrderCount { get; private set; }

    private IReadOnlyList<CadPad> OrderPads(IReadOnlyList<CadPad> pads, ScanOrder order,
        Dictionary<int, (int Row, int Col)> cells)
    {
        OrderCount++;
        return DxfIndexAssigner.OrderPads(pads, _inputs.Grid(), order, cells);
    }

    public void UpdateCadOutputFwDiffIndexing(IReadOnlyList<CadPad> visiblePads)
    {
        var cells = new Dictionary<int, (int Row, int Col)>(visiblePads.Count);
        ScanOrder order = _inputs.ScanOrder();
        IReadOnlyList<CadPad> ordered = OrderPads(visiblePads, order, cells);
        _ports.SetCadPads(new ObservableCollection<CadPad>(ordered));
        _ports.SetFilteredCad(new CadPadSet(ordered));
        if (ordered.Count > 0)
        {
            _cadDisplayIndexByCadId.Clear();
            _cadIcIndexByCadId.Clear();
            const ScanOrder displayOrder = DxfIndexAssigner.DisplayOrder;
            IReadOnlyList<CadPad> display = order == displayOrder ? ordered : OrderPads(ordered, displayOrder, cells);
            for (int i = 0; i < display.Count; i++)
            {
                _cadDisplayIndexByCadId[display[i].Id] = i + 1;
            }

            _rowsByIc = CadOutputFwDiffIndexAssignmentService.PrepareRows(
                ordered, _inputs.Grid(), _inputs.Project().Settings.Grid, _cadIcIndexByCadId, cells);
        }

        RebuildVisibleDxfIndexMap(ordered);
        _ports.BumpCadFingerprint();
    }

    public void RebuildVisibleDxfIndexMap(IReadOnlyList<CadPad> ordered)
    {
        _cadOutputFwDiffIndexByCadId.Clear();
        Maps.AssignmentConflicts = Array.Empty<CadOutputFwDiffConflict>();
        if (ordered.Count == 0)
        {
            ResetVisibleDxfIndexMapToEmpty();
            return;
        }

        MigrateLegacyAnchorToPerIc();
        var autoMode = Settings.CadOutputFwDiffAutoMode;
        var strictMatchDiffByCadId = BuildCadStrictMatchDiffById(ordered, out var seedRegularCoverageByCadId);

        CadOutputFwDiffIndexAssignmentResult assignment = CadOutputFwDiffIndexAssignmentService.AssignGroups(
            _rowsByIc, _cadIcIndexByCadId, autoMode, strictMatchDiffByCadId, _inputs.Project().CadOutputFwDiffIndexOverrides);

        foreach (var pair in assignment.AssignedIndexByCadId)
        {
            _cadOutputFwDiffIndexByCadId[pair.Key] = pair.Value;
        }
        RefreshLatestCadOutputFwDiffAssignmentDecisions(ordered, allowCsvRepairAutoApply: true);
        assignment = ResolveAssignmentConflicts(assignment, ordered, strictMatchDiffByCadId, seedRegularCoverageByCadId);

        if (assignment.DuplicateOverrides > 0 ||
            assignment.InvalidOverrides > 0 ||
            assignment.AutoConflictCount > 0 ||
            assignment.AutoUnmatchedCount > 0 ||
            assignment.OverrideMismatchCount > 0)
        {
            _effects.Warn("Auto CAD Output FW Diff assignment issues. mode={0}, duplicateOverrides={1}, invalidOverrides={2}, autoConflicts={3}, autoUnmatched={4}, overrideMismatch={5}.",
                autoMode,
                assignment.DuplicateOverrides,
                assignment.InvalidOverrides,
                assignment.AutoConflictCount,
                assignment.AutoUnmatchedCount,
                assignment.OverrideMismatchCount);
            if (assignment.ConflictSamples.Count > 0)
            {
                _effects.Warn("Auto CAD Output FW Diff conflicts sample: {0}", string.Join("; ", assignment.ConflictSamples));
            }

            if (assignment.UnmatchedSamples.Count > 0)
            {
                _effects.Warn("Auto CAD Output FW Diff unmatched sample: {0}", string.Join("; ", assignment.UnmatchedSamples));
            }
        }

        RefreshCadOutputFwDiffVisualHints(ordered, _rowsByIc.Count, autoMode, assignment);
        RefreshStep4DuplicateDiffGroups(ordered);
        _ports.BumpIndexFingerprint();
        _ports.InvalidateSnapshot();
    }

    private CadOutputFwDiffIndexAssignmentResult ResolveAssignmentConflicts(
        CadOutputFwDiffIndexAssignmentResult assignment,
        IReadOnlyList<CadPad> ordered,
        Dictionary<int, int?> strictMatchDiffByCadId,
        Dictionary<int, double> seedRegularCoverageByCadId)
    {
        var resolved = CadOutputFwDiffIndexAssignmentService.ResolveConflicts(
            assignment with { AssignedIndexByCadId = _cadOutputFwDiffIndexByCadId }, _rowsByIc,
            _inputs.Project().CadOutputFwDiffIndexOverrides, strictMatchDiffByCadId, seedRegularCoverageByCadId);
        Maps.AssignmentConflicts = resolved.Conflicts;
        foreach (var cadId in resolved.ConflictCadPadIds)
        {
            _cadOutputFwDiffIndexByCadId.Remove(cadId);
        }

        if (resolved.Conflicts.Count > 0)
        {
            // The rebuild starts from seeds, so pads that kept a repaired diff keep their repaired source.
            var repaired = CadOutputFwDiffIndexAssignmentService.SelectAssignedAutoRepairedCadPadIds(
                Maps.LatestAssignmentDecisionsByCadId, _cadOutputFwDiffIndexByCadId);
            RefreshLatestCadOutputFwDiffAssignmentDecisions(ordered, repairedCadPadIds: repaired);
        }

        return resolved;
    }

    private void ResetVisibleDxfIndexMapToEmpty()
    {
        _rowsByIc.Clear();
        _cadDisplayIndexByCadId.Clear();
        _cadIcIndexByCadId.Clear();
        PublishVisualHints([], [], "CAD Output FW Diff assignment: no CAD output pads.");
        Step4Index.AssignmentCountText = "CAD Output FW Diff: no CAD output pads.";
        SetLatestCadOutputFwDiffAssignmentDecisions(new Dictionary<int, CadOutputFwDiffAssignmentDecision>());
        RefreshStep4DuplicateDiffGroups(Array.Empty<CadPad>());
        _ports.BumpIndexFingerprint();
        _ports.InvalidateSnapshot();
    }

    private Dictionary<int, int?> BuildCadStrictMatchDiffById(IReadOnlyList<CadPad> ordered,
        out Dictionary<int, double> seedRegularCoverageByCadId) =>
        CadBestMatchSeedService.BuildCadStrictMatchDiffById(ordered, _inputs.Grid(), _inputs.MatchLinks(),
            _cadIcIndexByCadId, _inputs.ActiveMask(), out seedRegularCoverageByCadId);

    private void MigrateLegacyAnchorToPerIc()
    {
        var project = _inputs.Project();
        var legacyAnchorCadId = project.CadOutputFwDiffIndexAnchorCadPadId;
        var anchorsByIc = project.CadOutputFwDiffIndexAnchorCadPadByIc;
        var (icIndex, clearLegacyAnchor) = CadOutputFwDiffIndexAssignmentService.ResolveLegacyAnchor(
            legacyAnchorCadId, anchorsByIc, _cadIcIndexByCadId);
        if (icIndex.HasValue)
        {
            anchorsByIc[icIndex.Value] = legacyAnchorCadId!.Value;
        }

        if (clearLegacyAnchor)
        {
            project.CadOutputFwDiffIndexAnchorCadPadId = null;
        }
    }

    private void RefreshCadOutputFwDiffVisualHints(
        IReadOnlyList<CadPad> ordered,
        int icCount,
        CadOutputFwDiffAutoMode autoMode,
        CadOutputFwDiffIndexAssignmentResult assignment)
    {
        var hints = DxfIndexHintsBuilder.Build(
            ordered.Select(p => p.Id).ToHashSet(),
            _inputs.Project().CadOutputFwDiffIndexOverrides,
            _inputs.Project().CadOutputFwDiffIndexAnchorCadPadByIc,
            _inputs.ScanOrder(),
            icCount,
            autoMode,
            assignment);
        PublishVisualHints(hints.OverrideCadIds, hints.AnchorCadIdsForCanvas, hints.Summary);
        var unassigned = CadOutputFwDiffIndexAssignmentService.CountUnassigned(ordered, _cadOutputFwDiffIndexByCadId);
        Step4Index.AssignmentCountText = hints.AssignmentCountText + (unassigned > 0 ? $" · {unassigned} unresolved" : string.Empty);
    }

    // Each publication replaces both lists, so the canvas bindings refresh even when the content is equal.
    private void PublishVisualHints(IEnumerable<int> overrideCadIds, IEnumerable<int> anchorCadIds, string summary)
    {
        _notifications.Changing(nameof(FreeformHelperViewModel.CadOutputFwDiffIndexOverrideCadIds));
        OverrideHintCadIds = new(overrideCadIds);
        _notifications.Changed(nameof(FreeformHelperViewModel.CadOutputFwDiffIndexOverrideCadIds));
        _notifications.Changing(nameof(FreeformHelperViewModel.CadOutputFwDiffIndexAnchorCadIdsForCanvas));
        AnchorHintCadIds = new(anchorCadIds);
        _notifications.Changed(nameof(FreeformHelperViewModel.CadOutputFwDiffIndexAnchorCadIdsForCanvas));
        Settings.CadOutputFwDiffAssignmentSummary = summary;
    }

    private void RefreshLatestCadOutputFwDiffAssignmentDecisions(
        IReadOnlyList<CadPad> ordered,
        bool allowCsvRepairAutoApply = false,
        IReadOnlyList<int>? repairedCadPadIds = null)
    {
        var grid = _inputs.Grid();
        if (grid is null || _inputs.MatchLinks().Count == 0)
        {
            SetLatestCadOutputFwDiffAssignmentDecisions(new Dictionary<int, CadOutputFwDiffAssignmentDecision>());
            return;
        }

        var regularPadById = grid.Pads.ToDictionary(static pad => pad.RegularPadId);
        var decisions = DxfRegularMaskAuditService.BuildAssignmentDecisions(
            ordered,
            _inputs.MatchLinks(),
            regularPadById,
            _cadIcIndexByCadId,
            _inputs.ActiveMask(),
            _cadOutputFwDiffIndexByCadId,
            _inputs.Project().CadOutputFwDiffIndexOverrides);
        if (allowCsvRepairAutoApply)
        {
            decisions = TryAutoApplyCsvRepairSuggestions(ordered, regularPadById, decisions);
        }

        if (repairedCadPadIds is { Count: > 0 })
        {
            decisions = CadOutputFwDiffIndexAssignmentService.MarkAutoRepaired(decisions, repairedCadPadIds);
        }

        SetLatestCadOutputFwDiffAssignmentDecisions(CadOutputFwDiffIndexAssignmentService.DropHeldRepairSuggestions(
            decisions, _cadOutputFwDiffIndexByCadId, _cadIcIndexByCadId, Maps.AssignmentConflicts, Settings.CadOutputFwDiffAutoMode));
    }

    private IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> TryAutoApplyCsvRepairSuggestions(
        IReadOnlyList<CadPad> ordered,
        IReadOnlyDictionary<int, RegularPad> regularPadById,
        IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> decisions)
    {
        var activeMaskPadIds = _inputs.ActiveMask();
        if (activeMaskPadIds is null || activeMaskPadIds.Count == 0)
        {
            return decisions;
        }

        if (decisions.Count == 0)
        {
            return decisions;
        }

        var appliedCadIds = CadOutputFwDiffIndexAssignmentService.SelectRepairs(
            decisions,
            _inputs.Project().CadOutputFwDiffIndexOverrides,
            _cadOutputFwDiffIndexByCadId,
            _cadIcIndexByCadId);

        if (appliedCadIds.Count == 0)
        {
            return decisions;
        }

        var refreshed = DxfRegularMaskAuditService.BuildAssignmentDecisions(
            ordered,
            _inputs.MatchLinks(),
            regularPadById,
            _cadIcIndexByCadId,
            activeMaskPadIds,
            _cadOutputFwDiffIndexByCadId,
            _inputs.Project().CadOutputFwDiffIndexOverrides);
        var refreshedByCadId = CadOutputFwDiffIndexAssignmentService.MarkAutoRepaired(refreshed, appliedCadIds);

        _effects.Info(
            "Auto-applied csv local repair suggestions: count={0}, samples={1}.",
            appliedCadIds.Count,
            string.Join(", ", appliedCadIds.Take(5)));
        return refreshedByCadId;
    }

    public CadOutputFwDiffAssignmentDecisionSummarySnapshot GetCadOutputFwDiffAssignmentDecisionSummarySnapshot()
        => DxfAssignmentSummaryBuilder.Build(
            _ports.ReadSnapshot().CadOutputFwDiffAssignmentDecisionsByCadId.Values.ToArray());

    public void RefreshStep4DuplicateDiffGroups(
        IReadOnlyList<CadPad>? orderedVisiblePads = null,
        DxfDuplicateGroupInputs? workflowSnapshot = null)
    {
        var orderedPads = orderedVisiblePads ?? _inputs.CadPads().ToList();
        workflowSnapshot ??= _ports.ReadSnapshot();
        var result = DxfDuplicateGroupBuilder.Build(
            orderedPads,
            workflowSnapshot,
            _inputs.Grid());
        Step4Index.ReplaceDuplicateGroups(result);
        _notifications.Changed(nameof(Step4DuplicateDiffGroups));
        _notifications.Changed(nameof(HasStep4DuplicateDiffGroups));
    }

    public void SelectStep4DuplicateDiffGroup(Step4DuplicateDiffGroupViewModel? group)
    {
        if (group is null || group.CadPadIds.Count == 0)
        {
            return;
        }

        _effects.Locate(
            group.CadPadIds,
            Array.Empty<int>(),
            focusSelection: true,
            notVisibleStatus: $"Duplicate CAD Output FW Diff IC{group.IcIndex + 1}/diff{group.DiffIndex} is not visible.",
            successStatusBuilder: (cadCount, _) =>
                $"Duplicate CAD Output FW Diff focused: IC{group.IcIndex + 1}/diff{group.DiffIndex} ({cadCount} CAD pad(s)).");
    }

    private void OnStep4ShiftDeltaChanged()
    {
        _notifications.Changed(nameof(CanOffsetSelectedCadOutputFwDiffIndices));
        _notifications.Changed(nameof(Step4DiffShiftSelectionSummary));
    }

    public void OffsetSelectedCadOutputFwDiffIndices()
    {
        var workflowSnapshot = _ports.ReadSnapshot();
        var plan = CadOutputFwDiffIndexShiftService.BuildSelectedShiftPlan(
            _inputs.SelectedCadIds(), workflowSnapshot.CadOutputFwDiffIndexByCadId,
            workflowSnapshot.CadIcIndexByCadId, Step4Index.ShiftDelta, out var delta);
        var result = DxfDiffShiftService.ApplyShift(plan, _inputs.Project().CadOutputFwDiffIndexOverrides);
        if (!plan.IsSuccessful)
        {
            _effects.Status(plan.Message);
            return;
        }

        var overrides = _inputs.Project().CadOutputFwDiffIndexOverrides;
        var previousOverrides = result.PreviousOverrides;
        if (result.ChangedCount == 0)
        {
            _effects.Status("CAD Output FW Diff offset: selected CAD pads already match the requested offset.");
            return;
        }

        PushOverrideUndo(() =>
        {
            overrides.Clear();
            foreach (var pair in previousOverrides)
            {
                overrides[pair.Key] = pair.Value;
            }

            RefreshAfterIndexEdit();
        }, "CAD Output FW Diff offset");

        RefreshAfterIndexEdit();
        _effects.Status(plan.Message);
        _effects.Info(
            "Diff idx batch shift applied. selected={0}, delta={1}, missing={2}.",
            plan.ShiftedDiffByCadId.Count,
            delta,
            plan.MissingCadPadIds.Count);
    }

}
