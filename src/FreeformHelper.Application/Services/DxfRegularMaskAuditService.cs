using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Builds assignment evidence and audits the effect of a regular visibility mask.</summary>
public static partial class DxfRegularMaskAuditService
{
    /// <summary>Builds one audit row per ordered CAD pad. A null active set uses geometry alone; an empty set admits no active candidates. Supplied decisions are reused instead of recalculated.</summary>
    public static IReadOnlyList<DxfRegularMaskAuditRow> BuildAuditRows(
        IReadOnlyList<CadPad> orderedCadPads,
        IReadOnlyDictionary<int, IReadOnlyList<PadMatchLink>> cadToRegular,
        IReadOnlyDictionary<int, RegularPad> regularPadById,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlySet<int>? activeRegularPadIds,
        IReadOnlyDictionary<int, int>? currentAssignedDiffByCadId = null,
        IReadOnlyDictionary<int, int>? manualOverrideDiffByCadId = null,
        IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision>? precomputedDecisionByCadId = null)
    {
        ArgumentNullException.ThrowIfNull(orderedCadPads);
        ArgumentNullException.ThrowIfNull(cadToRegular);
        ArgumentNullException.ThrowIfNull(regularPadById);
        ArgumentNullException.ThrowIfNull(cadIcIndexByCadId);

        var decisionByCadId = precomputedDecisionByCadId ??
            BuildAssignmentDecisions(
                orderedCadPads,
                cadToRegular,
                regularPadById,
                cadIcIndexByCadId,
                activeRegularPadIds,
                currentAssignedDiffByCadId,
                manualOverrideDiffByCadId);

        var rows = new List<DxfRegularMaskAuditRow>(orderedCadPads.Count);
        for (var index = 0; index < orderedCadPads.Count; index++)
        {
            var cadPad = orderedCadPads[index];
            if (!decisionByCadId.TryGetValue(cadPad.Id, out var decision))
            {
                decision = CadOutputFwDiffAssignmentDecision.Empty(
                    cadPad.Id,
                    index,
                    activeRegularPadIds is null
                        ? CadOutputFwDiffAssignmentMode.GeometryOnly
                        : CadOutputFwDiffAssignmentMode.CsvConstrained);
            }

            var status = ResolveStatus(decision.RawSeed, decision.MaskedSeed);
            rows.Add(new DxfRegularMaskAuditRow(
                CadPadId: cadPad.Id,
                OrderedCadIndex: index,
                RawSeed: decision.RawSeed,
                MaskedSeed: decision.MaskedSeed,
                CsvConfirmedCandidates: decision.CsvConfirmedCandidates,
                CsvConfirmedConfidence: decision.Confidence,
                SuggestedDiffIndex: decision.CsvConfirmedCandidates.Count > 0 ? decision.CsvConfirmedCandidates[0].DiffIndex : null,
                CurrentAssignedDiffIndex: decision.CurrentPrimaryDiffIndex,
                Status: status,
                Message: BuildMessage(decision.RawSeed, decision.MaskedSeed, status, decision.CsvConfirmedCandidates.Count),
                Mode: decision.Mode,
                ReasonCode: decision.ReasonCode,
                DecisionSource: decision.DecisionSource,
                PrimaryAssignedDiffIndex: decision.CurrentPrimaryDiffIndex,
                PassiveCompensationDiffIndex: decision.PassiveCompensationDiffIndex,
                RepairSuggestionDiffIndex: decision.RepairSuggestionDiffIndex,
                RepairCandidateCount: decision.RepairCandidateCount,
                GeometryCandidates: decision.GeometryCandidates,
                DetectedOffset: decision.DetectedOffset,
                OffsetSupportCount: decision.OffsetSupportCount,
                OffsetSupportRatio: decision.OffsetSupportRatio,
                SegmentConfidence: decision.SegmentConfidence,
                IcIndex: decision.IcIndex,
                RowIndex: decision.RowIndex,
                SegmentIndex: decision.SegmentIndex,
                SegmentMemberCount: decision.SegmentMemberCount));
        }

        return MarkHeldDiffs(rows, currentAssignedDiffByCadId, cadIcIndexByCadId);
    }

