namespace FreeformHelper.Application.Services;

/// <summary>Where one workflow step stands: not run, running, completed, stale, failed or cancelled.</summary>
public enum WorkflowResultStatus
{
    /// <summary>No execution has been started for the current state.</summary>
    NotRun,

    /// <summary>An execution is in progress.</summary>
    Running,

    /// <summary>The execution completed and is current.</summary>
    Completed,

    /// <summary>The retained result no longer matches its inputs.</summary>
    Stale,

    /// <summary>The execution ended with an error.</summary>
    Failed,

    /// <summary>The execution was cancelled.</summary>
    Cancelled,
}

/// <summary>The latest published result of one workflow step, with the revisions it was built from.</summary>
public readonly record struct WorkflowExecutionResult(long InputRevision, long ExecutionRevision, WorkflowResultStatus Status, bool CanExport = false)
{
    /// <summary>Whether the latest execution status is Completed.</summary>
    public bool IsCurrent => Status == WorkflowResultStatus.Completed;
    /// <summary>Whether a result has been published and retained for this step, including when it later becomes stale.</summary>
    public bool HasPublishedResult { get; init; }
}
