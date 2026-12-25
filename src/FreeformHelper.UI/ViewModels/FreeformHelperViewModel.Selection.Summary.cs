using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.ViewModels.Selection;
using SelectionSummaryModel = FreeformHelper.Application.Services.SelectionSummary;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private readonly Lazy<SelectionOwner<SelectionSummaryModel>> _selectionOwner;
    private SelectionOwner<SelectionSummaryModel> Selection => _selectionOwner.Value;

    private SelectionOwner<SelectionSummaryModel> CreateSelectionOwner()
    {
        return new SelectionOwner<SelectionSummaryModel>(
            new SelectionSummaryPorts<SelectionSummaryModel>(
                SelectionSummaryModel.Initial, ComputeSelectionSummary, ProjectSelectionSummary,
                OnPropertyChanging, OnPropertyChanged),
            new SelectionInteractionPorts(
                () => _grid, () => RegularPads,
                (cad, regular) => _selectionCoordinator.ApplyCanvasSelection(cad, regular),
                CanProceedWithPendingEdits, () => _selectionCoordinator.ClearSelection(CanvasHost),
                () => _inspectorPanel.QuickFocusQueryText,
                value => _inspectorPanel = _inspectorPanel with { QuickFocusQueryText = value },
                NotifyDxfEditPanelActionStateChanged, () => RefreshNotchCanvasPreview(showStatus: false),
                ClearNotchCanvasPreview, LogSelectionTimings,
                InteractionState.SelectedCadIdSet, id => DxfWorkspace.ReferencePads.ContainsKey(id), InteractionState.SelectedRegularIndexSet),
            new SelectionManualPorts(
                () => (ManualRowsRange, ManualColsRange),
                value => ManualRowsRange = value, value => ManualColsRange = value,
                () => (PendingColumnWidth, PendingRowHeight),
                value => PendingColumnWidth = value, value => PendingRowHeight = value,
                value => ManualRangeError = value,
                value => IsPendingColumnWidthMixed = value, value => IsPendingRowHeightMixed = value,
                () => _settingsSuppression.EnterManualSizingApply(), () => _undoSuppression.Enter(),
                UpdateManualRangeStatus),
            new SelectionInspectorPorts(
                () => _padInspectorRequests.NextSelectionRevision(), () => HasPadInspectorMultiSelection,
                CancelDeferredCadInspectorSnapshotRefresh, CancelDeferredRegularInspectorSnapshotRefresh,
                cadId => BuildCadPadInspectorSnapshot(cadId, includeExpensiveNotchDetails: false,
                    includeNotchRowEligibilityDetails: false, includeMatchDetails: false, includeRuleTrace: false),
                regularId => BuildRegularPadInspectorSnapshot(regularId, includeMatchDetails: false, includeRuleTrace: false),
                QueueDeferredCadInspectorSnapshotRefresh, QueueDeferredRegularInspectorSnapshotRefresh,
                snapshot => PadInspectorUi.Snapshot = snapshot),
            CreateSelectionLocator(), CreateSelectionPreviewRefreshOwner());
    }

    private SelectionSummaryModel ComputeSelectionSummary(
        RegularGrid? grid, IReadOnlyCollection<int> sensors, IReadOnlyCollection<int> regular)
    {
        var summary = SelectionSummaryUseCase.Compute(grid, sensors, regular);
        var selected = InteractionState.SelectedCadIdSet;
        var referenceCount = selected.Count - sensors.Count;
        if (referenceCount == 0) return summary;

        return summary with
        {
            ReferenceCount = referenceCount,
            ReferencePad = SelectedPadCount == 1 ? DxfWorkspace.ReferencePads[selected.First()] : null,
        };
    }

    private static SelectionSummaryFields ProjectSelectionSummary(SelectionSummaryModel summary) => new(
        summary.CadSelectionText, summary.RegularSelectionText, summary.SelectionDetailText,
        summary.ManualRowsRange, summary.ManualColsRange, summary.ManualRangeError,
        summary.PendingWidth, summary.PendingHeight, summary.WidthMixed, summary.HeightMixed);

    /// <summary>Gets or sets the single accepted selection summary.</summary>
    public SelectionSummaryModel SelectionSummaryResult
    {
        get => Selection.SummaryResult;
        set => Selection.SummaryResult = value;
    }

    public string CadSelectionText => Selection.CadSelectionText;
    public string RegularSelectionText => Selection.RegularSelectionText;
    public string SelectionDetailText => Selection.SelectionDetailText;

    private void UpdateSelectedRangeSummary() => Selection.UpdateSelectedRangeSummary();
}