    // A diff another pad holds is not suggested; the repair suggestion follows its own rule.
    private static List<DxfRegularMaskAuditRow> MarkHeldDiffs(
        List<DxfRegularMaskAuditRow> rows,
        IReadOnlyDictionary<int, int>? currentAssignedDiffByCadId,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId)
    {
        if (currentAssignedDiffByCadId is null)
        {
            return rows;
        }

        var held = CadOutputFwDiffIndexAssignmentService.BuildHeldDiffLookup(currentAssignedDiffByCadId, cadIcIndexByCadId);
        bool IsHeld(int cadPadId, int? diffIndex) =>
            CadOutputFwDiffIndexAssignmentService.IsHeldByAnotherPad(cadPadId, diffIndex, cadIcIndexByCadId, held);

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var dropSuggestion = row.SuggestedDiffIndex != row.RepairSuggestionDiffIndex &&
                IsHeld(row.CadPadId, row.SuggestedDiffIndex);
            rows[index] = row with
            {
                SuggestedDiffIndex = dropSuggestion ? null : row.SuggestedDiffIndex,
                IsMaskedDiffHeldByAnotherPad = IsHeld(row.CadPadId, row.MaskedSeed.BestMatchFwDiffIndex),
            };
        }

        return rows;
    }

    /// <summary>Builds per-CAD decisions through seed, segment and local-repair analysis. A null active set uses geometry alone; null assignment or override maps supply no prior values.</summary>
    public static IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> BuildAssignmentDecisions(
        IReadOnlyList<CadPad> orderedCadPads,
        IReadOnlyDictionary<int, IReadOnlyList<PadMatchLink>> cadToRegular,
        IReadOnlyDictionary<int, RegularPad> regularPadById,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlySet<int>? activeRegularPadIds,
        IReadOnlyDictionary<int, int>? currentAssignedDiffByCadId = null,
        IReadOnlyDictionary<int, int>? manualOverrideDiffByCadId = null)
    {
        ArgumentNullException.ThrowIfNull(orderedCadPads);
        ArgumentNullException.ThrowIfNull(cadToRegular);
        ArgumentNullException.ThrowIfNull(regularPadById);
        ArgumentNullException.ThrowIfNull(cadIcIndexByCadId);

        var context = new AuditInvocationContext(
            orderedCadPads,
            cadToRegular,
            regularPadById,
            cadIcIndexByCadId,
            activeRegularPadIds,
            currentAssignedDiffByCadId,
            manualOverrideDiffByCadId);
        var seedResult = BuildSeedDecisions(context);
        var segmentResult = ApplySegmentOffsetSignals(context, seedResult);
        return ApplyLocalRepairAndPassiveCompensationSignals(context, segmentResult);
    }

    private static CandidateSet BuildCandidateSet(
        CadPad cadPad,
        IReadOnlyDictionary<int, IReadOnlyList<PadMatchLink>> cadToRegular,
        IReadOnlyDictionary<int, RegularPad> regularPadById,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlySet<int>? activeRegularPadIds)
    {
        var cadPadId = cadPad.Id;
        if (!cadToRegular.TryGetValue(cadPadId, out var links) || links.Count == 0)
        {
            return CandidateSet.Empty;
        }

        var hasCadIcIndex = cadIcIndexByCadId.TryGetValue(cadPadId, out var cadIcIndex);
        var geometryCandidates = new List<DxfRegularMaskAuditCandidate>(links.Count);
        var csvConfirmedCandidates = activeRegularPadIds is null
            ? null
            : new List<DxfRegularMaskAuditCandidate>(links.Count);
        foreach (var link in links)
        {
            if (!regularPadById.TryGetValue(link.RegularPadId, out var regularPad))
            {
                continue;
            }

            if (hasCadIcIndex && regularPad.IcIndex != cadIcIndex)
            {
                continue;
            }

            var candidate = new DxfRegularMaskAuditCandidate(
                regularPad.RegularPadId,
                regularPad.IcIndex,
                regularPad.DiffIndex,
                link.RegularCoverage,
                link.CadCoverage);
            geometryCandidates.Add(candidate);
            if (activeRegularPadIds is null || activeRegularPadIds.Contains(link.RegularPadId))
            {
                csvConfirmedCandidates?.Add(candidate);
            }
        }

        var effectiveCsvCandidates = csvConfirmedCandidates ?? geometryCandidates;
        return new CandidateSet(
            NormalizeCandidates(geometryCandidates),
            NormalizeCandidates(effectiveCsvCandidates),
            CadBestMatchSeedService.ResolveBestMatchSeed(cadPad, cadToRegular, regularPadById, cadIcIndexByCadId, null),
            CadBestMatchSeedService.ResolveBestMatchSeed(cadPad, cadToRegular, regularPadById, cadIcIndexByCadId, activeRegularPadIds));
    }

    private static IReadOnlyList<DxfRegularMaskAuditCandidate> NormalizeCandidates(List<DxfRegularMaskAuditCandidate> candidates) =>
        candidates.Count == 0
            ? Array.Empty<DxfRegularMaskAuditCandidate>()
            : candidates;

    private static HashSet<(IcIndex IcIndex, DiffIndex DiffIndex)> BuildDuplicateDiffKeySet(
        IReadOnlyList<CadPad> orderedCadPads,
        IReadOnlyDictionary<int, int>? currentAssignedDiffByCadId,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId)
    {
        var duplicateKeys = new HashSet<(IcIndex IcIndex, DiffIndex DiffIndex)>();
        if (currentAssignedDiffByCadId is null || currentAssignedDiffByCadId.Count == 0)
        {
            return duplicateKeys;
        }

        var grouped = CadOutputFwDiffIndexDuplicateReviewService.FindDuplicateGroups(
            orderedCadPads, currentAssignedDiffByCadId, cadIcIndexByCadId);
        foreach (var group in grouped)
        {
            duplicateKeys.Add(group.Key);
        }

        return duplicateKeys;
    }

    private static int? ResolveCurrentPrimaryDiff(
        IReadOnlyDictionary<int, int>? currentAssignedDiffByCadId,
        int cadPadId)
    {
        if (currentAssignedDiffByCadId is not null &&
            currentAssignedDiffByCadId.TryGetValue(cadPadId, out var assignedDiff))
        {
            return assignedDiff;
        }

        return null;
    }

    private static CadOutputFwDiffAssignmentReasonCode ResolveReasonCode(
        CadOutputFwDiffAssignmentMode mode,
        CadBestMatchSeed rawSeed,
        CadBestMatchSeed maskedSeed,
        int? currentPrimaryDiff,
        bool hasDuplicateConflict,
        IReadOnlyList<DxfRegularMaskAuditCandidate> geometryCandidates,
        IReadOnlyList<DxfRegularMaskAuditCandidate> csvConfirmedCandidates)
    {
        if (hasDuplicateConflict)
        {
            return CadOutputFwDiffAssignmentReasonCode.DuplicateConflict;
        }

        if (mode == CadOutputFwDiffAssignmentMode.CsvConstrained)
        {
            if (rawSeed.HasMatch && !maskedSeed.HasMatch)
            {
                return CadOutputFwDiffAssignmentReasonCode.InactiveBlocked;
            }

            if (rawSeed.HasMatch &&
                maskedSeed.HasMatch &&
                rawSeed.DiffIdentity != maskedSeed.DiffIdentity)
            {
                return CadOutputFwDiffAssignmentReasonCode.GapCompensationCandidate;
            }

            if (currentPrimaryDiff.HasValue &&
                csvConfirmedCandidates.Count > 0 &&
                !csvConfirmedCandidates.Any(candidate => candidate.DiffIndex == currentPrimaryDiff.Value))
            {
                return CadOutputFwDiffAssignmentReasonCode.InactiveBlocked;
            }

            return CadOutputFwDiffAssignmentReasonCode.NeedsReview;
        }

        return currentPrimaryDiff.HasValue || geometryCandidates.Count == 0
            ? CadOutputFwDiffAssignmentReasonCode.NeedsReview
            : CadOutputFwDiffAssignmentReasonCode.GeometryOnlySuggestion;
    }

    private static int? ResolveRepairSuggestionDiff(
        CadOutputFwDiffAssignmentMode mode,
        int? currentPrimaryDiff,
        IReadOnlyList<DxfRegularMaskAuditCandidate> geometryCandidates,
        IReadOnlyList<DxfRegularMaskAuditCandidate> csvConfirmedCandidates)
    {
        var candidates = mode == CadOutputFwDiffAssignmentMode.CsvConstrained
            ? csvConfirmedCandidates
            : geometryCandidates;
        if (candidates.Count == 0)
        {
            return null;
        }

        var suggested = candidates[0].DiffIndex;
        if (currentPrimaryDiff.HasValue && currentPrimaryDiff.Value == suggested)
        {
            return null;
        }

        return suggested;
    }

    private static DxfRegularMaskAuditStatus ResolveStatus(CadBestMatchSeed? rawSeed, CadBestMatchSeed? maskedSeed)
    {
        var rawHasMatch = rawSeed?.HasMatch == true;
        var maskedHasMatch = maskedSeed?.HasMatch == true;

        if (!rawHasMatch)
        {
            return DxfRegularMaskAuditStatus.NoRawBestMatch;
        }

        if (!maskedHasMatch)
        {
            return DxfRegularMaskAuditStatus.MaskRemovedMatch;
        }

        if (rawSeed!.RegularIdentity != maskedSeed!.RegularIdentity || rawSeed.DiffIdentity != maskedSeed.DiffIdentity)
        {
            return DxfRegularMaskAuditStatus.ChangedByMask;
        }

        return DxfRegularMaskAuditStatus.Unchanged;
    }

    private static double? ComputeConfidence(IReadOnlyList<DxfRegularMaskAuditCandidate> candidates)
    {
        if (candidates.Count == 0)
        {
            return null;
        }

        var leadingCoverage = candidates[0].RegularCoverage;
        var totalCoverage = candidates.Sum(candidate => candidate.RegularCoverage);
        if (totalCoverage <= 0)
        {
            return null;
        }

        return Math.Clamp(leadingCoverage / totalCoverage, 0.0, 1.0);
    }

    private static string BuildMessage(
        CadBestMatchSeed? rawSeed,
        CadBestMatchSeed? maskedSeed,
        DxfRegularMaskAuditStatus status,
        int csvCandidateCount)
    {
        var csvText = csvCandidateCount switch
        {
            0 => "No CSV-active candidate remains.",
            1 => "CSV confirms a single active candidate.",
            _ => $"CSV keeps {csvCandidateCount} active candidates.",
        };

        return status switch
        {
            DxfRegularMaskAuditStatus.NoRawBestMatch => "No raw geometry seed from Step 1 geometry candidates.",
            DxfRegularMaskAuditStatus.MaskRemovedMatch => $"Raw geometry seed REG {rawSeed?.RegularPadIndex} / diff {rawSeed?.BestMatchFwDiffIndex} is inactive in Regular Visibility Mask (SeeRegular.csv). {csvText}",
            DxfRegularMaskAuditStatus.ChangedByMask => $"Mask changed geometry seed from REG {rawSeed?.RegularPadIndex} / diff {rawSeed?.BestMatchFwDiffIndex} to REG {maskedSeed?.RegularPadIndex} / diff {maskedSeed?.BestMatchFwDiffIndex}. {csvText}",
            _ => $"Mask kept geometry seed at REG {maskedSeed?.RegularPadIndex} / diff {maskedSeed?.BestMatchFwDiffIndex}. {csvText}",
        };
    }

    private sealed record CandidateSet(
        IReadOnlyList<DxfRegularMaskAuditCandidate> GeometryCandidates,
        IReadOnlyList<DxfRegularMaskAuditCandidate> CsvConfirmedCandidates,
        CadBestMatchSeed RawSeed,
        CadBestMatchSeed MaskedSeed)
    {
        public static CandidateSet Empty { get; } = new(
            Array.Empty<DxfRegularMaskAuditCandidate>(),
            Array.Empty<DxfRegularMaskAuditCandidate>(),
            CadBestMatchSeed.Empty,
            CadBestMatchSeed.Empty);
    }
}

