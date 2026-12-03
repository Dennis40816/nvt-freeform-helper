// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class PadCanvasCoverageLabelTests
{
    private static readonly int[] _padIds = [1, 2, 3, 4, 6, 7];

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CoverageLabels_KeepSelectionOrderDirectionSumsAndFirstPadBounds(bool onRegular)
    {
        var canvas = CreateCanvas();
        canvas.RegularPads = [.. canvas.RegularPads!, TestGeometryFactory.CreateRegularPad(0, 0, 1, 700, -300, 720, -280)];
        canvas.CadPads = [.. canvas.CadPads!, TestGeometryFactory.CreateCadPad(1, "test", 700, -300, 720, -280)];
        canvas.PadMatchLinks =
        [
            Link(1, 9, 0.1, 0.123), Link(1, 9, 0.2, 0.456), Link(2, 9, 0.63, 0.11),
            Link(1, 8, 0.9, 0.9), Link(3, 9, 0, 0), Link(4, 9, -0.1, -0.1),
            Link(5, 9, 0.4, 0.4), Link(6, 8, 0.5, 0.5),
        ];
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).UnionWith([2, 7, 1, 3, 4, 5, 6]);
        PadCanvasPrivateAccess.SelectedCadIds(canvas).UnionWith([2, 7, 1, 3, 4, 5, 6]);

        var labels = (onRegular
            ? PadCanvasPrivateAccess.GetRegularCoverageLabels(canvas, 9)
            : PadCanvasPrivateAccess.GetCadCoverageLabels(canvas, 9)).ToArray();

        Assert.Equal(2, labels.Length);
        Assert.Equal(new Point2(200, -300), labels[0].Center);
        Assert.Equal(new Point2(100, -300), labels[1].Center);
        Assert.Equal(onRegular ? 0.11 : 0.63, labels[0].Coverage, 12);
        Assert.Equal(onRegular ? 0.579 : 0.3, labels[1].Coverage, 12);

        PadMatchLink Link(int targetId, int sourceId, double regularCoverage, double cadCoverage) =>
            new(onRegular ? sourceId : targetId, onRegular ? targetId : sourceId, 1, regularCoverage, cadCoverage);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Drawing_VisitsEveryLabelInSelectionOrderAndAvoidsEarlierLabels(bool onRegular)
    {
        var canvas = CreateCanvas();
        canvas.RegularPads = [TestGeometryFactory.CreateRegularPad(0, 0, 1, 590, -310, 610, -290),
                              TestGeometryFactory.CreateRegularPad(0, 1, 2, 590, -310, 610, -290)];
        canvas.CadPads = [TestGeometryFactory.CreateCadPad(1, "test", 590, -310, 610, -290),
                          TestGeometryFactory.CreateCadPad(2, "test", 590, -310, 610, -290)];
        canvas.PadMatchLinks = onRegular
            ? [new(9, 1, 1, 0.3, 0.579), new(9, 2, 1, 0.63, 0.11)]
            : [new(1, 9, 1, 0.3, 0.579), new(2, 9, 1, 0.63, 0.11)];
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).UnionWith(onRegular ? [2, 1] : [9]);
        PadCanvasPrivateAccess.SelectedCadIds(canvas).UnionWith(onRegular ? [9] : [2, 1]);
        var occupied = new List<Rect>();

        Draw(canvas, occupied);

        Assert.Equal(2, occupied.Count);
        AssertLabel(occupied[0], onRegular ? "M 11%" : "M 63%", 600);
        AssertLabel(occupied[1], onRegular ? "M 57.9%" : "M 30%", 600);
        Assert.Equal(296, occupied[0].Deflate(2).Bottom);
        Assert.Equal(304, occupied[1].Deflate(2).Top);
        Assert.False(occupied[0].Intersects(occupied[1]));
    }

    [AvaloniaTheory]
    [InlineData(true, 0.82, false, 600)]
    [InlineData(false, 0.82, false, 100)]
    [InlineData(true, 0, false, 100)]
    [InlineData(true, 0.82, true, 100)]
    public void SinglePair_PrefersCadCoverageAndFallsBackWhenNoRegularLabelWasDrawn(
        bool hasRegularPad, double cadCoverage, bool blockRegularLabel, double expectedX)
    {
        var canvas = CreateCanvas();
        canvas.RegularPads = hasRegularPad ? [TestGeometryFactory.CreateRegularPad(0, 0, 1, 590, -310, 610, -290)] : null;
        canvas.CadPads = [TestGeometryFactory.CreateCadPad(1, "test", 90, -310, 110, -290)];
        canvas.PadMatchLinks = [new(1, 1, 1, 0.37, cadCoverage)];
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(1);
        PadCanvasPrivateAccess.SelectedCadIds(canvas).Add(1);
        var occupied = new List<Rect>();
        if (blockRegularLabel)
        {
            occupied.Add(new Rect(400, 0, 400, 600));
        }

        Draw(canvas, occupied);

        Assert.Equal(blockRegularLabel ? 2 : 1, occupied.Count);
        AssertLabel(occupied[^1], expectedX == 600 ? "M 82%" : "M 37%", expectedX);
        Assert.Equal(296, occupied[^1].Deflate(2).Bottom);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NotchPreview_PreservesPreferredLabelSide(bool preferBelow)
    {
        var canvas = CreateCanvas();
        canvas.ShowNotchToRegularLabels = preferBelow;
        canvas.NotchCanvasPreviewItems = [new(1, 0, 1, false, [], [], [], [])];
        canvas.PadMatchLinks = [new(1, 1, 1, 0.37, 0.82)];
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(1);
        PadCanvasPrivateAccess.SelectedCadIds(canvas).Add(1);
        var occupied = new List<Rect>();

        Draw(canvas, occupied);

        var rect = Assert.Single(occupied).Deflate(2);
        Assert.Equal(100, rect.Center.X);
        Assert.Equal(preferBelow ? 304 : 296, preferBelow ? rect.Top : rect.Bottom);
    }

    private static PadCanvas CreateCanvas()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var canvas = new PadCanvas
        {
            RegularPads = _padIds.Select(id =>
                TestGeometryFactory.CreateRegularPad(0, id, id, (id * 100) - 10, -310, (id * 100) + 10, -290)).ToArray(),
            CadPads = _padIds.Select(id =>
                TestGeometryFactory.CreateCadPad(id, "test", (id * 100) - 10, -310, (id * 100) + 10, -290)).ToArray(),
        };
        canvas.Resources["CanvasMatchRatioFontSize"] = 11d;
        canvas.Resources["FontSizeSm"] = 11d;
        canvas.Resources["FontSizeMd"] = 13d;
        canvas.Resources["CanvasMatchRatioPaddingX"] = 6d;
        canvas.Resources["CanvasMatchRatioPaddingY"] = 3d;
        canvas.Resources["CanvasMatchRatioOffsetY"] = 4d;
        canvas.Resources["CanvasMatchRatioLabelMinGap"] = 2d;
        canvas.Resources["CanvasMatchRatioLabelMaxSearchRings"] = 1d;
        canvas.Measure(new Size(800, 600));
        canvas.Arrange(new Rect(0, 0, 800, 600));
        PadCanvasPrivateAccess.Zoom(canvas) = 1;
        PadCanvasPrivateAccess.Pan(canvas) = default;
        return canvas;
    }

    private static void Draw(PadCanvas canvas, IList<Rect> occupied)
    {
        var group = new DrawingGroup();
        using var context = group.Open();
        PadCanvasPrivateAccess.DrawMatchAllocationLabels(canvas, context, occupied);
    }

    private static void AssertLabel(Rect occupied, string text, double centerX)
    {
        var typeface = new Typeface((FontFamily)Avalonia.Application.Current!.Resources["FontFamilyUi"]!,
            FontStyle.Normal, FontWeight.SemiBold);
        using var layout = new TextLayout(text, typeface, 11, Brushes.Black);
        var rect = occupied.Deflate(2);
        Assert.Equal(centerX, rect.Center.X);
        Assert.Equal(layout.Width + 12, rect.Width, 8);
        Assert.Equal(layout.Height + 6, rect.Height, 8);
    }
}
