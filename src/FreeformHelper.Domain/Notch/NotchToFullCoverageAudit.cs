namespace FreeformHelper.Domain.Notch;

/// <summary>
/// Reports whether ToFull-affected target diffs are covered by emitted canonical rows.
/// </summary>
public sealed record NotchToFullCoverageAudit(
    int BucketCount,
    int ExpectedTargetDiffCount,
    int CoveredTargetDiffCount,
    IReadOnlyList<NotchToFullCoverageGap> MissingGaps)
{
    /// <summary>A shared audit with no expected targets or gaps, shown as coverage not applicable.</summary>
    public static NotchToFullCoverageAudit Empty { get; } = new(
        BucketCount: 0,
        ExpectedTargetDiffCount: 0,
        CoveredTargetDiffCount: 0,
        MissingGaps: Array.Empty<NotchToFullCoverageGap>());

    /// <summary>All potential gaps, including targets covered by the original export rows.</summary>
    public IReadOnlyList<NotchToFullCoverageGap> ExpectedTargets { get; init; } = [];

    /// <summary>The number of missing targets, counted separately for each IC and source diff bucket.</summary>
    public int MissingTargetDiffCount => MissingGaps.Count;

    /// <summary>Whether any ToFull target is expected. False makes coverage status not applicable.</summary>
    public bool HasExpectations => ExpectedTargetDiffCount > 0;

    /// <summary>Whether the gap list is nonempty. Selects the missing-coverage status and detail list.</summary>
    public bool HasMissingCoverage => MissingTargetDiffCount > 0;
}

/// <summary>
/// Describes one missing ToFull target diff in a canonical source bucket.
/// </summary>
public sealed record NotchToFullCoverageGap(
    int IcIndex,
    int SourceDiffIndex,
    int TargetDiffIndex,
    IReadOnlyList<int> CadPadIds);