/// <summary>How the visibility mask changed the geometry seed.</summary>
public enum DxfRegularMaskAuditStatus
{
    /// <summary>The mask kept the same regular pad and diff index.</summary>
    Unchanged = 0,
    /// <summary>The mask selected a different regular pad or diff index.</summary>
    ChangedByMask = 1,
    /// <summary>A raw match exists but no active match remains.</summary>
    MaskRemovedMatch = 2,
    /// <summary>No raw geometry match exists.</summary>
    NoRawBestMatch = 3,
}

/// <summary>Which evidence constrains assignment candidates.</summary>
public enum CadOutputFwDiffAssignmentMode
{
    /// <summary>Uses geometry candidates without an active-pad filter.</summary>
    GeometryOnly = 0,
    /// <summary>Uses candidates whose regular pads are active in the CSV mask.</summary>
    CsvConstrained = 1,
}

/// <summary>The diagnostic reason attached to an assignment decision.</summary>
public enum CadOutputFwDiffAssignmentReasonCode
{
    /// <summary>The raw match or current assignment is excluded by the active candidates.</summary>
    InactiveBlocked = 0,
    /// <summary>The current IC and diff index are assigned to more than one CAD pad.</summary>
    DuplicateConflict = 1,
    /// <summary>A supported nonzero current-minus-seed offset was detected in a segment.</summary>
    SegmentOffsetSuspected = 2,
    /// <summary>The active seed differs from the raw seed.</summary>
    GapCompensationCandidate = 3,
    /// <summary>Geometry offers a candidate without an existing primary assignment.</summary>
    GeometryOnlySuggestion = 4,
    /// <summary>The decision requires review without a more specific reason.</summary>
    NeedsReview = 5,
}

