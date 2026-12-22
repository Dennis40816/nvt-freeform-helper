using System.Collections.ObjectModel;
using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private IndexMappingOwner IndexMapping => DxfWorkspace.IndexMapping;

    private IndexMappingOwner CreateIndexMappingOwner()
    {
        var notifications = new IndexMappingNotifications(name => OnPropertyChanging(name), name => OnPropertyChanged(name));
        var inputs = new IndexAssignmentInputs(() => _projectFile, () => _grid, () => CadPads,
            () => RegularPads, () => _workflowData.LatestPadMatch.CadToRegular,
            () => RegularMask.Workflow.ActiveRegularPadIds, () => SelectedScanOrder,
            () => CadOutputFwDiffAutoMode, () => _selectedCadIds);
        var effects = new IndexMappingEffects(SetStatus, MarkUnsaved,
            () => InvalidateDownstreamFromStep4(showStatus: false), NotifySimulationWorkspaceSourceChanged,
            PushUndo, (cad, regular, focus, missing, success) => TryLocateSelection(cad, regular, focus, missing, success),
            (message, arguments) => _logger.Info(CultureInfo.InvariantCulture, message, arguments),
            (message, arguments) => _logger.Warn(CultureInfo.InvariantCulture, message, arguments));
        var assignmentPorts = new IndexAssignmentPorts(ReadIndexMappingSnapshot,
            pads => CadPads = pads, cad => CadDocument.PublishFilteredCad(cad),
            BumpNotchExportCadFingerprint, BumpNotchExportIndexFingerprint, InvalidateWorkflowDataSnapshot,
            ids => CadOutputFwDiffIndexOverrideCadIds = ids,
            ids => CadOutputFwDiffIndexAnchorCadIdsForCanvas = ids,
            summary => CadOutputFwDiffAssignmentSummary = summary,
            () => CadOutputFwDiffIndexAnchorCadId, value => CadOutputFwDiffIndexAnchorCadId = value,
            () => _settingsSuppression.EnterDxfIndexAnchorChange(), () => _undoSuppression.Enter());
        var ports = new IndexMappingPorts(PrepareIndexMappingInputs, DxfWorkspace.RunIndexMappingOperationAsync,
            () => ApplyUiToSettings(_projectFile.Settings),
            () => OnWorkflowStepChanged(WorkflowStepId.Step4IndexDiagnostics), AnalyzeIndexMappingReportAsync,
            () => OpenIndexMappingReportAsync is not null, DxfWorkspace.OpenMappingReportAsync,
            () => OnWorkflowStepCompleted(WorkflowStepId.Step4IndexDiagnostics,
                invalidateDownstream: false, moveToNextStep: false));
        return new IndexMappingOwner(inputs, ports, effects, notifications,
            new IndexAssignmentOwner(inputs, assignmentPorts, effects, notifications),
            _workflowDispatch.Execution(WorkflowStepId.Step4IndexDiagnostics));
    }

    private IndexMappingAnalysisInput? PrepareIndexMappingInputs(Action onCadUnavailable)
        => TryGetOperationCadAndGrid(DxfWorkspace.BuildFilteredCadPadSet, "Step 4: import DXF and build grid first.",
            onCadUnavailable, out var cad, out var grid) ? new(cad, grid) : null;

    private DxfIndexingOperations CreateDxfIndexingOperations() => new(
        CreateIndexMappingOwner,
        (setBusy, setProgress, operationAsync, onStart) =>
            RunUiProgressOperationAsync("DXF/Regular mapping analysis", setBusy, setProgress,
                operationAsync, ex =>
                {
                    SetStatusError("Mapping analyze failed", ex);
                    _logger.Error(ex, "Mapping analyze failed.");
                }, onStart),
        () => DxfRegularMappingSummary,
        report => report.Editing.AttachProject(this),
        report => OpenIndexMappingReportAsync!(report));

    private Task<DxfRegularMappingResult> AnalyzeIndexMappingReportAsync(
        CadPadSet cadVisible, RegularGrid grid, Action<double> reportProgress)
    {
        var workflowSnapshot = BuildWorkflowDataSnapshot();
        return Task.Run(() => DxfRegularMappingUseCase.Analyze(
            cadVisible, grid, _projectFile.Settings, _projectFile.DxfRegularMappingOverrides,
            workflowSnapshot.CadOutputFwDiffIndexByCadId, workflowSnapshot.CadToRegularByCadId,
            workflowSnapshot.CadIcIndexByCadId, workflowSnapshot.ActiveRegularVisibilityMaskPadIds,
            workflowSnapshot.CadOutputFwDiffAssignmentDecisionsByCadId, reportProgress));
    }

    private Task AnalyzeIndexMappingAsync() => DxfWorkspace.AnalyzeIndexMappingAsync();

    /// <summary>Gets or sets the accepted DXF/Regular mapping diagnostics result.</summary>
    public MappingDiagnosticsResult MappingDiagnosticsResult
    {
        get => IndexMapping.MappingDiagnosticsResult;
        set => IndexMapping.MappingDiagnosticsResult = value;
    }

    /// <summary>Gets the summary message for DXF/Regular mapping analysis.</summary>
    public string DxfRegularMappingSummary => _workflowDispatch.Execution(WorkflowStepId.Step4IndexDiagnostics)
        .Present(IndexMapping.DxfRegularMappingSummary, "Diagnostics");

    /// <summary>Gets the observable collection of detailed DXF/Regular mapping issues.</summary>
    public ObservableCollection<string> DxfRegularMappingIssues => IndexMapping.DxfRegularMappingIssues;

    /// <summary>Gets a value indicating whether any DXF/Regular mapping issues were found.</summary>
    public bool HasDxfRegularMappingIssues => IndexMapping.HasDxfRegularMappingIssues;

    /// <summary>
    /// Gets or sets a value indicating whether index mapping diagnostics are currently running.
    /// </summary>
    public bool IsAnalyzingIndexMapping
    {
        get => DxfWorkspace.IsAnalyzingIndexMapping;
        set => DxfWorkspace.IsAnalyzingIndexMapping = value;
    }

    /// <summary>
    /// Gets or sets the current progress value (0-1) for index mapping diagnostics.
    /// </summary>
    public double IndexMappingProgress
    {
        get => DxfWorkspace.IndexMappingProgress;
        set => DxfWorkspace.IndexMappingProgress = value;
    }

    private void UpdateCadOutputFwDiffIndexing(IReadOnlyList<CadPad> visiblePads)
        => IndexMapping.Assignment.UpdateCadOutputFwDiffIndexing(visiblePads);

    private void RebuildVisibleDxfIndexMap(IReadOnlyList<CadPad> ordered)
        => IndexMapping.Assignment.RebuildVisibleDxfIndexMap(ordered);
}
