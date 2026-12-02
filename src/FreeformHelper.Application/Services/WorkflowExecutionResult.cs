namespace FreeformHelper.Application.Services;

/// <summary>Where one workflow step stands: not run, running, completed, stale, failed or cancelled.</summary>
public enum WorkflowResultStatus { NotRun, Running, Completed, Stale, Failed, Cancelled }

/// <summary>The latest published result of one workflow step, with the revisions it was built from.</summary>
public readonly record struct WorkflowExecutionResult(long InputRevision, long ExecutionRevision, WorkflowResultStatus Status, bool CanExport = false)
{
    public bool IsCurrent => Status == WorkflowResultStatus.Completed;
    public bool HasPublishedResult { get; init; }
}