/// <summary>Where the current assignment decision came from.</summary>
public enum CadOutputFwDiffAssignmentDecisionSource
{
    /// <summary>The decision was derived from candidate seeds.</summary>
    Seed = 0,
    /// <summary>The decision was marked after automatic repair.</summary>
    AutoRepaired = 1,
    /// <summary>A manual override exists for the CAD pad.</summary>
    ManualOverride = 2,
    /// <summary>The decision is labeled as a propagated override.</summary>
    PropagatedOverride = 3,
}

/// <summary>One CAD pad and its geometry, mask and repair evidence.</summary>
/// <param name="CadPadId">The stable CAD pad ID.</param>
/// <param name="OrderedCadIndex">The zero-based position in the ordered CAD input.</param>
/// <param name="RawSeed">The first eligible geometry seed without mask filtering.</param>
/// <param name="MaskedSeed">The first eligible seed after active-pad filtering.</param>
/// <param name="CsvConfirmedCandidates">The candidates allowed by the active mask, or geometry candidates when no mask is supplied.</param>
/// <param name="CsvConfirmedConfidence">The decision confidence from zero to one, or null when unavailable.</param>
/// <param name="SuggestedDiffIndex">The leading active-candidate diff index, or null when absent or held by another pad.</param>
/// <param name="CurrentAssignedDiffIndex">The current zero-based per-IC assigned diff index, or null when unassigned.</param>
/// <param name="Status">How the mask changed the selected seed.</param>
/// <param name="Message">The readable mask audit explanation.</param>
/// <param name="Mode">The candidate evidence mode.</param>
/// <param name="ReasonCode">The diagnostic reason for the assignment.</param>
/// <param name="DecisionSource">The origin of the decision.</param>
/// <param name="PrimaryAssignedDiffIndex">The current primary diff index, or null when unassigned.</param>
/// <param name="PassiveCompensationDiffIndex">The passive compensation diff index, or null when none is proposed.</param>
/// <param name="RepairSuggestionDiffIndex">The repair diff index, or null when no repair is proposed.</param>
/// <param name="RepairCandidateCount">The number of candidates in the effective evidence mode.</param>
/// <param name="GeometryCandidates">Geometry candidates before filtering, or null when not supplied.</param>
/// <param name="DetectedOffset">The dominant current-minus-seed diff offset, or null when none was detected.</param>
/// <param name="OffsetSupportCount">The number of samples supporting the dominant offset.</param>
/// <param name="OffsetSupportRatio">The supporting fraction of offset samples, or null when none was detected.</param>
/// <param name="SegmentConfidence">The segment support fraction, or null when none was detected.</param>
/// <param name="IcIndex">The zero-based IC index, or null when segment membership is unresolved.</param>
/// <param name="RowIndex">The zero-based regular row, or null when unresolved.</param>
/// <param name="SegmentIndex">The zero-based contiguous segment index within the IC row, or null when unresolved.</param>
/// <param name="SegmentMemberCount">The number of pads in the contiguous segment; zero when unresolved.</param>
public sealed record DxfRegularMaskAuditRow(
    int CadPadId,
    int OrderedCadIndex,
    CadBestMatchSeed RawSeed,
    CadBestMatchSeed MaskedSeed,
    IReadOnlyList<DxfRegularMaskAuditCandidate> CsvConfirmedCandidates,
    double? CsvConfirmedConfidence,
    int? SuggestedDiffIndex,
    int? CurrentAssignedDiffIndex,
    DxfRegularMaskAuditStatus Status,
    string Message,
    CadOutputFwDiffAssignmentMode Mode = CadOutputFwDiffAssignmentMode.GeometryOnly,
    CadOutputFwDiffAssignmentReasonCode ReasonCode = CadOutputFwDiffAssignmentReasonCode.NeedsReview,
    CadOutputFwDiffAssignmentDecisionSource DecisionSource = CadOutputFwDiffAssignmentDecisionSource.Seed,
    int? PrimaryAssignedDiffIndex = null,
    int? PassiveCompensationDiffIndex = null,
    int? RepairSuggestionDiffIndex = null,
    int RepairCandidateCount = 0,
    IReadOnlyList<DxfRegularMaskAuditCandidate>? GeometryCandidates = null,
    int? DetectedOffset = null,
    int OffsetSupportCount = 0,
    double? OffsetSupportRatio = null,
    double? SegmentConfidence = null,
    int? IcIndex = null,
    int? RowIndex = null,
    int? SegmentIndex = null,
    int SegmentMemberCount = 0)
{
    /// <summary>Whether another CAD pad holds the masked seed diff in the same IC.</summary>
    public bool IsMaskedDiffHeldByAnotherPad { get; init; }
}

