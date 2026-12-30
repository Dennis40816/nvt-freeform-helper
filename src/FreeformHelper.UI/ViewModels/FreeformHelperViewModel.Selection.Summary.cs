using FreeformHelper.Application.Services;
using FreeformHelper.UI.ViewModels.Selection;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private readonly Lazy<SelectionOwner> _selectionOwner;
    private SelectionOwner Selection => _selectionOwner.Value;

    private SelectionOwner CreateSelectionOwner()
    {
        return new SelectionOwner(
            new SelectionInteractionPorts(
                OnPropertyChanging, OnPropertyChanged,
                () => _grid, () => RegularPads,
                (cad, regular) => _selectionCoordinator.ApplyCanvasSelection(cad, regular),
                CanProceedWithPendingEdits, () => _selectionCoordinator.ClearSelection(CanvasHost),
                () => _inspectorPanel.QuickFocusQueryText,
                value => _inspectorPanel = _inspectorPanel with { QuickFocusQueryText = value },
                NotifyDxfEditPanelActionStateChanged, () => RefreshNotchCanvasPreview(showStatus: false),
                ClearNotchCanvasPreview, LogSelectionTimings,
                InteractionState.SelectedCadIdSet, () => DxfWorkspace.ReferencePads, InteractionState.SelectedRegularIndexSet),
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

    /// <summary>Gets or sets the single accepted selection summary.</summary>
    public SelectionSummary SelectionSummaryResult
    {
        get => Selection.SummaryResult;
        set => Selection.SummaryResult = value;
    }

    /// <summary>Gets the CAD sensor count for the current selection.</summary>
    public string CadSelectionText => SelectionSummaryResult.CadSelectionText;

    /// <summary>Gets the selected Regular range or count.</summary>
    public string RegularSelectionText => SelectionSummaryResult.RegularSelectionText;

    /// <summary>Gets the combined sensor and Regular selection details.</summary>
    public string SelectionDetailText => SelectionSummaryResult.SelectionDetailText;

    private void UpdateSelectedRangeSummary()
    {
        Selection.UpdateSelectedRangeSummary();
    }
}
