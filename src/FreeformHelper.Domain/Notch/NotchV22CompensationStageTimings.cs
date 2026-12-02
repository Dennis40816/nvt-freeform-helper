namespace FreeformHelper.Domain.Notch;

/// <summary>
/// Captures elapsed milliseconds for Notch v2.2 compensation stages.
/// </summary>
public sealed record NotchV22CompensationStageTimings(
    long StageAElapsedMs,
    long StageBElapsedMs,
    long StageCElapsedMs,
    long StageDElapsedMs,
    NotchV22StageCSubphaseTimings? StageCBreakdown = null)
{
    /// <summary>A shared result with zero elapsed milliseconds and an empty Stage C breakdown.</summary>
    public static NotchV22CompensationStageTimings Empty { get; } = new(0, 0, 0, 0, NotchV22StageCSubphaseTimings.Empty);

    /// <summary>The sum of stages A through D in milliseconds, excluding the nested Stage C breakdown.</summary>
    public long TotalElapsedMs => StageAElapsedMs + StageBElapsedMs + StageCElapsedMs + StageDElapsedMs;

    /// <summary>Whether the sum of stages A through D is positive.</summary>
    public bool HasData => TotalElapsedMs > 0;
}