/// <summary>A geometric overlap candidate with channel identity.</summary>
/// <param name="RegularPadIndex">The stable regular pad ID.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The zero-based diff index within the IC.</param>
/// <param name="RegularCoverage">The overlap area divided by regular pad area.</param>
/// <param name="CadCoverage">The overlap area divided by CAD pad area.</param>
public sealed record DxfRegularMaskAuditCandidate(
    int RegularPadIndex,
    int IcIndex,
    int DiffIndex,
    double RegularCoverage,
    double CadCoverage);

/// <summary>Shared assignment evidence before projection into audit rows.</summary>
/// <param name="CadPadId">The stable CAD pad ID.</param>
/// <param name="OrderedCadIndex">The zero-based position in the ordered CAD input.</param>
/// <param name="Mode">The candidate evidence mode.</param>
/// <param name="RawSeed">The unfiltered geometry seed.</param>
/// <param name="MaskedSeed">The seed after active-pad filtering.</param>
/// <param name="GeometryCandidates">All eligible geometry candidates in link order.</param>
/// <param name="CsvConfirmedCandidates">Active-mask candidates, or geometry candidates when no mask is supplied.</param>
/// <param name="CurrentPrimaryDiffIndex">The current zero-based per-IC diff index, or null when unassigned.</param>
/// <param name="PassiveCompensationDiffIndex">The proposed passive compensation diff index, or null when absent.</param>
/// <param name="RepairSuggestionDiffIndex">The proposed repair diff index, or null when absent.</param>
/// <param name="ReasonCode">The diagnostic reason for the decision.</param>
/// <param name="DecisionSource">The origin of the decision.</param>
/// <param name="Confidence">The decision confidence from zero to one, or null when unavailable.</param>
/// <param name="DetectedOffset">The dominant current-minus-seed diff offset, or null when none was detected.</param>
/// <param name="OffsetSupportCount">The number of samples supporting the dominant offset.</param>
/// <param name="OffsetSupportRatio">The supporting fraction of offset samples, or null when none was detected.</param>
/// <param name="SegmentConfidence">The segment support fraction, or null when none was detected.</param>
/// <param name="IcIndex">The zero-based IC index, or null when segment membership is unresolved.</param>
/// <param name="RowIndex">The zero-based regular row, or null when unresolved.</param>
/// <param name="SegmentIndex">The zero-based contiguous segment index within the IC row, or null when unresolved.</param>
/// <param name="SegmentMemberCount">The number of pads in the contiguous segment; zero when unresolved.</param>
public sealed record CadOutputFwDiffAssignmentDecision(
    int CadPadId,
    int OrderedCadIndex,
    CadOutputFwDiffAssignmentMode Mode,
    CadBestMatchSeed RawSeed,
    CadBestMatchSeed MaskedSeed,
    IReadOnlyList<DxfRegularMaskAuditCandidate> GeometryCandidates,
    IReadOnlyList<DxfRegularMaskAuditCandidate> CsvConfirmedCandidates,
    int? CurrentPrimaryDiffIndex,
    int? PassiveCompensationDiffIndex,
    int? RepairSuggestionDiffIndex,
    CadOutputFwDiffAssignmentReasonCode ReasonCode,
    CadOutputFwDiffAssignmentDecisionSource DecisionSource,
    double? Confidence,
    int? DetectedOffset = null,
    int OffsetSupportCount = 0,
    double? OffsetSupportRatio = null,
    double? SegmentConfidence = null,
    int? IcIndex = null,
    int? RowIndex = null,
    int? SegmentIndex = null,
    int SegmentMemberCount = 0)
{
    /// <summary>The candidate count from the active-mask list in CSV mode, otherwise from the geometry list.</summary>
    public int RepairCandidateCount => Mode == CadOutputFwDiffAssignmentMode.CsvConstrained
        ? CsvConfirmedCandidates.Count
        : GeometryCandidates.Count;

    /// <summary>Creates an unresolved decision with empty seeds and candidates, no assigned indices and a review reason.</summary>
    public static CadOutputFwDiffAssignmentDecision Empty(
        int cadPadId,
        int orderedCadIndex,
        CadOutputFwDiffAssignmentMode mode)
    {
        return new CadOutputFwDiffAssignmentDecision(
            CadPadId: cadPadId,
            OrderedCadIndex: orderedCadIndex,
            Mode: mode,
            RawSeed: CadBestMatchSeed.Empty,
            MaskedSeed: CadBestMatchSeed.Empty,
            GeometryCandidates: Array.Empty<DxfRegularMaskAuditCandidate>(),
            CsvConfirmedCandidates: Array.Empty<DxfRegularMaskAuditCandidate>(),
            CurrentPrimaryDiffIndex: null,
            PassiveCompensationDiffIndex: null,
            RepairSuggestionDiffIndex: null,
            ReasonCode: CadOutputFwDiffAssignmentReasonCode.NeedsReview,
            DecisionSource: CadOutputFwDiffAssignmentDecisionSource.Seed,
            Confidence: null,
            DetectedOffset: null,
            OffsetSupportCount: 0,
            OffsetSupportRatio: null,
            SegmentConfidence: null);
    }
}

