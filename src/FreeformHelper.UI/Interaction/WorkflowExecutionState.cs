// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Interaction;

internal enum WorkflowResultStatus { NotRun, Running, Completed, Stale, Failed, Cancelled }

internal readonly record struct WorkflowExecutionResult(long InputRevision, long ExecutionRevision, WorkflowResultStatus Status, bool CanExport = false)
{
    internal bool IsCurrent => Status == WorkflowResultStatus.Completed;
    internal bool HasPublishedResult { get; init; }
}

internal readonly record struct WorkflowExecutionOutcome<T>(bool IsAccepted, T Value, WorkflowExecutionResult Revision);

// Accessed on the UI thread. Project identity and input revision guard every asynchronous publication.
internal sealed class WorkflowExecutionState(Func<object> projectIdentity, Action changed, Action starting)
{
    private object? _project;
    private WorkflowExecutionResult _result;

    internal event EventHandler? ResultChanged;

    private void NotifyChanged()
    {
        changed();
        ResultChanged?.Invoke(this, EventArgs.Empty);
    }

    internal WorkflowExecutionResult Current
    {
        get
        {
            EnsureProject();
            return _result;
        }
    }

    private void EnsureProject()
    {
        var project = projectIdentity();
        if (ReferenceEquals(_project, project)) return;
        _project = project;
        _result = new(_result.InputRevision + 1, _result.ExecutionRevision + 1, WorkflowResultStatus.NotRun);
    }

    internal void Invalidate()
    {
        EnsureProject();
        _result = _result with { InputRevision = _result.InputRevision + 1, Status = WorkflowResultStatus.Stale };
        NotifyChanged();
    }

    internal void Clear()
    {
        EnsureProject();
        var notify = _result.Status != WorkflowResultStatus.NotRun;
        _result = new(_result.InputRevision + 1, _result.ExecutionRevision, WorkflowResultStatus.NotRun);
        if (notify) NotifyChanged();
    }

    internal void Complete()
    {
        EnsureProject();
        if (_result.IsCurrent) return;
        _result = _result with
        {
            ExecutionRevision = _result.ExecutionRevision + 1,
            Status = WorkflowResultStatus.Completed,
            HasPublishedResult = true,
        };
        NotifyChanged();
    }

    internal bool CanPublish<T>(WorkflowExecutionOutcome<T> execution)
    {
        var current = Current;
        return execution.IsAccepted && current.Status == WorkflowResultStatus.Running &&
            current.InputRevision == execution.Revision.InputRevision &&
            current.ExecutionRevision == execution.Revision.ExecutionRevision;
    }

    // The caller has published the payload; computation alone must not make old UI data current.
    internal bool TryComplete<T>(WorkflowExecutionOutcome<T> execution)
    {
        if (!CanPublish(execution)) return false;
        var completed = _result with
        {
            Status = WorkflowResultStatus.Completed,
            HasPublishedResult = true,
        };
        _result = completed;
        NotifyChanged();
        return Current == completed;
    }

    internal void SetExportEligibility(bool canExport) => _result = _result with { CanExport = canExport };

    internal void DiscardPublishedResult()
    {
        EnsureProject();
        _result = _result with { HasPublishedResult = false };
        NotifyChanged();
    }

    internal async Task<WorkflowExecutionOutcome<T>> RunAsync<T>(Func<Task<T>> run)
    {
        EnsureProject();
        _result = _result with { ExecutionRevision = _result.ExecutionRevision + 1, Status = WorkflowResultStatus.Running };
        var captured = _result;
        try
        {
            starting();
            NotifyChanged();
            var value = await run();
            return Current == captured ? new(true, value, captured) : new(false, default!, captured);
        }
        catch (OperationCanceledException)
        {
            FinishUnsuccessful(captured, WorkflowResultStatus.Cancelled);
            throw;
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            FinishUnsuccessful(captured, WorkflowResultStatus.Failed);
            throw;
        }
    }

    internal WorkflowExecutionOutcome<T> Run<T>(Func<T> run)
    {
        EnsureProject();
        _result = _result with { ExecutionRevision = _result.ExecutionRevision + 1, Status = WorkflowResultStatus.Running };
        var captured = _result;
        try
        {
            NotifyChanged();
            var value = run();
            return Current == captured ? new(true, value, captured) : new(false, default!, captured);
        }
        catch (OperationCanceledException)
        {
            FinishUnsuccessful(captured, WorkflowResultStatus.Cancelled);
            throw;
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            FinishUnsuccessful(captured, WorkflowResultStatus.Failed);
            throw;
        }
    }

    internal string Present(string summary, string prefix) => Current.Status switch
    {
        WorkflowResultStatus.Stale => $"{prefix}: stale.",
        WorkflowResultStatus.Running => $"{prefix}: running...",
        WorkflowResultStatus.Failed => $"{prefix}: failed.",
        WorkflowResultStatus.Cancelled => $"{prefix}: cancelled.",
        _ => summary,
    };

    private void FinishUnsuccessful(WorkflowExecutionResult captured, WorkflowResultStatus status)
    {
        if (Current != captured) return;
        _result = _result with { Status = status };
        NotifyChanged();
    }
}
