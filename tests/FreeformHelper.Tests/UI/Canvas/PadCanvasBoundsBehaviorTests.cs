// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class PadCanvasBoundsBehaviorTests
{
    [AvaloniaFact]
    public async Task FitToContent_UnitesBothPadKinds_IgnoresEmptyBounds_AndRefreshesAfterReplacement()
    {
        var canvas = CreateCanvas();
        canvas.ShowCad = false;
        canvas.ShowRegular = false;
        canvas.CadPads =
        [
            TestGeometryFactory.CreateCadPad(1, "Test", -20, -10, -10, 10),
            TestGeometryFactory.CreateCadPad(2, "Test", -900, -900, -900, -800),
        ];
        canvas.RegularPads =
        [
            TestGeometryFactory.CreateRegularPad(0, 0, 0, 10, 20, 30, 40),
            TestGeometryFactory.CreateRegularPad(0, 1, 1, 800, 900, 900, 900),
        ];
        await AssertFitAsync(canvas, new Rect2(-20, -10, 30, 40));
        await AssertFitAsync(canvas, new Rect2(-20, -10, 30, 40));

        canvas.CadPads = [TestGeometryFactory.CreateCadPad(1, "Test", -40, -30, -10, 10)];
        await AssertFitAsync(canvas, new Rect2(-40, -30, 30, 40));

        canvas.RegularPads = [TestGeometryFactory.CreateRegularPad(0, 0, 0, 10, 20, 60, 80)];
        await AssertFitAsync(canvas, new Rect2(-40, -30, 60, 80));

        canvas.FitBoundsOverride = new Rect2(100, 200, 130, 240);
        await AssertFitAsync(canvas, canvas.FitBoundsOverride.Value);
        canvas.FitBoundsOverride = default(Rect2);
        await AssertFitAsync(canvas, new Rect2(-40, -30, 60, 80));
    }

    [AvaloniaTheory]
    [InlineData(true, false, -15, 0)]
    [InlineData(false, true, 20, 30)]
    [InlineData(true, true, 5, 15)]
    public void FocusSelection_UsesOnlySelectedNonemptyBounds_AndPreservesZoom(
        bool selectCad, bool selectRegular, double centerX, double centerY)
    {
        var canvas = CreateCanvas();
        canvas.CadPads =
        [
            TestGeometryFactory.CreateCadPad(1, "Test", -20, -10, -10, 10),
            TestGeometryFactory.CreateCadPad(2, "Test", -900, -900, -900, -800),
            TestGeometryFactory.CreateCadPad(3, "Test", -500, -500, -400, -400),
        ];
        canvas.RegularPads =
        [
            TestGeometryFactory.CreateRegularPad(0, 0, 0, 10, 20, 30, 40),
            TestGeometryFactory.CreateRegularPad(0, 1, 1, 800, 900, 900, 900),
            TestGeometryFactory.CreateRegularPad(0, 2, 2, 400, 400, 500, 500),
        ];
        canvas.SetSelection(selectCad ? [1, 2, 99] : [], selectRegular ? [0, 1, 99] : []);

        canvas.FocusSelection();

        Assert.Equal(new Point(200, 150), canvas.WorldToScreen(new Point2(centerX, centerY)));
        Assert.Equal(1, canvas.GetViewFrameSnapshot().Zoom);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task FitAndFocus_WithoutNonemptyBounds_LeaveViewUnchanged(int inputKind)
    {
        var canvas = CreateCanvas();
        if (inputKind == 1)
        {
            canvas.CadPads = [];
            canvas.RegularPads = [];
        }
        else if (inputKind == 2)
        {
            canvas.CadPads = [TestGeometryFactory.CreateCadPad(1, "Test", -10, 0, -10, 10)];
            canvas.RegularPads = [TestGeometryFactory.CreateRegularPad(0, 0, 0, 10, 20, 30, 20)];
        }
        canvas.SetSelection([1, 99], [0, 99]);
        var before = canvas.GetViewFrameSnapshot();

        canvas.FitToContent();
        await HeadlessUiPump.FlushQueueAsync();
        canvas.FocusSelectionWithMinZoom(3);
        var after = canvas.GetViewFrameSnapshot();

        Assert.Equal(before.Zoom, after.Zoom);
        Assert.Equal(before.Pan, after.Pan);
    }

    private static async Task AssertFitAsync(PadCanvas canvas, Rect2 expectedBounds)
    {
        var reference = CreateCanvas();
        reference.RegularPads = canvas.RegularPads;
        reference.FitBoundsOverride = expectedBounds;
        reference.FitToContent();
        canvas.FitToContent();
        await HeadlessUiPump.FlushQueueAsync();

        var expected = reference.GetViewFrameSnapshot();
        var actual = canvas.GetViewFrameSnapshot();
        Assert.Equal(expected.Zoom, actual.Zoom);
        Assert.Equal(expected.Pan, actual.Pan);
    }

    private static PadCanvas CreateCanvas()
    {
        var canvas = new PadCanvas { Width = 400, Height = 300 };
        canvas.Measure(new Size(400, 300));
        canvas.Arrange(new Rect(0, 0, 400, 300));
        return canvas;
    }
}