/// <summary>Provides stable text values for assignment contracts.</summary>
public static class CadOutputFwDiffAssignmentContractText
{
    /// <summary>Returns the contract mode text, using geometry-only for unrecognized values.</summary>
    public static string ToContractString(this CadOutputFwDiffAssignmentMode mode)
    {
        return mode switch
        {
            CadOutputFwDiffAssignmentMode.CsvConstrained => "csv-constrained",
            _ => "geometry-only",
        };
    }

    /// <summary>Returns the contract reason text, using needs-review for unrecognized values.</summary>
    public static string ToContractString(this CadOutputFwDiffAssignmentReasonCode reasonCode)
    {
        return reasonCode switch
        {
            CadOutputFwDiffAssignmentReasonCode.InactiveBlocked => "inactive-blocked",
            CadOutputFwDiffAssignmentReasonCode.DuplicateConflict => "duplicate-conflict",
            CadOutputFwDiffAssignmentReasonCode.SegmentOffsetSuspected => "segment-offset-suspected",
            CadOutputFwDiffAssignmentReasonCode.GapCompensationCandidate => "gap-compensation-candidate",
            CadOutputFwDiffAssignmentReasonCode.GeometryOnlySuggestion => "geometry-only-suggestion",
            _ => "needs-review",
        };
    }

    /// <summary>Returns the contract source text, using seed for unrecognized values.</summary>
    public static string ToContractString(this CadOutputFwDiffAssignmentDecisionSource decisionSource)
    {
        return decisionSource switch
        {
            CadOutputFwDiffAssignmentDecisionSource.AutoRepaired => "auto-repaired",
            CadOutputFwDiffAssignmentDecisionSource.ManualOverride => "manual-override",
            CadOutputFwDiffAssignmentDecisionSource.PropagatedOverride => "propagated-override",
            _ => "seed",
        };
    }
}
