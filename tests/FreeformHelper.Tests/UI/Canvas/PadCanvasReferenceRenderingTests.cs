// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class PadCanvasReferenceRenderingTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReferenceDashesAreMaskedOnlyUnderSensorGeometryAsync(bool sensorSelected)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var reference = TestGeometryFactory.CreateCadPad(1, "reference", 0, 0, 20, 20);
        var sensor = TestGeometryFactory.CreateCadPad(2, "sensor", 10, -2, 22, 22);
        var canvas = new PadCanvas
        {
            ShowCad = true,
            ShowRegular = true,
            ShowAxisLabels = false,
            CadFillOpacity = 0.2,
            ColorCadByArea = false,
            RegularFillOpacity = 0,
            RegularPads = [TestGeometryFactory.CreateRegularPad(0, 0, 0, 12, 0, 16, 20)],
            CadPads = [sensor],
            ReferencePads = new Dictionary<int, CadPad> { [reference.Id] = reference },
        };
        var window = new Window { Width = 300, Height = 300, Content = canvas };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            canvas.FitToContent();
            canvas.SetSelection(sensorSelected ? [sensor.Id] : [], []);
            await HeadlessUiPump.FlushQueueAsync();
            using var withReference = FramePixels.Render(canvas);
            canvas.ReferencePads = null;
            await HeadlessUiPump.FlushQueueAsync();
            using var withoutReference = FramePixels.Render(canvas);
            var covered = 0;
            var uncovered = 0;
            var topLeft = canvas.WorldToScreen(new Point2(0, 20));
            var bottomRight = canvas.WorldToScreen(new Point2(20, 0));
            var split = canvas.WorldToScreen(new Point2(10, 0)).X;
            for (var y = (int)Math.Ceiling(topLeft.Y); y < bottomRight.Y; y++)
            {
                for (var x = (int)Math.Ceiling(topLeft.X); x < bottomRight.X; x++)
                {
                    if (withReference.GetPixel(x, y) == withoutReference.GetPixel(x, y)) continue;
                    if (x > split + 2) covered++;
                    else if (x < split - 2) uncovered++;
                }
            }
            Assert.Equal(0, covered);
            Assert.True(uncovered > 0, "The uncovered reference outline must remain dashed and visible.");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SelectedReferencePadIsFilledAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var reference = TestGeometryFactory.CreateCadPad(1, "reference", 0, 0, 20, 20);
        var canvas = new PadCanvas
        {
            ShowCad = true,
            ShowAxisLabels = false,
            CadPads = [],
            ReferencePads = new Dictionary<int, CadPad> { [reference.Id] = reference },
        };
        var window = new Window { Width = 300, Height = 300, Content = canvas };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            canvas.FitToContent();
            await HeadlessUiPump.FlushQueueAsync();
            var centre = canvas.WorldToScreen(new Point2(10, 10));
            using var idle = FramePixels.Render(canvas);
            canvas.SetSelection([reference.Id], []);
            await HeadlessUiPump.FlushQueueAsync();
            using var selected = FramePixels.Render(canvas);
            Assert.NotEqual(idle.GetPixel((int)centre.X, (int)centre.Y), selected.GetPixel((int)centre.X, (int)centre.Y));
        }
        finally
        {
            window.Close();
        }
    }
}
