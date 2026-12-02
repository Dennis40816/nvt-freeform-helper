// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationDiffFlowTests
{
    [Fact]
    public void CompleteFlowRetainsBalancedAndZeroSourceDiffsWhenResidualPreviewIsEmpty()
    {
        var result = NotchApplySimulationResult.Unsupported(
            NotchAlgorithmVersion.V22, NotchApplySimulationAggregationMode.SingleFrame, 1) with
        {
            IsSupported = true,
            Cells = [new NotchApplySimulationDiffCell(0, 0, 0, 0, 10, 100d, 61d)],
            Actions =
            [
                new(NotchAlgorithmVersion.V22, 0, 10, 0, null, [1], 100, 50, 100d, 50d,
                    [new NotchApplySimulationLeg(11, 50, 50d)]),
                new(NotchAlgorithmVersion.V22, 0, 11, 1, null, [2], 100, 90, 100d, 90d,
                    [new NotchApplySimulationLeg(10, 10, 10d)]),
                new(NotchAlgorithmVersion.V22, 1, 10, 2, null, [3], 100, 100, 0d, 0d, []),
            ],
        };

        var audit = SimulationSafetyAuditService.Analyze(result, highRiskPreviewCount: 0);

        Assert.Equal(1, audit.TotalNetFlowResidualCount);
        Assert.Empty(audit.NetFlowResiduals);
        Assert.Equal(3, audit.FlowByDiff.Count);
        Assert.Equal(new SimulationDiffFlow(-50d, 10d), audit.FlowByDiff[new NotchDiffKey(0, 10)]);
        Assert.Equal(new SimulationDiffFlow(-10d, 50d), audit.FlowByDiff[new NotchDiffKey(0, 11)]);
        Assert.Equal(new SimulationDiffFlow(0d, 0d), audit.FlowByDiff[new NotchDiffKey(1, 10)]);
    }
}
