// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationDeltaViolationCharacterizationTests
{
    [Fact]
    public void Detect_AccumulatesSourceAndTargetFlowByIcDiffAndOrdersByRegularPad()
    {
        NotchApplySimulationDiffCell[] cells =
        [
            new(8, 0, 0, 1, 10, 100d, 90d),
            new(4, 0, 1, 0, 11, 0d, 4d),
            new(2, 0, 2, 0, 10, 100d, 95d),
        ];
        NotchApplySimulationAction[] actions =
        [
            CreateAction(0, 10, -10d, new NotchApplySimulationLeg(11, 0, 7d)),
            CreateAction(0, 11, -2d, new NotchApplySimulationLeg(10, 0, 10d)),
            CreateAction(1, 10, -7d),
        ];

        var violations = SimulationDeltaViolationService.Detect(cells, actions);
        var selectedArea = SimulationDeltaViolationService.Detect(cells, actions, selectedAreaIcIndex: 1);

        Assert.Equal<SimulationDeltaViolation>(
            [new(2, 0, 10, 0d, -5d), new(4, 0, 11, 5d, 4d), new(8, 1, 10, -7d, -10d)],
            violations);
        Assert.Equal(new SimulationDeltaViolation(8, 1, 10, -7d, -10d), Assert.Single(selectedArea));
        Assert.Empty(SimulationDeltaViolationService.Detect(cells, []));
        Assert.Empty(SimulationDeltaViolationService.Detect([], actions));
    }

    [Theory]
    [InlineData(1e-9, 5d, 0)]
    [InlineData(2e-9, 1e-9, 0)]
    [InlineData(2e-9, 0d, 1)]
    public void Detect_AppliesToleranceToEachContributionAndToTheFinalDifference(
        double expectedDelta, double actualDelta, int expectedCount)
    {
        NotchApplySimulationDiffCell[] cells = [new(0, 0, 0, 0, 10, 0d, actualDelta)];
        NotchApplySimulationAction[] actions = [CreateAction(0, 10, expectedDelta)];

        var violations = SimulationDeltaViolationService.Detect(cells, actions);

        Assert.Equal(expectedCount, violations.Count);
    }

    [Fact]
    public void Detect_UnmodeledCellDeltaIsIgnoredWhileSafetyAuditReportsItsResidual()
    {
        NotchApplySimulationDiffCell[] cells =
        [
            new(0, 0, 0, 0, 10, 100d, 90d),
            new(1, 0, 1, 0, 11, 100d, 110d),
            new(2, 0, 2, 0, 12, 0d, 5d),
        ];
        NotchApplySimulationAction[] actions =
            [CreateAction(0, 10, -10d, new NotchApplySimulationLeg(11, 10, 10d))];
        var simulation = NotchApplySimulationResult.Unsupported(
            NotchAlgorithmVersion.V22, NotchApplySimulationAggregationMode.SingleFrame, 1) with
        {
            IsSupported = true,
            Cells = cells,
            Actions = actions,
        };

        var violations = SimulationDeltaViolationService.Detect(cells, actions);
        var audit = SimulationSafetyAuditService.Analyze(simulation);

        Assert.Empty(violations);
        Assert.Equal(1, audit.TotalNetFlowResidualCount);
        var residual = Assert.Single(audit.NetFlowResiduals);
        Assert.Equal(2, residual.RegularPadId);
        Assert.Equal(5d, residual.ResidualValue);
    }

    private static NotchApplySimulationAction CreateAction(
        int icIndex, int anchorDiffIndex, double delta, params NotchApplySimulationLeg[] legs) =>
        new(NotchAlgorithmVersion.V22, icIndex, anchorDiffIndex, 0, null, [], 100, 100, 0d, delta, legs);
}
