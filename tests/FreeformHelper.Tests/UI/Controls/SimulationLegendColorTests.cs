// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SimulationLegendColorTests
{
    [AvaloniaTheory]
    [InlineData(false, false, 5d, 10d, 40d, 20d)]
    [InlineData(false, false, 5d, -40d, -10d, -20d)]
    [InlineData(false, false, 5d, -20d, 80d, -10d)]
    [InlineData(false, false, 5d, -20d, 80d, 40d)]
    [InlineData(true, false, 5d, -20d, 80d, -10d)]
    [InlineData(true, false, 5d, -20d, 80d, 0d)]
    [InlineData(false, true, 10d, 0d, 40d, 5d)]
    [InlineData(false, true, 10d, -20d, 40d, -5d)]
    [InlineData(false, true, 0d, 0d, 40d, 0d)]
    [InlineData(false, true, 0d, 0d, 40d, 5d)]
    [InlineData(true, true, 0d, -20d, 40d, 0d)]
    [InlineData(false, false, 5d, 0d, 0d, 0d)]
    public void LegendAndCanvasGiveTheSameRgbaAtAValue(
        bool delta, bool threshold, double th, double minimum, double maximum, double value)
    {
        var cells = new[] { Cell(0, minimum), Cell(1, maximum), Cell(2, value) };
        var canvas = new PadCanvas
        {
            ShowSimulationRegularOverlay = true,
            SimulationRegularOverlayViewMode = delta ? NotchApplySimulationCanvasViewMode.Delta : NotchApplySimulationCanvasViewMode.Before,
            SimulationRegularOverlayColorMode = threshold ? NotchApplySimulationCanvasColorMode.Threshold : NotchApplySimulationCanvasColorMode.Auto,
            SimulationRegularOverlayThresholdValue = th,
            SimulationRegularOverlayItems = cells,
        };
        var legend = new SimulationColorLegend
        {
            Range = SimulationColorScaleResolver.ComputeScaleRange(
                minimum == 0d && maximum == 0d ? [] : cells, static c => c.DisplayValue, static c => c.DeltaValue),
            IsBeforeAfterView = !delta,
            IsThresholdMode = threshold,
            Threshold = th,
        };
        var pad = TestGeometryFactory.CreateLinearRegularGrid([0, 1, 2]).Pads[2];

        var expected = Assert.IsAssignableFrom<ISolidColorBrush>(PadCanvasPrivateAccess.TryBuildSimulationRegularFillBrush(canvas, pad));
        var actual = Assert.IsAssignableFrom<ISolidColorBrush>(legend.GetBrush(value));

        Assert.Equal(expected.Color, actual.Color);
        Assert.Equal(expected.Opacity, actual.Opacity);
    }

    private static NotchApplySimulationAaDisplayCell Cell(int id, double value) =>
        new(id, 0, id, 0, id, 0, id, 0d, value, value, value, true, string.Empty);
}
