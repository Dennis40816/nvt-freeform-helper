namespace FreeformHelper.Domain.Notch;

/// <summary>
/// Captures elapsed milliseconds for Notch v2.2 Stage C subphases.
/// </summary>
public sealed record NotchV22StageCSubphaseTimings(
    long OwnerAndBlockerLookupElapsedMs,
    long ExactOccupiedAreaElapsedMs,
    long SourceCoverageElapsedMs,
    long ReachabilityElapsedMs,
    long RuleDecisionElapsedMs,
    long PreviewAndDebugElapsedMs)
{
    /// <summary>A shared result with zero elapsed milliseconds in all six subphases.</summary>
    public static NotchV22StageCSubphaseTimings Empty { get; } = new(0, 0, 0, 0, 0, 0);

    /// <summary>The sum of the six measured Stage C subphase durations in milliseconds.</summary>
    public long TotalElapsedMs =>
        OwnerAndBlockerLookupElapsedMs +
        ExactOccupiedAreaElapsedMs +
        SourceCoverageElapsedMs +
        ReachabilityElapsedMs +
        RuleDecisionElapsedMs +
        PreviewAndDebugElapsedMs;

    /// <summary>Whether the subphase total is positive. Controls whether the Stage C breakdown is logged.</summary>
    public bool HasData => TotalElapsedMs > 0;
}
