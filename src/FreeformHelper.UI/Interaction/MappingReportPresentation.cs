// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Interaction;

// Keeps the displayed payload's revision, never a second result validity flag.
internal sealed class MappingReportPresentation(string summary)
{
    private string _summary = summary;
    private WorkflowExecutionState? _execution;
    private WorkflowExecutionResult _published;

    internal bool IsCurrent => _execution is null ||
        (_execution.Current.IsCurrent && _execution.Current.InputRevision == _published.InputRevision);

    internal string StatusText => _execution?.Current.Status switch
    {
        WorkflowResultStatus.NotRun => "not run",
        WorkflowResultStatus.Running => "running",
        WorkflowResultStatus.Failed => "failed",
        WorkflowResultStatus.Cancelled => "cancelled",
        _ => "stale",
    };

    internal string Summary => IsCurrent ? _summary : _execution!.Current.Status == WorkflowResultStatus.NotRun
        ? "Diagnostics: not run." : _execution.Present("Diagnostics: stale.", "Diagnostics");

    internal IDisposable Attach(WorkflowExecutionState execution, Action changed)
    {
        _execution = execution;
        _published = execution.Current;
        EventHandler handler = (_, _) => changed();
        execution.ResultChanged += handler;
        changed();
        return new Subscription(execution, handler);
    }

    internal void Publish(string value)
    {
        _summary = value;
        if (_execution is not null) _published = _execution.Current;
    }

    private sealed class Subscription(WorkflowExecutionState execution, EventHandler handler) : IDisposable
    {
        public void Dispose() => execution.ResultChanged -= handler;
    }
}
