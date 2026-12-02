// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationImpactProjectorTests
{
    [Theory]
    [InlineData(0d, null)]
    [InlineData(1e-9, null)]
    [InlineData(-1e-9, null)]
    [InlineData(2e-9, -100d)]
    [InlineData(-2e-9, -100d)]
    public void PercentChangeUsesTheExistingDenominatorBoundary(double beforeValue, double? expected)
    {
        Assert.Equal(expected, SimulationImpactProjector.CalculatePercentChange(beforeValue, 0d));
    }

    [Fact]
    public void SourceAtEpsilonIsOmittedAndZeroTargetKeepsSourceRowOrder()
    {
        NotchApplySimulationAction[] actions =
        [
            new(NotchAlgorithmVersion.V22, 0, 10, 0, null, [9, 2], 100, 100, 0d, 1e-9,
                [new NotchApplySimulationLeg(11, 0, 0d)]),
        ];
        var padsByDiff = new Dictionary<(int IcIndex, int DiffIndex), int[]> { [(0, 10)] = [0], [(0, 11)] = [1] };

        var impacts = SimulationImpactProjector.BuildIndex(actions, padsByDiff);

        Assert.False(impacts.ContainsKey(0));
        Assert.Equal(new NotchApplySimulationImpactItemViewModel(
            "Target receive", "From FW Diff Idx 10 at 0%", "CAD - · anchor REG 0", "0", "Rows: #9, #2"),
            Assert.Single(impacts[1]));
    }
}
