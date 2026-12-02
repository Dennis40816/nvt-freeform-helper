// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Services;

/// <summary>Shell presentation and readiness used by ordered workflow dispatch.</summary>
internal interface IWorkflowDispatchPort
{
    object ProjectIdentity { get; }
    void NotifyWorkflowResultsChanged(WorkflowStepId step);
    void InvalidateWorkflowDependents(WorkflowStepId step);
    WorkflowStateSnapshot BuildWorkflowStateSnapshot();
    string? StatusText { get; }
    bool CanAdvanceTo(WorkflowStepId step);
    void ApplyExpansion(WorkflowStepExpansionState expansion);
    void SetStatus(string message);
    void InvalidateCanvas();
}
