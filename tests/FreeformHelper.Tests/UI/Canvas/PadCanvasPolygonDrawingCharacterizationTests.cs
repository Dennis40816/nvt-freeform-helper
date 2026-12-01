using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class PadCanvasPolygonDrawingCharacterizationTests
{
    [AvaloniaTheory]
    [InlineData(3)]
    [InlineData(4)]
    public void CadCache_BuildsClosedFilledGeometry_AndReusesIt(int vertices)
    {
        var canvas = new PadCanvas { CadPads = [Pad(1, Polygon(vertices))] };

        PadCanvasPrivateAccess.EnsureCadGeometryCache(canvas);
        var cache = Assert.IsType<Dictionary<int, Geometry>>(PadCanvasPrivateAccess.CadGeometryCache(canvas));
        var geometry = Assert.IsType<StreamGeometry>(cache[1]);
        AssertPolygon(geometry, vertices);

        PadCanvasPrivateAccess.EnsureCadGeometryCache(canvas);
        Assert.Same(cache, PadCanvasPrivateAccess.CadGeometryCache(canvas));
        Assert.Same(geometry, cache[1]);
    }

    [AvaloniaTheory]
    [InlineData(3)]
    [InlineData(4)]
    public void NotchPreview_DrawsEachOutlineOnce(int vertices)
    {
        var canvas = new NotchPreviewCanvas
        {
            CadPad = Pad(1, Square(0)),
            ToFullPolygons = [Polygon(vertices)],
        };
        canvas.Resources["ColorNotchToFullOutline"] = Colors.Magenta;

        var outlines = Draw(canvas).Where(drawing => PenColor(drawing) == Colors.Magenta).ToArray();

        AssertPolygon(Assert.IsAssignableFrom<Geometry>(Assert.Single(outlines).Geometry), vertices);
    }

    [AvaloniaTheory]
    [InlineData(0.5, true, true, true)]
    [InlineData(0.0, true, true, true)]
    [InlineData(-1.0, true, true, true)]
    [InlineData(2.0, true, true, true)]
    [InlineData(0.5, false, true, true)]
    [InlineData(0.5, true, false, true)]
    [InlineData(0.5, true, true, false)]
    public void NotchStages_KeepSelectionBrushOpacityAndOrder(double opacity, bool seed, bool candidate, bool final)
    {
        var canvas = CreateStageCanvas(opacity);
        canvas.ShowNotchToFullSeedOverlay = seed;
        canvas.ShowNotchToFullCandidateOverlay = candidate;
        canvas.ShowNotchToFullFinalOverlay = final;

        var drawings = StageDrawings(canvas);
        var expected = new List<(double X, byte Channel, int FillAlpha)>();
        if (seed)
        {
            expected.AddRange([(10, 10, 80), (20, 10, 80), (40, 10, 80)]);
        }
        if (candidate)
        {
            expected.AddRange([(110, 20, 100), (120, 20, 100), (140, 20, 100)]);
        }
        if (final)
        {
            expected.AddRange([(210, 30, 30), (220, 30, 30)]);
        }

        Assert.Equal(expected.Count, drawings.Length);
        for (var i = 0; i < expected.Count; i++)
        {
            var (x, channel, fillAlpha) = expected[i];
            Assert.Equal(new Rect(x, 0, 2, 2), drawings[i].Geometry!.Bounds);
            var clamped = Math.Clamp(opacity, 0, 1);
            var fill = Assert.IsAssignableFrom<ISolidColorBrush>(drawings[i].Brush);
            var pen = Assert.IsAssignableFrom<ISolidColorBrush>(drawings[i].Pen!.Brush);
            Assert.Equal((byte)Math.Round(200 * clamped), pen.Color.A);
            Assert.Equal(channel, pen.Color.R);
            Assert.Equal(1, pen.Opacity);
            Assert.Equal(1, fill.Opacity);
            Assert.Equal((byte)Math.Round(fillAlpha * clamped), fill.Color.A);
            Assert.Equal(fill.Color.A == 0 ? Colors.Transparent : Color.FromArgb(fill.Color.A, channel, 2, 3), fill.Color);
            Assert.Equal(channel == 10 ? 3 : channel == 20 ? 4 : 5, drawings[i].Pen!.Thickness);
        }
    }

    [AvaloniaFact]
    public void NotchStages_WithCadHidden_DrawNothing()
    {
        var canvas = CreateStageCanvas(1);
        canvas.ShowCad = false;

        Assert.Empty(StageDrawings(canvas));
    }

    private static PadCanvas CreateStageCanvas(double opacity)
    {
        var tooSmall = new[] { Tiny(1e-12), Tiny(0.5e-12) };
        var canvas = new PadCanvas
        {
            CadPads = [Pad(1, Square(0)), Pad(2, Square(4)), Pad(3, Square(8))],
            ShowCad = true,
            ShowRegular = false,
            ShowAxisLabels = false,
            ShowNotchToRegularLabels = false,
            ShowNotchToFullSeedOverlay = true,
            ShowNotchToFullCandidateOverlay = true,
            ShowNotchToFullFinalOverlay = true,
            CadLineOpacity = opacity,
            CadLineWidth = 1,
            RegularLineWidth = 1,
            HighlightStrokeWidthAdjust = 0,
            NotchCanvasPreviewItems =
            [
                new(1, 0, 1, true, [Square(10), .. tooSmall], [Square(110), .. tooSmall], [Square(310)], [Square(210), .. tooSmall]),
                new(2, 0, 1, true, [Square(20)], [Square(120)], [Square(220)], []),
                new(3, 0, 1, false, [Square(30)], [Square(130)], [Square(230)], [Square(330)]),
                new(4, 0, 1, true, [Square(40)], [Square(140)], [Square(240)], [Square(340)]),
            ],
        };
        canvas.Resources["CanvasCadSelectedStrokeWidthAdd"] = 1d;
        canvas.Resources["CanvasNotchToFullFinalFillOpacity"] = 0.25d;
        SetStageResources(canvas, "Seed", 10, 80, 1);
        SetStageResources(canvas, "Candidate", 20, 100, 2);
        SetStageResources(canvas, "", 30, 120, 3);
        return canvas;
    }

    private static void SetStageResources(PadCanvas canvas, string stage, byte channel, byte alpha, double width)
    {
        canvas.Resources[$"ColorNotchToFull{stage}Outline"] = Color.FromArgb(200, channel, 2, 3);
        canvas.Resources[$"ColorNotchToFull{stage}Fill"] = Color.FromArgb(alpha, channel, 2, 3);
        canvas.Resources[$"CanvasNotchToFull{(stage.Length == 0 ? "Final" : stage)}StrokeWidthAdd"] = width;
    }

    private static GeometryDrawing[] StageDrawings(PadCanvas canvas) => Draw(canvas)
        .Where(drawing => PenColor(drawing) is { R: 10 or 20 or 30, G: 2, B: 3 }).ToArray();

    private static Color? PenColor(GeometryDrawing drawing) => (drawing.Pen?.Brush as ISolidColorBrush)?.Color;

    private static GeometryDrawing[] Draw(Control canvas)
    {
        canvas.Measure(new Size(800, 600));
        canvas.Arrange(new Rect(0, 0, 800, 600));
        var group = new DrawingGroup();
        using (var context = group.Open())
        {
            canvas.Render(context);
        }
        return Geometries(group).ToArray();
    }

    private static IEnumerable<GeometryDrawing> Geometries(Drawing drawing)
    {
        if (drawing is GeometryDrawing geometry)
        {
            yield return geometry;
        }
        else if (drawing is DrawingGroup group)
        {
            foreach (var child in group.Children.SelectMany(Geometries))
            {
                yield return child;
            }
        }
    }

    private static void AssertPolygon(Geometry geometry, int vertices)
    {
        Assert.Equal(new Rect(2, 3, 4, 4), geometry.Bounds);
        Assert.Equal(vertices == 4, geometry.FillContains(new Point(3, 4)));
        Assert.False(geometry.FillContains(new Point(5, 6)));
        if (vertices == 4)
        {
            Assert.True(geometry.StrokeContains(new Pen(Brushes.Black, 0.1), new Point(2, 4)));
        }
    }

    // Three points are collinear (no fill); four points make a filled shape with a closing edge.
    private static Polygon2 Polygon(int count) => count == 4
        ? new([new(2, 3), new(6, 3), new(2, 7), new(2, 6)])
        : new([new(2, 3), new(4, 5), new(6, 7)]);

    private static Polygon2 Tiny(double area) => new([new(0, 0), new(1, 0), new(0, area * 2)]);

    private static Polygon2 Square(double x) => new([new(x, 0), new(x + 2, 0), new(x + 2, 2), new(x, 2)]);

    private static CadPad Pad(int id, Polygon2 polygon) => new(id, $"CAD{id}", "test", polygon);
}
