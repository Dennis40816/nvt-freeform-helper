using System.Globalization;
using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed class IndexMappingMaskAuditRowViewModel
{
    private readonly DxfRegularMaskAuditRow _row;

    public IndexMappingMaskAuditRowViewModel(DxfRegularMaskAuditRow row, Func<int, int?>? getOverrideRegularIndex = null)
    {
        _row = row;
        OverrideRegularPadIndex = getOverrideRegularIndex?.Invoke(row.Decision.CadPadId);
    }

    private CadOutputFwDiffAssignmentDecision Decision => _row.Decision;
    public int CadPadId => Decision.CadPadId;
    public int? RawRegularPadIndex => Decision.RawSeed.RegularPadIndex;
    public int? RawDiffIndex => Decision.RawSeed.BestMatchFwDiffIndex;
    public double? RawRegularCoverage => Decision.RawSeed.RegularCoverage;
    public double? RawCadCoverage => Decision.RawSeed.CadCoverage;
    public int? MaskedRegularPadIndex => Decision.MaskedSeed.RegularPadIndex;
    public int? MaskedDiffIndex => Decision.MaskedSeed.BestMatchFwDiffIndex;
    public int? MaskedSuggestionDiffIndex => _row.IsMaskedDiffHeldByAnotherPad ? null : MaskedDiffIndex;
    public int? CurrentAssignedDiffIndex => Decision.CurrentPrimaryDiffIndex;
    public int? PrimaryAssignedDiffIndex => Decision.CurrentPrimaryDiffIndex;
    public int? PassiveCompensationDiffIndex => Decision.PassiveCompensationDiffIndex;
    public int? RepairSuggestionDiffIndex => Decision.RepairSuggestionDiffIndex ?? _row.SuggestedDiffIndex;
    public CadOutputFwDiffAssignmentMode Mode => Decision.Mode;
    public CadOutputFwDiffAssignmentReasonCode ReasonCode => Decision.ReasonCode;
    public CadOutputFwDiffAssignmentDecisionSource DecisionSource => Decision.DecisionSource;
    public DxfRegularMaskAuditStatus Status => _row.Status;
    public string Message => _row.Message;
    public bool IsChangedByMask => Status == DxfRegularMaskAuditStatus.ChangedByMask;
    public bool IsRemovedByMask => Status == DxfRegularMaskAuditStatus.MaskRemovedMatch;
    public bool IsDecisionRelevant => Status != DxfRegularMaskAuditStatus.Unchanged;
    public IReadOnlyList<DxfRegularMaskAuditCandidate> CsvConfirmedCandidates => Decision.CsvConfirmedCandidates;
    public IReadOnlyList<DxfRegularMaskAuditCandidate> GeometryCandidates => Decision.GeometryCandidates;
    public double? CsvConfirmedConfidence => Decision.Confidence;
    public int? SuggestedDiffIndex => _row.SuggestedDiffIndex;
    public int RepairCandidateCount => Decision.RepairCandidateCount;
    public int? DetectedOffset => Decision.DetectedOffset;
    public int OffsetSupportCount => Decision.OffsetSupportCount;
    public double? OffsetSupportRatio => Decision.OffsetSupportRatio;
    public double? SegmentConfidence => Decision.SegmentConfidence;
    public int? IcIndex => Decision.IcIndex;
    public int? RowIndex => Decision.RowIndex;
    public int? SegmentIndex => Decision.SegmentIndex;
    public int SegmentMemberCount => Decision.SegmentMemberCount;
    public int? OverrideRegularPadIndex { get; }
    public int? PreferredLocateRegularPadIndex => MaskedRegularPadIndex ?? RawRegularPadIndex ?? (CsvConfirmedCandidates.Count > 0 ? (int?)CsvConfirmedCandidates[0].RegularPadIndex : null);
    public int? PreferredApplyRegularPadIndex => MaskedRegularPadIndex ?? (CsvConfirmedCandidates.Count > 0 ? (int?)CsvConfirmedCandidates[0].RegularPadIndex : null) ?? RawRegularPadIndex;
    public string StatusText => Status switch
    {
        DxfRegularMaskAuditStatus.ChangedByMask => "Changed",
        DxfRegularMaskAuditStatus.MaskRemovedMatch => "Removed",
        DxfRegularMaskAuditStatus.NoRawBestMatch => "No raw geometry seed",
        _ => "Unchanged",
    };
    public string CoverageText =>
        RawRegularCoverage is double regularCoverage && RawCadCoverage is double cadCoverage
            ? $"Coverage: regular={regularCoverage:P1}, cad={cadCoverage:P1}"
            : string.Empty;
    public string ModeText => Mode.ToContractString();
    public string ReasonCodeText => ReasonCode.ToContractString();
    public string DecisionSourceText => DecisionSource.ToContractString();
    public string SegmentOffsetText => DetectedOffset is int offset
        ? $"Segment offset: {offset:+#;-#;0}, support={OffsetSupportCount}, ratio={OffsetSupportRatio.GetValueOrDefault():P1}, confidence={SegmentConfidence.GetValueOrDefault():P1}"
        : "Segment offset: none";
    public string SegmentKeyText =>
        IcIndex is int icIndex && RowIndex is int rowIndex && SegmentIndex is int segmentIndex
            ? $"IC {icIndex}, row {rowIndex}, segment {segmentIndex}"
            : "IC/row/segment: n/a";
    public string DecisionSummaryText =>
        $"reason={ReasonCodeText}, source={DecisionSourceText}, mode={ModeText}, repairCandidates={RepairCandidateCount}, segment={SegmentKeyText}, size={SegmentMemberCount}, offset={DetectedOffset?.ToString(CultureInfo.InvariantCulture) ?? "none"}, support={OffsetSupportCount}, ratio={(OffsetSupportRatio.HasValue ? OffsetSupportRatio.Value.ToString("P1", CultureInfo.InvariantCulture) : "n/a")}";
    public string RawDetailText => RawRegularPadIndex is int rawReg && RawDiffIndex is int rawDiff
        ? $"Raw geometry seed: REG {rawReg} / diff {rawDiff}"
        : "Raw geometry seed: none";
    public string MaskedDetailText => MaskedRegularPadIndex is int maskedReg && MaskedDiffIndex is int maskedDiff
        ? $"Masked geometry seed: REG {maskedReg} / diff {maskedDiff}"
        : "Masked geometry seed: none";
    public string SuggestedDetailText => PreferredApplyRegularPadIndex is int suggestedReg && SuggestedDiffIndex is int suggestedDiff
        ? $"Suggested: REG {suggestedReg} / diff {suggestedDiff}"
        : SuggestedDiffIndex is int diff
            ? $"Suggested diff idx: {diff}"
            : "Suggested: none";
}
