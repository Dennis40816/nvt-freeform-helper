// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Workspaces;

namespace FreeformHelper.UI.Services;

/// <summary>Dispatches run, clear and navigation effects in their existing synchronous order.</summary>
internal sealed class WorkflowDispatchCoordinator(
    IWorkflowDispatchPort port,
    IDxfWorkspace dxf,
    IMatchingWorkspace matching,
    INotchWorkspace notch)
{
    private readonly Dictionary<WorkflowStepId, WorkflowExecutionState> _results = Enum.GetValues<WorkflowStepId>()
        .ToDictionary(static step => step, step => new WorkflowExecutionState(() => port.ProjectIdentity,
            () => port.NotifyWorkflowResultsChanged(step), () => port.InvalidateWorkflowDependents(step)));

    internal WorkflowExecutionState Execution(WorkflowStepId step) => _results[step];

    internal void MarkDownstreamStale(WorkflowStepId step)
    {
        foreach (var dependent in WorkflowPipelineService.GetDownstreamStepsToInvalidate(step))
        {
            Execution(dependent).Invalidate();
        }
    }

    internal void MarkResultStaleFromStep(WorkflowStepId step)
    {
        Execution(step).Invalidate();
        MarkDownstreamStale(step);
    }

    internal void InvalidateResultFromStep(WorkflowStepId step, bool showStatus = false)
    {
        Execution(step).Invalidate();
        OnWorkflowStepChanged(step, showStatus);
    }

    internal void MoveToWorkflowStep(WorkflowStepId step)
    {
        port.ApplyExpansion(WorkflowPipelineService.BuildExpansionState(step));
    }

    private void TryMoveToNextWorkflowStep(WorkflowStepId completedStep)
    {
        if (!WorkflowPipelineService.TryGetNextStepOnSuccess(completedStep, out var nextStep))
        {
            return;
        }

        if (port.CanAdvanceTo(nextStep))
        {
            MoveToWorkflowStep(nextStep);
        }
    }

    internal void OnWorkflowStepChanged(WorkflowStepId changedStep, bool showStatus = false)
    {
        InvalidateDownstreamFromStep(changedStep, showStatus);
    }

    internal void OnWorkflowStepCompleted(
        WorkflowStepId completedStep,
        bool invalidateDownstream,
        bool moveToNextStep)
    {
        Execution(completedStep).Complete();
        if (invalidateDownstream)
        {
            OnWorkflowStepChanged(completedStep, showStatus: false);
        }

        if (moveToNextStep)
        {
            TryMoveToNextWorkflowStep(completedStep);
        }
    }

    internal void ResetWorkflowFromStep(WorkflowStepId changedStep, bool showStatus = false)
    {
        Execution(changedStep).Invalidate();
        OnWorkflowStepChanged(changedStep, showStatus);
        MoveToWorkflowStep(changedStep);
    }

    private void InvalidateDownstreamFromStep(WorkflowStepId changedStep, bool showStatus)
    {
        var steps = WorkflowPipelineService.GetDownstreamStepsToInvalidate(changedStep);
        foreach (var step in steps)
        {
            Execution(step).Invalidate();
            ClearStepResultCore(step);
        }

        if (!showStatus)
        {
            return;
        }

        var message = WorkflowPipelineService.GetInvalidationStatusMessage(changedStep);
        if (!string.IsNullOrWhiteSpace(message))
        {
            port.SetStatus(message);
        }
    }

    private void ClearStepResultCore(WorkflowStepId step)
    {
        switch (step)
        {
            case WorkflowStepId.Step2Freeform:
                matching.ClearStep2Result();
                Execution(step).DiscardPublishedResult();
                break;
            case WorkflowStepId.Step3NotchPreview:
                notch.ClearStep3Result();
                break;
            case WorkflowStepId.Step4IndexDiagnostics:
                dxf.ClearStep4Result();
                break;
            case WorkflowStepId.Step5Export:
                notch.ClearStep5Result();
                break;
        }
    }

    internal void ExecuteStep3PreviewWorkflow()
    {
        Execution(WorkflowStepId.Step3NotchPreview).Invalidate();
        OnWorkflowStepChanged(WorkflowStepId.Step3NotchPreview, showStatus: false);
        notch.RefreshStep3Preview();
    }

    internal void ExecuteClearWorkflowStep(WorkflowStepId step)
    {
        Execution(step).Clear();
        switch (step)
        {
            case WorkflowStepId.Step1Match:
                matching.ClearStep1Result();
                ResetClearedWorkflowStep(WorkflowStepId.Step1Match);
                port.InvalidateCanvas();
                port.SetStatus("Step 1 result cleared.");
                break;
            case WorkflowStepId.Step2Freeform:
                matching.ClearStep2Result();
                ResetClearedWorkflowStep(WorkflowStepId.Step2Freeform);
                port.SetStatus("Step 2 result cleared.");
                break;
            case WorkflowStepId.Step3NotchPreview:
                notch.ClearStep3Result();
                ResetClearedWorkflowStep(WorkflowStepId.Step3NotchPreview);
                port.SetStatus("Step 3 result cleared.");
                break;
            case WorkflowStepId.Step4IndexDiagnostics:
                dxf.ClearStep4Result();
                ResetClearedWorkflowStep(WorkflowStepId.Step4IndexDiagnostics);
                port.SetStatus("Step 4 result cleared.");
                break;
            case WorkflowStepId.Step5Export:
                notch.ClearStep5Result();
                MoveToWorkflowStep(WorkflowStepId.Step5Export);
                port.SetStatus("Step 5 result cleared.");
                break;
        }
        Execution(step).Clear();
    }

    private void ResetClearedWorkflowStep(WorkflowStepId step)
    {
        foreach (var dependent in WorkflowPipelineService.GetDownstreamStepsToInvalidate(step))
        {
            Execution(dependent).Clear();
            ClearStepResultCore(dependent);
        }
        MoveToWorkflowStep(step);
    }

    internal async Task<WorkflowStepExecutionResult> RunWorkflowStepAsync(WorkflowStepId step)
    {
        switch (step)
        {
            case WorkflowStepId.Step1Match:
                await matching.MatchAsync();
                break;
            case WorkflowStepId.Step2Freeform:
                await matching.AutoDetectFreeformsAsync();
                break;
            case WorkflowStepId.Step3NotchPreview:
                ExecuteStep3PreviewWorkflow();
                break;
            case WorkflowStepId.Step4IndexDiagnostics:
                await dxf.AnalyzeIndexMappingAsync();
                break;
            default:
                return WorkflowStepExecutionResult.Unsupported(step, port.BuildWorkflowStateSnapshot(), port.StatusText);
        }

        var snapshot = port.BuildWorkflowStateSnapshot();
        var isReady = step switch
        {
            WorkflowStepId.Step1Match => snapshot.HasStep1Result,
            WorkflowStepId.Step2Freeform => snapshot.HasStep2Result,
            WorkflowStepId.Step3NotchPreview => snapshot.HasStep3Result,
            WorkflowStepId.Step4IndexDiagnostics => snapshot.HasStep4Result,
            _ => false
        };

        return new WorkflowStepExecutionResult(
            IsSupported: true,
            IsReady: isReady,
            Step: step,
            Snapshot: snapshot,
            StatusText: port.StatusText);
    }

    internal WorkflowStepExecutionResult ClearWorkflowStep(WorkflowStepId step)
    {
        if (step is < WorkflowStepId.Step1Match or > WorkflowStepId.Step5Export)
        {
            return WorkflowStepExecutionResult.Unsupported(step, port.BuildWorkflowStateSnapshot(), port.StatusText);
        }

        ExecuteClearWorkflowStep(step);
        var snapshot = port.BuildWorkflowStateSnapshot();
        return new WorkflowStepExecutionResult(
            IsSupported: true,
            IsReady: true,
            Step: step,
            Snapshot: snapshot,
            StatusText: port.StatusText);
    }
}
