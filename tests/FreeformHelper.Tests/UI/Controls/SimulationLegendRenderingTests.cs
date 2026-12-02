// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using SkiaSharp;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SimulationLegendRenderingTests
{
    [AvaloniaTheory]
    [InlineData(false, 45, -10d)]
    [InlineData(false, 90, 0d)]
    [InlineData(false, 135, 40d)]
    [InlineData(true, 45, -10d)]
    [InlineData(true, 90, 0d)]
    [InlineData(true, 135, 40d)]
    public void SignedBandPixelsFollowCanvasIncludingAlpha(bool dark, int x, double value)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var band = new SimulationColorLegend { Width = 180, Height = 12, Range = new(-20, 80, 80), IsBeforeAfterView = true };
        var cells = new NotchApplySimulationAaDisplayCell[]
        {
            new(0, 0, 0, 0, 0, 0, 0, 0, -20, -20, -20, true, string.Empty),
            new(1, 0, 1, 0, 1, 0, 1, 0, 80, 80, 80, true, string.Empty),
            new(2, 0, 2, 0, 2, 0, 2, 0, value, value, value, true, string.Empty),
        };
        var canvas = new PadCanvas { ShowSimulationRegularOverlay = true, SimulationRegularOverlayItems = cells };
        var window = new Window
        {
            Width = 180,
            Height = 24,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new StackPanel { Children = { band, canvas } },
        };
        try
        {
            window.Show();
            HeadlessUiPump.Drain(window);
            Assert.True(band.IsEffectivelyVisible);
            var pad = TestGeometryFactory.CreateLinearRegularGrid([0, 1, 2]).Pads[2];
            var expected = Assert.IsAssignableFrom<ISolidColorBrush>(PadCanvasPrivateAccess.TryBuildSimulationRegularFillBrush(canvas, pad)).Color;
            var actual = PixelAt(band, x);

            Assert.InRange(Math.Abs(actual.Alpha - expected.A), 0, 1);
            Assert.InRange(Math.Abs(actual.Red - expected.R), 0, 2);
            Assert.InRange(Math.Abs(actual.Green - expected.G), 0, 2);
            Assert.InRange(Math.Abs(actual.Blue - expected.B), 0, 2);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DevPagePreviewsTheBandUsingExistingGeometryTokens(bool dark)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var view = new DevView { DataContext = new DevViewModel() };
        var window = new Window
        {
            Width = 1000,
            Height = 800,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = view,
        };
        try
        {
            window.Show();
            HeadlessUiPump.Drain(window);
            var band = Assert.Single(view.GetVisualDescendants().OfType<SimulationColorLegend>());
            Assert.True(band.IsEffectivelyVisible);
            Assert.Equal(180d, band.Bounds.Width);
            Assert.Equal(12d, band.Bounds.Height);
            Assert.True(PixelAt(band, 90).Alpha > 0);
        }
        finally
        {
            window.Close();
        }
    }

    private static SKColor PixelAt(SimulationColorLegend band, int x)
    {
        band.Transitions = null;
        band.InvalidateVisual();
        using var bitmap = new RenderTargetBitmap(new PixelSize(180, 12));
        bitmap.Render(band);
        using var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        using var pixels = SKBitmap.Decode(stream);
        return pixels.GetPixel(x, 6);
    }
}
