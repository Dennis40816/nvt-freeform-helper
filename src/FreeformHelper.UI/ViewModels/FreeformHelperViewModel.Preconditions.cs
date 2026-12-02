using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// Shared precondition helpers for long-running workflows.
/// </summary>
public sealed partial class FreeformHelperViewModel
{
    /// <summary>
    /// Validates that both regular grid and CAD set are available for an operation.
    /// </summary>
    /// <param name="cadFactory">Factory that returns the CAD set for the operation context.</param>
    /// <param name="missingStatus">Status text to show when prerequisites are missing.</param>
    /// <param name="onCadUnavailable">Optional custom side effect when CAD is unavailable; <c>null</c> shows <paramref name="missingStatus"/> instead.</param>
    /// <param name="cad">Resolved CAD set when available.</param>
    /// <param name="grid">Resolved regular grid when available.</param>
    /// <returns><c>true</c> when both CAD and grid are ready; otherwise <c>false</c>.</returns>
    private bool TryGetOperationCadAndGrid(
        Func<CadPadSet?> cadFactory,
        string missingStatus,
        Action? onCadUnavailable,
        out CadPadSet cad,
        out RegularGrid grid)
    {
        ArgumentNullException.ThrowIfNull(cadFactory);
        ArgumentException.ThrowIfNullOrWhiteSpace(missingStatus);

        cad = null!;
        grid = null!;

        if (_grid is null)
        {
            SetStatus(missingStatus);
            return false;
        }

        var resolvedCad = cadFactory();
        if (resolvedCad is null || resolvedCad.Pads.Count == 0)
        {
            if (onCadUnavailable is not null)
            {
                onCadUnavailable();
            }
            else
            {
                SetStatus(missingStatus);
            }
            return false;
        }

        cad = resolvedCad;
        grid = _grid;
        return true;
    }

    private bool TryGetOperationCadAndGrid(
        Func<CadPadSet?> cadFactory,
        string missingStatus,
        out CadPadSet cad,
        out RegularGrid grid)
    {
        return TryGetOperationCadAndGrid(cadFactory, missingStatus, onCadUnavailable: null, out cad, out grid);
    }

    private bool TryEnsureWorkflowStep(WorkflowStepId step, string? overrideStatus = null, bool suppressStatus = false)
    {
        var gate = WorkflowStepGateService.Validate(step, BuildWorkflowStateSnapshot());
        if (gate.IsAllowed)
        {
            return true;
        }

        if (!suppressStatus)
        {
            var message = string.IsNullOrWhiteSpace(overrideStatus) ? gate.Message : overrideStatus;
            if (!string.IsNullOrWhiteSpace(message))
            {
                SetStatus(message!);
            }
        }

        return false;
    }

    private WorkflowStateSnapshot BuildWorkflowStateSnapshot()
    {
        var hasCad = _cad is not null && _cad.Pads.Count > 0;
        var hasGrid = _grid is not null && _grid.Pads.Count > 0;
        var step1 = _workflowDispatch.Execution(WorkflowStepId.Step1Match).Current;
        var step2 = _workflowDispatch.Execution(WorkflowStepId.Step2Freeform).Current;
        var step3 = _workflowDispatch.Execution(WorkflowStepId.Step3NotchPreview).Current;
        var step4 = _workflowDispatch.Execution(WorkflowStepId.Step4IndexDiagnostics).Current;
        return new WorkflowStateSnapshot(hasCad, hasGrid, step1.IsCurrent, step2.IsCurrent, step3.IsCurrent, step4.IsCurrent)
        {
            Step1 = step1,
            Step2 = step2,
            Step3 = step3,
            Step4 = step4,
            Step5 = _workflowDispatch.Execution(WorkflowStepId.Step5Export).Current,
            CanExportMatch = step1.CanExport,
        };
    }

    public WorkflowStateSnapshot GetWorkflowStateSnapshot()
    {
        return BuildWorkflowStateSnapshot();
    }
}
