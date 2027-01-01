using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels.Grid;
using FreeformHelper.UI.ViewModels.Interaction;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private Task TriggerGridRebuildAsync(bool requestFit = false) => Matching.RequestGridRebuildAsync(requestFit);

    private GridRebuildOperations CreateGridRebuildOperations()
    {
        var useCase = new GridRebuildUseCase(Matching.RequestFitAfterNextRebuild, Matching.RebuildGridAsync);
        return new GridRebuildOperations(async requestFit =>
        {
            _workflowDispatch.MarkResultStaleFromStep(WorkflowStepId.Step1Match);
            await useCase.RequestAsync(requestFit);
        }, useCase.WaitForIdleAsync);
    }

    private void ClearPadMatchResult(bool clearRegularAssignments)
    {
        _workflowDispatch.MarkResultStaleFromStep(WorkflowStepId.Step1Match);
        Matching.ClearPadMatchResult(clearRegularAssignments);
    }

    private GridStatePorts CreateGridStatePorts() => new(
        Matching.ReadGrid,
        grid => Matching.Grid = grid,
        () => _cad is not null,
        () => Matching.RegularPads.Count,
        () => CadPads,
        () => _isLoadingSettings,
        () => _selectedCadIds.Count > 0,
        () => _selection.RegularIndices,
        () => _workflowData.LatestPadMatch,
        SetLatestPadMatchResult);

    private GridEffectPorts CreateGridEffectPorts() => new(
        () => ApplyUiToSettings(_projectFile.Settings),
        BumpNotchExportGridFingerprint,
        BumpNotchExportIndexFingerprint,
        InvalidateNotchCompensationCache,
        () => RefreshNotchCanvasPreview(showStatus: false),
        RefreshInspectorFromSelection,
        NotifySimulationWorkspaceSourceChanged,
        () => CanvasHost?.Invalidate(),
        () => CanvasHost?.FitToContent(),
        MarkUnsaved,
        SetStatus,
        OnPropertyChanged,
        (message, args) => _logger.Info(CultureInfo.InvariantCulture, message, args),
        (message, args) => _logger.Debug(CultureInfo.InvariantCulture, message, args));

    private GridWorkflowPorts CreateGridWorkflowPorts() => new(
        () => TryEnsureWorkflowStep(WorkflowStepId.Step2Freeform),
        (invalidate, move) => OnWorkflowStepCompleted(WorkflowStepId.Step1Match, invalidate, move),
        () => OnWorkflowStepChanged(WorkflowStepId.Step2Freeform, showStatus: false),
        move => OnWorkflowStepCompleted(WorkflowStepId.Step2Freeform, invalidateDownstream: false, moveToNextStep: move),
        () => ResetWorkflowFromStep(WorkflowStepId.Step1Match, showStatus: false));

    private GridRebuildOwner CreateGridRebuildOwner() => new(new GridRebuildPorts(
        CreateGridStatePorts(), CreateGridEffectPorts(), CreateGridWorkflowPorts(),
        new GridBuildPorts(
            RunGridRebuildOperationAsync,
            BuildGridSnapshotAsync,
            hint => Matching.CanvasHintText = hint,
            hint => DxfRegularSourceHint = hint,
            pads => Matching.RegularPads = pads,
            grid => RegularMask.Workflow.Refresh(grid),
            () => RegularMask.Workflow.ResetResult(grid: null),
            UpdateCadOutputFwDiffIndexing,
            DxfWorkspace.RefreshDxfRegularSourceHint,
            Matching.ResetFreeformAutoDetectStats,
            links => Matching.MatchLinksForCanvas = links),
        new GridSelectionPorts(
            () => _selection.SuppressClearOnRebuild,
            () => _selection.SuppressClearOnRebuild = false,
            () => _selectionCoordinator.ClearSelection(CanvasHost),
            UpdateSelectedRangeSummary),
        StartupPerfTracker.Mark));

    private Task RunGridRebuildOperationAsync(Func<Task> operationAsync) =>
        RunUiOperationAsync("Grid rebuild", operationAsync, ex =>
        {
            SetStatusError("Rebuild grid failed", ex);
            _logger.Error(ex, "Rebuild grid failed.");
        });

    private async Task<GridBuildOutcome> BuildGridSnapshotAsync()
    {
        var buildRequest = CreateGridRebuildBuildRequestSnapshot();
        var result = IsCadLoadCanvasOverlayVisible
            ? await Task.Run(() => GridRebuildOrchestrator.Build(buildRequest))
            : GridRebuildOrchestrator.Build(buildRequest);
        return new GridBuildOutcome(result.Success, result.Grid, result.StatusText, result.CanvasHint, result.DxfRegularSourceHint);
    }

    private GridRebuildBuildRequest CreateGridRebuildBuildRequestSnapshot()
    {
        var fullCadSnapshot = _cad;
        var boundsCadSnapshot = GridAlignmentMode == GridAlignmentMode.FromCadBounds
            ? DxfWorkspace.BuildCadPadSetForBounds()
            : fullCadSnapshot;

        return new GridRebuildBuildRequest
        {
            ProjectFile = GridRebuildOwner.CreateProjectSnapshot(_projectFile),
            Settings = GridRebuildOwner.CloneGridSettings(_projectFile.Settings.Grid),
            RegularSourceMode = RegularSourceMode,
            GridAlignmentMode = GridAlignmentMode,
            Cad = fullCadSnapshot,
            RegularSourceLayerName = SelectedRegularSourceLayerOption?.Name,
            HiddenCadPadIds = CadDocument.BuildEffectiveHiddenIds(),
            BuildCadPadSetForBounds = () => boundsCadSnapshot,
        };
    }
}
