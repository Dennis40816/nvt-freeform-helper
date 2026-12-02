namespace FreeformHelper.Domain.Notch;

/// <summary>
/// Captures elapsed milliseconds inside the canonical candidate phase.
/// </summary>
public sealed record NotchCandidatePhaseTimings(
    int CandidateCount,
    long BuildV22CadCandidateElapsedMs,
    long CompensationComputeElapsedMs,
    NotchV22CompensationStageTimings CompensationStageTimings)
{
    /// <summary>A shared result with no candidates and zero elapsed milliseconds in every stage.</summary>
    public static NotchCandidatePhaseTimings Empty { get; } = new(
        CandidateCount: 0,
        BuildV22CadCandidateElapsedMs: 0,
        CompensationComputeElapsedMs: 0,
        CompensationStageTimings: NotchV22CompensationStageTimings.Empty);

    /// <summary>Candidate build time minus compensation time, in milliseconds, clamped to zero.</summary>
    public long CandidatePostComputeElapsedMs => Math.Max(0, BuildV22CadCandidateElapsedMs - CompensationComputeElapsedMs);

    /// <summary>
    /// Whether any candidate count or measured duration is positive.
    /// Controls whether the candidate breakdown is logged.
    /// </summary>
    public bool HasData =>
        CandidateCount > 0 ||
        BuildV22CadCandidateElapsedMs > 0 ||
        CompensationComputeElapsedMs > 0 ||
        CompensationStageTimings.HasData;
}
