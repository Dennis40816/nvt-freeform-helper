// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class IndexMappingDecisionRowBehaviorCoverageTests
{
    [Theory]
    [InlineData(DxfRegularMappingIssueKind.CountMismatch, null, null, true, "Count mismatch", "Count mismatch")]
    [InlineData(DxfRegularMappingIssueKind.CountMismatch, 101, 37, true, "CAD 101", "Count mismatch")]
    [InlineData(DxfRegularMappingIssueKind.CountMismatch, null, 37, true, "REG 37", "Count mismatch")]
    [InlineData(DxfRegularMappingIssueKind.UnmappedCad, 101, null, false, "CAD 101", "Unmapped CAD")]
    [InlineData(DxfRegularMappingIssueKind.UnmappedCad, null, null, true, "Unmapped CAD", "Unmapped CAD")]
    [InlineData(DxfRegularMappingIssueKind.UnmappedRegular, null, 37, false, "REG 37", "Unmapped Regular")]
    [InlineData(DxfRegularMappingIssueKind.LowConfidence, 101, 37, false, "CAD 101", "Low confidence")]
    [InlineData(DxfRegularMappingIssueKind.Ambiguous, 101, 37, false, "CAD 101", "Ambiguous")]
    [InlineData(DxfRegularMappingIssueKind.DuplicateDiff, 101, 37, false, "CAD 101", "Duplicate diff")]
    public void IssueRowsPreserveClassificationTitleAndReasonThroughProjection(
        DxfRegularMappingIssueKind kind, int? cadPadId, int? regularPadIndex,
        bool isAggregate, string title, string reason)
    {
        using var culture = TestCulture.UseEnUs();
        var issue = new IndexMappingReportIssueViewModel(new DxfRegularMappingIssue(
            kind, "Review the mapping", CadPadId: cadPadId, RegularPadIndex: regularPadIndex));

        var row = Assert.Single(IndexMappingDecisionRowProjector.Build([issue], []));

        Assert.Equal(isAggregate, row.IsAggregateRow);
        Assert.Equal(!isAggregate, row.IsEntityRow);
        Assert.Equal(title, row.Title);
        Assert.Equal(reason, row.CategoryText);
        Assert.Equal(reason, row.DecisionReasonCodeText);
        Assert.Equal($"reason={reason}, source=n/a, mode=n/a, confidence=n/a", row.DecisionContractText);
        var trace = IndexMappingAlgorithmTraceProjector.Build(row, 3, new DateTime(2026, 11, 8, 12, 34, 56, DateTimeKind.Local));
        Assert.Equal(reason, Assert.Single(trace, entry => entry.Label == "rule id").Value);
    }

    [Theory]
    [InlineData(DxfRegularMaskAuditStatus.ChangedByMask, CadOutputFwDiffAssignmentReasonCode.SegmentOffsetSuspected,
        "Changed", "segment-offset-suspected")]
    [InlineData(DxfRegularMaskAuditStatus.MaskRemovedMatch, CadOutputFwDiffAssignmentReasonCode.InactiveBlocked,
        "Removed", "inactive-blocked")]
    [InlineData(DxfRegularMaskAuditStatus.NoRawBestMatch, CadOutputFwDiffAssignmentReasonCode.NeedsReview,
        "No raw geometry seed", "needs-review")]
    public void MaskRowsPreserveEntityTitleAndReasonThroughProjection(
        DxfRegularMaskAuditStatus status, CadOutputFwDiffAssignmentReasonCode reasonCode,
        string category, string reason)
    {
        using var culture = TestCulture.UseEnUs();
        var audit = new IndexMappingMaskAuditRowViewModel(TestMaskAuditRows.Create(
            CadPadId: 101, OrderedCadIndex: 0, RawSeed: CadBestMatchSeed.Empty, MaskedSeed: CadBestMatchSeed.Empty,
            CsvConfirmedCandidates: [], CsvConfirmedConfidence: null,
            SuggestedDiffIndex: null, CurrentAssignedDiffIndex: null,
            Status: status, Message: "Review the mask", ReasonCode: reasonCode));

        var row = Assert.Single(IndexMappingDecisionRowProjector.Build([], [audit]));

        Assert.False(row.IsAggregateRow);
        Assert.True(row.IsEntityRow);
        Assert.Equal("CAD 101", row.Title);
        Assert.Equal(category, row.CategoryText);
        Assert.Equal(reason, row.DecisionReasonCodeText);
        Assert.Equal($"reason={reason}, source=seed, mode=geometry-only, confidence=n/a", row.DecisionContractText);
        var trace = IndexMappingAlgorithmTraceProjector.Build(row, 3, new DateTime(2026, 11, 8, 12, 34, 56, DateTimeKind.Local));
        Assert.Equal(reason, Assert.Single(trace, entry => entry.Label == "rule id").Value);
    }

    [Theory]
    [InlineData(102, 0, true, false, null)]
    [InlineData(102, 0, false, false, null)]
    [InlineData(102, 1, true, true, null)]
    [InlineData(101, 0, true, true, null)]
    [InlineData(102, 1, false, true, null)]
    [InlineData(101, 0, false, true, null)]
    [InlineData(102, 0, true, true, 7)]
    [InlineData(102, 0, true, false, 8)]
    [InlineData(102, 0, false, false, 7)]
    public void ReportFallbacksExcludeHeldDiffsAndPreserveStoredRepairs(
        int holderCadId, int holderIcIndex, bool hasCsvCandidate, bool expectSuggestion, int? storedRepairDiff)
    {
        using var culture = TestCulture.UseEnUs();
        var cad = TestGeometryFactory.CreateCadPad(101, "signal", 0, 0, 1, 1);
        var grid = TestGeometryFactory.CreateLinearRegularGrid([7]);
        var matches = PadMatcher.Match(new CadPadSet([cad]), grid);
        var seed = new CadBestMatchSeed(0, 0, 7, 1d, 1d);
        var decision = CadOutputFwDiffAssignmentDecision.Empty(101, 0, CadOutputFwDiffAssignmentMode.CsvConstrained) with
        {
            RawSeed = seed,
            MaskedSeed = seed,
            CsvConfirmedCandidates = hasCsvCandidate ? [new(0, 0, 7, 1d, 1d)] : [],
            RepairSuggestionDiffIndex = storedRepairDiff,
        };
        var icByCadId = new Dictionary<int, int> { [101] = 0, [holderCadId] = holderIcIndex };
        var result = DxfRegularMappingUseCase.Analyze(
            new([cad]), grid, new ProjectSettings(),
            expectedDiffIndexByCadId: new Dictionary<int, int> { [holderCadId] = 7 },
            cadToRegular: matches.CadToRegular, cadIcIndexByCadId: icByCadId,
            activeRegularPadIds: new HashSet<int> { 0 },
            assignmentDecisionByCadId: new Dictionary<int, CadOutputFwDiffAssignmentDecision> { [101] = decision });

        var audit = Assert.Single(result.Report.MaskAuditRows!);
        Assert.Equal(storedRepairDiff, audit.Decision.RepairSuggestionDiffIndex);
        Assert.Equal(expectSuggestion && hasCsvCandidate ? 7 : (int?)null, audit.SuggestedDiffIndex);
        var row = IndexMappingDecisionRowViewModel.FromMaskAudit(new IndexMappingMaskAuditRowViewModel(audit));

        var displayedDiff = storedRepairDiff ?? (expectSuggestion ? 7 : (int?)null);
        Assert.Equal(displayedDiff is int diff ? $"diff {diff}" : "-", row.SuggestedDisplay);
        Assert.Equal(expectSuggestion && hasCsvCandidate ? "Suggested: REG 0 / diff 7" : "Suggested: none", row.SuggestedDetailText);
        Assert.Equal(storedRepairDiff ?? (expectSuggestion && hasCsvCandidate ? 7 : (int?)null), row.ApplyDiffIndex);
        Assert.Equal(storedRepairDiff.HasValue || (expectSuggestion && hasCsvCandidate), row.CanApplyDiffOverride);
        Assert.Equal("diff 7", row.RawDisplay);
        Assert.Equal("Raw geometry seed: REG 0 / diff 7", row.RawDetailText);
        Assert.Equal("Masked geometry seed: REG 0 / diff 7", row.MaskedDetailText);
    }

    [Fact]
    public void FromIssue_UnmappedCadWithCandidates_OffersBestRegularOverrideWithoutInventingLocation()
    {
        using var culture = TestCulture.UseEnUs();
        var issue = new IndexMappingReportIssueViewModel(new DxfRegularMappingIssue(
            DxfRegularMappingIssueKind.UnmappedCad, "No assigned Regular pad", DxfIndex: 7, CadPadId: 101,
            TopCandidates: [new(37, 1, 11, 0.9), new(38, 1, 12, 0.8)]));

        var row = IndexMappingDecisionRowViewModel.FromIssue(issue);

        Assert.Equal("Current diff idx 7 has no regular match.", row.Subtitle);
        Assert.Equal("diff 7", row.CurrentDisplay);
        Assert.Equal("diff 11", row.RawDisplay);
        Assert.Equal("diff 11", row.SuggestedDisplay);
        Assert.Equal("Raw geometry seed: none", row.RawDetailText);
        Assert.Equal("Suggested: REG 37 / diff 11", row.SuggestedDetailText);
        Assert.Null(row.LocateRegularPadIndex);
        Assert.Equal(37, row.ApplyRegularPadIndex);
        Assert.True(row.CanLocate);
        Assert.True(row.CanApplyOverride);
        Assert.False(row.CanApplyDiffOverride);
        Assert.Equal("Diff preview: no repair suggestion.", row.DiffRepairPreviewText);
        Assert.True(row.Matches("  #2 DIFF12  "));
        Assert.False(row.Matches("diff999"));
    }

    [Theory]
    [InlineData(DxfRegularMappingIssueKind.CountMismatch, false, "Count mismatch")]
    [InlineData(DxfRegularMappingIssueKind.UnmappedRegular, true, "REG 37")]
    public void FromIssue_WithoutCad_DisablesOverridesAndLocatesOnlyAnIdentifiedRegularPad(
        DxfRegularMappingIssueKind kind, bool hasRegularPad, string expectedTitle)
    {
        using var culture = TestCulture.UseEnUs();
        var issue = new IndexMappingReportIssueViewModel(new DxfRegularMappingIssue(
            kind, "Review visible pad counts", RegularPadIndex: hasRegularPad ? 37 : null,
            DiffIndex: hasRegularPad ? 11 : null));

        var row = IndexMappingDecisionRowViewModel.FromIssue(issue);

        Assert.Equal(expectedTitle, row.Title);
        Assert.Equal(!hasRegularPad, row.IsAggregateRow);
        Assert.Equal(hasRegularPad, row.CanLocate);
        Assert.Equal(hasRegularPad ? 37 : (int?)null, row.LocateRegularPadIndex);
        Assert.False(row.CanApplyOverride);
        Assert.False(row.CanApplyDiffOverride);
        Assert.False(row.CanClearOverride);
        Assert.False(row.HasSegmentScope);
        Assert.False(row.HasCoverageText);
        Assert.Equal("IC/row/segment: n/a", row.SegmentKey);
        Assert.Equal("Segment scope: n/a", row.SegmentScopeText);
        Assert.Equal("-", row.IcDisplayText);
        Assert.Equal("-", row.CadDisplayText);
        Assert.Equal(hasRegularPad ? "37" : "-", row.RegularDisplayText);
        Assert.Equal("-", row.ConfidenceDisplayText);
        Assert.Equal("S5", row.StepTagText);
        Assert.Equal(hasRegularPad, row.IsReasonTagNoCad);
        Assert.Equal(!hasRegularPad, row.IsReasonTagLegacy);
        Assert.False(row.IsReasonTagDirect);
        Assert.Contains("confidence=n/a", row.DecisionContractText, StringComparison.Ordinal);
        Assert.Equal(hasRegularPad ? "Suggested: REG 37 / diff 11" : "Suggested: none", row.SuggestedDetailText);
    }

    [Theory]
    [InlineData(CadOutputFwDiffAssignmentMode.GeometryOnly)]
    [InlineData(CadOutputFwDiffAssignmentMode.CsvConstrained)]
    public void FromMaskAudit_CandidatePreview_AppendsOnlyThreeGeometryChoicesAndOmitsThemInCsvMode(
        CadOutputFwDiffAssignmentMode mode)
    {
        using var culture = TestCulture.UseEnUs();
        var csvConstrained = mode == CadOutputFwDiffAssignmentMode.CsvConstrained;
        var geometryCandidates = Enumerable.Range(0, 4)
            .Select(index => new DxfRegularMaskAuditCandidate(501 + index, 1, 100 + index, 0.9, 0.25)).ToArray();
        var suggestedDiff = csvConstrained ? 101 : 100;
        var audit = TestMaskAuditRows.Create(
            CadPadId: 101, OrderedCadIndex: 0,
            RawSeed: new(501, 1, 100, 0.9, 0.25),
            MaskedSeed: new(csvConstrained ? 502 : 501, 1, suggestedDiff, 0.9, 0.25),
            CsvConfirmedCandidates: csvConstrained ? [geometryCandidates[1]] : geometryCandidates,
            CsvConfirmedConfidence: csvConstrained ? 1 : 0.25,
            SuggestedDiffIndex: suggestedDiff, CurrentAssignedDiffIndex: 99,
            Status: csvConstrained ? DxfRegularMaskAuditStatus.ChangedByMask : DxfRegularMaskAuditStatus.Unchanged,
            Message: "Review the geometry candidates", Mode: mode, RepairSuggestionDiffIndex: suggestedDiff,
            GeometryCandidates: geometryCandidates,
            IcIndex: 1, RowIndex: 7, SegmentIndex: 0, SegmentMemberCount: 4);

        var row = IndexMappingDecisionRowViewModel.FromMaskAudit(new IndexMappingMaskAuditRowViewModel(audit));

        string[] expectedCandidates = csvConstrained
            ? ["#1 diff101 (IC1, regId 502), regular=90.0%, cad=25.0%"]
            : [
                "#1 diff100 (IC1, regId 501), regular=90.0%, cad=25.0%",
                "#2 diff101 (IC1, regId 502), regular=90.0%, cad=25.0%",
                "#3 diff102 (IC1, regId 503), regular=90.0%, cad=25.0%",
                "#4 diff103 (IC1, regId 504), regular=90.0%, cad=25.0%",
                "G#1 diff100 (IC1, regId 501), regular=90.0%, cad=25.0%",
                "G#2 diff101 (IC1, regId 502), regular=90.0%, cad=25.0%",
                "G#3 diff102 (IC1, regId 503), regular=90.0%, cad=25.0%",
            ];
        Assert.False(row.IsAggregateRow);
        Assert.Equal("CAD 101", row.Title);
        Assert.Equal("needs-review", row.DecisionReasonCodeText);
        Assert.Equal(expectedCandidates, row.CandidateLines);
        Assert.Equal($"diff {suggestedDiff}", row.SuggestedDisplay);
        Assert.Equal(suggestedDiff, row.ApplyDiffIndex);
        Assert.Equal($"Diff preview: diff 99 -> diff {suggestedDiff} (passive=no).", row.DiffRepairPreviewText);
        Assert.True(row.CanApplyDiffOverride);
        Assert.True(row.HasCoverageText);
        Assert.True(row.HasSegmentScope);
        Assert.Equal("Segment scope: IC 1, row 7, segment 0, members=4", row.SegmentScopeText);
        Assert.Equal("1", row.IcDisplayText);
        Assert.Equal("101", row.CadDisplayText);
        Assert.Equal(csvConstrained ? "502" : "501", row.RegularDisplayText);
        Assert.Equal(csvConstrained ? "SIM" : "S4", row.StepTagText);
        Assert.Equal(csvConstrained, row.IsReasonTagIncoming);
        Assert.Equal(!csvConstrained, row.IsReasonTagDirect);
        Assert.Equal(csvConstrained ? "1.00" : "0.25", row.ConfidenceDisplayText);
        Assert.Contains(csvConstrained ? "confidence=100.0 %" : "confidence=25.0 %",
            row.DecisionContractText, StringComparison.Ordinal);
    }
}
