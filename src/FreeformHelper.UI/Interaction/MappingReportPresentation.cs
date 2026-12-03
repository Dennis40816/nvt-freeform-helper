// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Interaction;

// Keeps the displayed payload's revision, never a second result validity flag.
internal sealed class MappingReportPresentation(string summary)
{
    private string _summary = summary;
    private WorkflowExecutionState? _execution;
    private WorkflowExecutionResult _published;
    private EventHandler? _handler;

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

    internal void Attach(WorkflowExecutionState execution, Action changed)
    {
        Detach();
        _execution = execution;
        _published = execution.Current;
        _handler = (_, _) => changed();
        execution.ResultChanged += _handler;
        changed();
    }

    internal void Detach()
    {
        if (_handler is null) return;
        _execution!.ResultChanged -= _handler;
        _handler = null;
    }

    internal void Publish(string value)
    {
        _summary = value;
        if (_execution is not null) _published = _execution.Current;
    }
}
