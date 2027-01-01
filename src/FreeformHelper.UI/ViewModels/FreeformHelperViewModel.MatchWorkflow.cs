using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels.Grid;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private MatchingWorkspaceViewModel CreateMatchingWorkspace() => new(
        new MatchingWorkspaceNotifications(OnPropertyChanging, OnPropertyChanged),
        new MatchingWorkflowOperations(
            CreateGridMatchingOwner,
            CreateManualSizingOwner,
            (setBusy, setProgress, operationAsync, onError, onStart) =>
                RunUiProgressOperationAsync("Match task", setBusy, setProgress, operationAsync, onError, onStart),
            () => _workflowData.LatestPadMatch,
            static (_, grid, settings, matchResult) => FreeformDetector.DetectAssignments(grid, settings, matchResult),
            summary => _workflowDispatch.Execution(WorkflowStepId.Step2Freeform).Present(summary, "Freeform stats"),
            summary => _logger.Info(System.Globalization.CultureInfo.InvariantCulture, "{0}", summary),
            ex => SetStatusError("Auto detect failed", ex),
            () => ClearWorkflowStep(WorkflowStepId.Step1Match),
            () => ClearWorkflowStep(WorkflowStepId.Step2Freeform),
            ClearNotchCanvasPreview,
            PushUndo,
            (x, y) => _projectFile.Settings.Grid.ReplacePerIcChannels(x, y),
            value => XChannels = value,
            value => YChannels = value,
            () => _settingsSuppression.EnterCascadeRebuild(),
            () => _undoSuppression.Enter(),
            () =>
            {
                if (!_isLoadingSettings) ApplySettingsOrchestration(nameof(CascadeIcSettings));
            }),
        new MatchingSettingsOperations(
            PushUndo,
            OnCoordinatePreferredAaOutlineLayerNameChanged),
        _settingsSuppression);

    private GridMatchingOwner CreateGridMatchingOwner() => new(
        new GridMatchingPorts(CreateGridStatePorts(), CreateGridEffectPorts(), CreateGridWorkflowPorts(),
            new GridMatchPorts(
                GetFilteredMatchInputs,
                GetActiveMatchInputs,
                CreateGridStatusPorts,
                Matching.RunGridMatchOperationAsync,
                Matching.RunFreeformOperationAsync,
                MatchingWorkspaceViewModel.MatchPadsInBackgroundAsync,
                () => _projectFile.Settings.Matching,
                () => AutoReplayStep2AfterProjectLoad,
                Matching.BuildStep2FreeformAssignmentsAsync,
                FreeformDetector.ApplyAssignments,
                grid => PadOverrideService.ApplyFreeformOverrides(_projectFile, grid),
                () => _projectFile.FreeformOverrides.Clear(),
                () => _projectFile.FreeformOverrides.Count > 0,
                ManualFreeformTagging.Apply,
                SyncManualFreeformOverrides,
                RebuildVisibleDxfIndexMap,
                links => Matching.MatchLinksForCanvas = links,
                result => Matching.FreeformAutoDetectResult = result,
                () => Matching.FreeformAutoDetectSummary,
                ex => _logger.Error(ex, "Match failed."))),
        CreateGridRebuildOwner(), _workflowDispatch.Execution(WorkflowStepId.Step1Match),
        _workflowDispatch.Execution(WorkflowStepId.Step2Freeform));

    private bool GetFilteredMatchInputs(string missingStatus, out CadPadSet cad, out RegularGrid grid) =>
        TryGetOperationCadAndGrid(DxfWorkspace.BuildFilteredCadPadSet, missingStatus, out cad, out grid);

    private bool GetActiveMatchInputs(string missingStatus, out CadPadSet cad, out RegularGrid grid) =>
        TryGetOperationCadAndGrid(CadDocument.BuildActiveCad, missingStatus, out cad, out grid);

    private GridStatusPorts CreateGridStatusPorts(string operationName)
    {
        var status = CreateStatusScope(operationName);
        return new GridStatusPorts(status.ReportProgress, status.ReportSuccess, status.ReportError);
    }

    /// <summary>
    /// Gets or sets a value indicating whether pad matching is currently running.
    /// </summary>
    public bool IsMatchingPads
    {
        get => Matching.IsMatchingPads;
        set => Matching.IsMatchingPads = value;
    }

    /// <summary>
    /// Gets or sets the current progress value (0-1) for pad matching.
    /// </summary>
    public double MatchProgress
    {
        get => Matching.MatchProgress;
        set => Matching.MatchProgress = value;
    }
}
