namespace FreeformHelper.Domain.Notch;

/// <summary>
/// Captures elapsed milliseconds for the main notch generation phases.
/// </summary>
public sealed record NotchGenerationPhaseTimings(
    long BuildProfilesElapsedMs,
    long BuildCanonicalCandidatesElapsedMs,
    long MergeCanonicalCandidatesElapsedMs,
    long BuildLegacyRowsElapsedMs,
    long FinalizeCanonicalExportsElapsedMs,
    NotchCandidatePhaseTimings? CandidateBreakdown = null)
{
    /// <summary>A shared result with zero elapsed milliseconds and an empty candidate breakdown.</summary>
    public static NotchGenerationPhaseTimings Empty { get; } = new(
        0,
        0,
        0,
        0,
        0,
        NotchCandidatePhaseTimings.Empty);

    /// <summary>The sum of the five main phase durations in milliseconds, excluding the nested breakdown.</summary>
    public long TotalElapsedMs =>
        BuildProfilesElapsedMs +
        BuildCanonicalCandidatesElapsedMs +
        MergeCanonicalCandidatesElapsedMs +
        BuildLegacyRowsElapsedMs +
        FinalizeCanonicalExportsElapsedMs;

    /// <summary>Whether the main phase total is positive. Controls whether phase timings are logged.</summary>
    public bool HasData => TotalElapsedMs > 0;
}
