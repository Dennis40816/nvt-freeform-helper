using System.Collections.ObjectModel;
using System.Windows.Input;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.Workspaces;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel : IWorkflowDispatchPort, IWorkspaceNavigationSource,
    IDxfWorkspace, IMatchingWorkspace, INotchWorkspace
{
    private const string NotchExportNotRunSummary = "Notch export: not run.";
    private readonly AsyncGeneration _notchFinalProjection = new();
    private readonly WorkflowDispatchCoordinator _workflowDispatch;
    private readonly WorkspaceNavigationPresentation _workspaceNavigation;
    private readonly WorkspaceToggleRegistry _workspaceToggleRegistry;

    private void MoveToWorkflowStep(WorkspaceWorkStep step) => MoveToWorkflowStep(step switch
    {
        WorkspaceWorkStep.Step1Match => WorkflowStepId.Step1Match,
        WorkspaceWorkStep.Step2Freeform => WorkflowStepId.Step2Freeform,
        WorkspaceWorkStep.Step3NotchPreview => WorkflowStepId.Step3NotchPreview,
        _ => WorkflowStepId.Step5Export,
    });

    private void MoveToWorkflowStep(WorkflowStepId step) => _workflowDispatch.MoveToWorkflowStep(step);

    private void OnWorkflowStepChanged(WorkflowStepId changedStep, bool showStatus = false)
        => _workflowDispatch.OnWorkflowStepChanged(changedStep, showStatus);

    private void OnWorkflowStepCompleted(WorkflowStepId completedStep, bool invalidateDownstream, bool moveToNextStep)
        => _workflowDispatch.OnWorkflowStepCompleted(completedStep, invalidateDownstream, moveToNextStep);

    private void ResetWorkflowFromStep(WorkflowStepId changedStep, bool showStatus = false)
        => _workflowDispatch.ResetWorkflowFromStep(changedStep, showStatus);

    private void InvalidateDownstreamFromStep2(bool showStatus)
        => _workflowDispatch.InvalidateResultFromStep(WorkflowStepId.Step2Freeform, showStatus);

    private void InvalidateDownstreamFromStep3(bool showStatus)
        => _workflowDispatch.InvalidateResultFromStep(WorkflowStepId.Step3NotchPreview, showStatus);

    private void InvalidateDownstreamFromStep4(bool showStatus)
        => _workflowDispatch.InvalidateResultFromStep(WorkflowStepId.Step4IndexDiagnostics, showStatus);

    internal Task<WorkflowStepExecutionResult> RunWorkflowStepAsync(WorkflowStepId step)
        => _workflowDispatch.RunWorkflowStepAsync(step);

    internal WorkflowStepExecutionResult ClearWorkflowStep(WorkflowStepId step)
        => _workflowDispatch.ClearWorkflowStep(step);

    private void ClearStep2ResultCore()
    {
        if (_grid is not null)
        {
            foreach (RegularPad regularPad in _grid.Pads)
            {
                regularPad.ApplyFreeform(FreeformType.None);
            }

            BumpNotchExportGridFingerprint();
        }

        _projectFile.FreeformOverrides.Clear();
        ResetFreeformAutoDetectStats();
        NotifySimulationWorkspaceSourceChanged();
        CanvasHost?.Invalidate();
    }

    private void ClearStep3ResultCore()
    {
        InvalidateNotchCompensationCache();
        ClearNotchCanvasPreview();
    }

    private void ClearStep4ResultCore()
    {
        MappingDiagnosticsResult = MappingDiagnosticsResult.CreateNotRun();
        IndexMappingProgress = 0;
    }

    private void ClearStep5ResultCore()
    {
        ClearStep5ProjectedResultCore();
        NotchExportProgress = 0.0;
        NotchExportProgressText = "Idle.";
        IsNotchExporting = false;
        _notchExportGenerationCacheService.Clear();
    }

    private void ClearStep5ProjectedResultCore(bool clearPresentation = true)
    {
        _notchFinalProjection.Next();
        _notchExportGenerationCacheService.InvalidateCadAllocationProjectedRowCount();
        if (!clearPresentation) return;
        NotchExportSummary = NotchExportNotRunSummary;
        _notchCache.LastGeneratedTable = null;
        ClearNotchValidation();
    }

    private string FreeformExecutionSummary => _workflowDispatch.Execution(WorkflowStepId.Step2Freeform)
        .Present(FreeformAutoDetectResult.Summary, "Freeform stats");

    object IWorkflowDispatchPort.ProjectIdentity => _projectFile;
    void IWorkflowDispatchPort.NotifyWorkflowResultsChanged(WorkflowStepId step)
    {
        // Step 1 has no case: the Match summary follows the canvas links and is announced with them.
        switch (step)
        {
            case WorkflowStepId.Step2Freeform: OnPropertyChanged(nameof(FreeformAutoDetectSummary)); break;
            case WorkflowStepId.Step4IndexDiagnostics: OnPropertyChanged(nameof(DxfRegularMappingSummary)); break;
        }
    }
    void IWorkflowDispatchPort.InvalidateWorkflowDependents(WorkflowStepId step) => _workflowDispatch.MarkDownstreamStale(step);
    WorkflowStateSnapshot IWorkflowDispatchPort.BuildWorkflowStateSnapshot() => BuildWorkflowStateSnapshot();
    bool IWorkflowDispatchPort.CanAdvanceTo(WorkflowStepId step) => TryEnsureWorkflowStep(step, suppressStatus: true);
    void IWorkflowDispatchPort.SetStatus(string message) => SetStatus(message);
    void IWorkflowDispatchPort.InvalidateCanvas() => CanvasHost?.Invalidate();
    void IMatchingWorkspace.ClearStep1Result()
    {
        ClearNotchCanvasPreview();
        GridMatching.Rebuild.ClearPadMatchResult(clearRegularAssignments: true);
    }
    void IMatchingWorkspace.ClearStep2Result() => ClearStep2ResultCore();
    void INotchWorkspace.ClearStep3Result() => ClearStep3ResultCore();
    void IDxfWorkspace.ClearStep4Result() => ClearStep4ResultCore();
    void INotchWorkspace.ClearStep5Result() => ClearStep5ResultCore();
    void INotchWorkspace.RefreshStep3Preview() => RefreshNotchCanvasPreview(showStatus: true);
    Task IMatchingWorkspace.MatchAsync() => MatchAsync();
    Task IMatchingWorkspace.AutoDetectFreeformsAsync() => AutoDetectFreeformsAsync();
    Task IDxfWorkspace.AnalyzeIndexMappingAsync() => AnalyzeIndexMappingAsync();

    void IWorkflowDispatchPort.ApplyExpansion(WorkflowStepExpansionState expansion)
        => _workflowPanelState.ApplyExpansion(expansion.IsStep1Expanded, expansion.IsStep2Expanded,
            expansion.IsStep3Expanded, expansion.IsStep4Expanded, expansion.IsStep5Expanded, expansion.IsStep6Expanded);

    public ObservableCollection<WorkspaceHeaderItem> WorkspaceHeaderItems
    {
        get => _workspaceToggleRegistry.WorkspaceHeaderItems;
        set => _workspaceToggleRegistry.WorkspaceHeaderItems = value;
    }

    public string WorkspacePrimaryActionText => _workspaceNavigation.WorkspacePrimaryActionText;
    public ICommand WorkspacePrimaryActionCommand => _workspaceNavigation.WorkspacePrimaryActionCommand;
    public string WorkspaceWorkHint => _workspaceNavigation.WorkspaceWorkHint;
    public string WorkspaceMatchSummary => _workspaceNavigation.WorkspaceMatchSummary;
    public string ManualOverrideHint => _workspaceNavigation.ManualOverrideHint;
    public string ToFullPreviewToggleHint => _workspaceNavigation.ToFullPreviewToggleHint;
    public string DxfCheckHeaderText => _workspaceNavigation.DxfCheckHeaderText;
    public string DxfEditsHeaderText => DxfEdit.DxfEditsHeaderText;
    public string DxfRotationScopeHint => DxfEdit.DxfRotationScopeHint;
    public string ValidationTraceHint => _workspaceNavigation.ValidationTraceHint;

    private void NotifyWorkspaceLayoutChanged(string? propertyName) => _workspaceNavigation.NotifyWorkspaceLayoutChanged(propertyName);
    private void SelectWorkspaceWorkStep(WorkspaceWorkStep step) => _workspaceNavigation.SelectWorkspaceWorkStep(step);

    bool IWorkspaceNavigationSource.HasCad => GetWorkflowStateSnapshot().HasCad;
    bool IWorkspaceNavigationSource.HasMatchLinks => MatchLinksForCanvas.Count > 0;
    WorkspaceWorkStep IWorkspaceNavigationSource.WorkStep
    {
        get => _inspectorPanel.WorkStep;
        set => _inspectorPanel = _inspectorPanel with { WorkStep = value };
    }
    int IWorkspaceNavigationSource.SelectedRegularCount => SelectionSummaryResult.RegularCount;
    bool IWorkspaceNavigationSource.IsCheckingDxfOverlap => DxfWorkspace.IsCheckingDxfOverlap;
    bool IWorkspaceNavigationSource.HasDxfOverlapIssues => DxfWorkspace.HasDxfOverlapIssues;
    int IWorkspaceNavigationSource.DxfOverlapIssueCount => DxfWorkspace.DxfOverlapIssueCount;
    bool IWorkspaceNavigationSource.IsDxfOverlapNotRun => DxfWorkspace.DxfOverlapSummary == DxfOverlapResult.NotRunSummary;
}
