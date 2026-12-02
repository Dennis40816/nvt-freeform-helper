// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CadOutputFwDiffRepairSourceTests
{
    [Fact]
    public void MarkAutoRepairedCopiesOnlyRequestedSourcesAndPreservesInputAndOrder()
    {
        var decision = new CadOutputFwDiffAssignmentDecision(
            CadPadId: 30,
            OrderedCadIndex: 4,
            Mode: CadOutputFwDiffAssignmentMode.CsvConstrained,
            RawSeed: CadBestMatchSeed.Empty with { BestMatchFwDiffIndex = 6 },
            MaskedSeed: CadBestMatchSeed.Empty with { BestMatchFwDiffIndex = 7 },
            GeometryCandidates: [new DxfRegularMaskAuditCandidate(11, 1, 6, 0.8, 0.7)],
            CsvConfirmedCandidates: [new DxfRegularMaskAuditCandidate(12, 1, 7, 0.9, 0.6)],
            CurrentPrimaryDiffIndex: 7,
            PassiveCompensationDiffIndex: 8,
            RepairSuggestionDiffIndex: 9,
            ReasonCode: CadOutputFwDiffAssignmentReasonCode.SegmentOffsetSuspected,
            DecisionSource: CadOutputFwDiffAssignmentDecisionSource.Seed,
            Confidence: 0.85,
            DetectedOffset: 1,
            OffsetSupportCount: 3,
            OffsetSupportRatio: 0.75,
            SegmentConfidence: 0.95,
            IcIndex: 1,
            RowIndex: 2,
            SegmentIndex: 3,
            SegmentMemberCount: 4);
        var untouched = CadOutputFwDiffAssignmentDecision.Empty(10, 5, CadOutputFwDiffAssignmentMode.GeometryOnly) with
        {
            DecisionSource = CadOutputFwDiffAssignmentDecisionSource.ManualOverride,
        };
        var other = decision with { CadPadId = 20, OrderedCadIndex = 6 };
        var decisions = new Dictionary<int, CadOutputFwDiffAssignmentDecision>
        {
            [30] = decision,
            [10] = untouched,
            [20] = other,
        };
        int[] repairedCadIds = [20, 30, 999, 20];

        var marked = CadOutputFwDiffIndexAssignmentService.MarkAutoRepaired(decisions, repairedCadIds);

        Assert.NotSame(decisions, marked);
        Assert.Equal<int>([30, 10, 20], decisions.Keys);
        Assert.Equal<int>([30, 10, 20], marked.Keys);
        Assert.Equal<int>([20, 30, 999, 20], repairedCadIds);
        Assert.Same(decision, decisions[30]);
        Assert.Same(untouched, decisions[10]);
        Assert.Same(other, decisions[20]);
        Assert.Same(untouched, marked[10]);
        Assert.Equal(decision with { DecisionSource = CadOutputFwDiffAssignmentDecisionSource.AutoRepaired }, marked[30]);
        Assert.Equal(other with { DecisionSource = CadOutputFwDiffAssignmentDecisionSource.AutoRepaired }, marked[20]);
    }

    [Fact]
    public void SelectAssignedAutoRepairedKeepsOnlyRepairedPadsThatStillHaveADiff()
    {
        static CadOutputFwDiffAssignmentDecision Decision(int cadId, CadOutputFwDiffAssignmentDecisionSource source) =>
            CadOutputFwDiffAssignmentDecision.Empty(cadId, cadId, CadOutputFwDiffAssignmentMode.CsvConstrained) with
            {
                DecisionSource = source,
            };
        var decisions = new Dictionary<int, CadOutputFwDiffAssignmentDecision>
        {
            [30] = Decision(30, CadOutputFwDiffAssignmentDecisionSource.AutoRepaired),
            [10] = Decision(10, CadOutputFwDiffAssignmentDecisionSource.AutoRepaired),
            [20] = Decision(20, CadOutputFwDiffAssignmentDecisionSource.Seed),
        };
        var assigned = new Dictionary<int, int> { [30] = 7, [20] = 8 };

        var kept = CadOutputFwDiffIndexAssignmentService.SelectAssignedAutoRepairedCadPadIds(decisions, assigned);

        Assert.Equal<int>([30], kept);
    }
}
