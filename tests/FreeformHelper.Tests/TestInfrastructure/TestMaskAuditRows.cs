using FreeformHelper.Application.Services;

namespace FreeformHelper.Tests.TestInfrastructure;

// Builds a mask audit row and its decision from flat values, so a test states only what it reads.
internal static class TestMaskAuditRows
{
    internal static DxfRegularMaskAuditRow Create(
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
        if (PrimaryAssignedDiffIndex is not null && PrimaryAssignedDiffIndex != CurrentAssignedDiffIndex)
        {
            throw new ArgumentException("A row has one assigned diff.", nameof(PrimaryAssignedDiffIndex));
        }

        var decision = new CadOutputFwDiffAssignmentDecision(
            CadPadId, OrderedCadIndex, Mode, RawSeed, MaskedSeed,
            GeometryCandidates ?? [], CsvConfirmedCandidates,
            CurrentAssignedDiffIndex, PassiveCompensationDiffIndex, RepairSuggestionDiffIndex,
            ReasonCode, DecisionSource, CsvConfirmedConfidence,
            DetectedOffset, OffsetSupportCount, OffsetSupportRatio, SegmentConfidence,
            IcIndex, RowIndex, SegmentIndex, SegmentMemberCount);
        return new DxfRegularMaskAuditRow(decision, SuggestedDiffIndex, Status, Message);
    }
}
