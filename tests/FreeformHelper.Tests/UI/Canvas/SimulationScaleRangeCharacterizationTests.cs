// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationScaleRangeCharacterizationTests
{
    [Theory]
    [InlineData(NotchApplySimulationCanvasViewMode.Before, -100d, 100d, 88d)]
    [InlineData(NotchApplySimulationCanvasViewMode.After, -400d, 400d, 349d)]
    [InlineData(NotchApplySimulationCanvasViewMode.Delta, -300d, 300d, 261d)]
    [InlineData(NotchApplySimulationCanvasViewMode.ChangedOnly, -300d, 300d, 261d)]
    public void LegendAndCanvasUseTheSameDisplayRangeAndAbsoluteDelta(
        NotchApplySimulationCanvasViewMode viewMode, double minimum, double maximum, double clamp)
    {
        NotchApplySimulationDiffCell[] cells =
        [
            new(1, 0, 0, 0, 1, -100d, -400d),
            new(2, 0, 1, 0, 2, -20d, -60d),
            new(3, 0, 2, 0, 3, 0d, 0d),
            new(4, 0, 3, 0, 4, 20d, 60d),
            new(5, 0, 4, 0, 5, 100d, 400d),
        ];

        var projection = SimulationOverlayProjectionBuilder.Build(cells, null, viewMode);

        AssertRanges(projection, (minimum, maximum, 300d, clamp, clamp), useNullOverlay: false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyLegendAndEmptyOrNullCanvasOverlayHaveZeroRange(bool useNullOverlay)
    {
        var projection = SimulationOverlayProjectionBuilder.Build([], null, NotchApplySimulationCanvasViewMode.Before);

        AssertRanges(projection, (0d, 0d, 0d, 0d, 0d), useNullOverlay);
    }

    private static void AssertRanges(
        SimulationOverlayProjection projection,
        (double Minimum, double Maximum, double MaximumAbsDelta, double AutoNegativeClampAbs, double AutoPositiveClamp) expected,
        bool useNullOverlay)
    {
        var (minimum, maximum, maximumAbsDelta, autoNegativeClampAbs, autoPositiveClamp) =
            PadCanvasOverlayData.ReplaceSimulationOverlay(
                new Dictionary<int, NotchApplySimulationAaDisplayCell>(),
                useNullOverlay ? null : projection.OverlayItems,
                static item => item.RegularPadId,
                static item => item.DisplayValue,
                static item => item.DeltaValue);
        var legend = projection.LegendRange;

        Assert.Equal(expected, (legend.Minimum, legend.Maximum, legend.MaximumAbsDelta,
            legend.AutoNegativeClampAbs, legend.AutoPositiveClamp));
        Assert.Equal(expected, (minimum, maximum, maximumAbsDelta, autoNegativeClampAbs, autoPositiveClamp));
    }
}
