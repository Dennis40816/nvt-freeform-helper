using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FreeformHelper.UI.Controls;
using Nvt.Core.Avalonia.Theme;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SimulationBrushPolicyTests
{
    [AvaloniaTheory]
    [InlineData(0d, 91)]
    [InlineData(10d, 224)]
    public void FillOpacity_UsesResolvedThemeTokens(double value, byte expectedAlpha)
    {
        var owner = new PadCanvas();
        Assert.Equal(0.24d, UiResourceResolver.GetDouble(owner, "NotchApplySimulationAaMinOpacity", -1d));
        Assert.Equal(0.88d, UiResourceResolver.GetDouble(owner, "NotchApplySimulationAaMaxOpacity", -1d));

        var brush = BuildFill((key, fallback) => UiResourceResolver.GetDouble(owner, key, fallback), value);

        Assert.Equal(expectedAlpha, brush.Color.A);
    }

    [AvaloniaFact]
    public void FillOpacity_WhenMaximumResourceIsMissing_UsesFallback()
    {
        var resources = new Dictionary<string, double>
        {
            ["NotchApplySimulationAaMinOpacity"] = 0.24d,
        };

        var brush = BuildFill((key, fallback) => resources.GetValueOrDefault(key, fallback), 10d);

        Assert.Equal((byte)Math.Round(0.9d * 255d), brush.Color.A);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SameArgb_ReusesBrush(bool notchPreview)
    {
        var owner = CreateCanvas(notchPreview);
        var color = Color.FromArgb(128, 20, 40, 60);

        var first = BrushOf(owner, color);
        var second = BrushOf(owner, Color.FromArgb(128, 20, 40, 60));

        Assert.Equal(color, first.Color);
        Assert.Same(first, second);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DifferentAlpha_KeepsSeparateBrushEntries(bool notchPreview)
    {
        var owner = CreateCanvas(notchPreview);
        var translucent = Color.FromArgb(128, 20, 40, 60);
        var opaque = Color.FromArgb(255, 20, 40, 60);

        var first = BrushOf(owner, translucent);
        var second = BrushOf(owner, opaque);

        Assert.NotSame(first, second);
        Assert.Equal(translucent, first.Color);
        Assert.Equal(opaque, second.Color);
        Assert.Same(first, BrushOf(owner, translucent));
        Assert.Same(second, BrushOf(owner, opaque));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DifferentRgb_KeepsSeparateBrushEntries(bool notchPreview)
    {
        var owner = CreateCanvas(notchPreview);
        var color = Color.FromArgb(128, 20, 40, 60);
        Color[] neighbors = [Color.FromArgb(128, 21, 40, 60), Color.FromArgb(128, 20, 41, 60), Color.FromArgb(128, 20, 40, 61)];

        var first = BrushOf(owner, color);

        foreach (var neighbor in neighbors)
        {
            var other = BrushOf(owner, neighbor);
            Assert.NotSame(first, other);
            Assert.Equal(neighbor, other.Color);
        }

        Assert.Same(first, BrushOf(owner, color));
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void CanvasInstances_KeepSeparateBrushCaches(bool firstIsNotchPreview, bool secondIsNotchPreview)
    {
        var firstOwner = CreateCanvas(firstIsNotchPreview);
        var secondOwner = CreateCanvas(secondIsNotchPreview);
        var color = Color.FromArgb(128, 20, 40, 60);

        var first = BrushOf(firstOwner, color);
        var second = BrushOf(secondOwner, color);

        Assert.NotSame(first, second);
        Assert.Equal(first.Color, second.Color);
        Assert.Same(first, BrushOf(firstOwner, color));
        Assert.Same(second, BrushOf(secondOwner, color));
    }

    private static ISolidColorBrush BuildFill(Func<string, double, double> getResourceDouble, double value)
    {
        var builder = new SimulationRegularFillBrushBuilder(new SimulationRegularFillBrushBuilder.Services(
            static (_, fallback) => fallback,
            getResourceDouble,
            static color => new SolidColorBrush(color)));
        var scale = new SimulationRegularFillBrushBuilder.Scale(
            IsChangedOnlyView: false,
            IsBeforeAfterView: false,
            IsAutoColorMode: true,
            IsThresholdColorMode: false,
            ThresholdValue: 5d,
            MinValue: 0d,
            MaxValue: 10d,
            MaxAbsDelta: 10d,
            AutoNegativeClampAbs: 0d,
            AutoPositiveClamp: 10d);

        return Assert.IsAssignableFrom<ISolidColorBrush>(builder.Build(value, isChanged: true, scale));
    }

    private static Control CreateCanvas(bool notchPreview) => notchPreview ? new NotchPreviewCanvas() : new PadCanvas();

    private static ISolidColorBrush BrushOf(Control owner, Color color) => owner switch
    {
        PadCanvas canvas => GetBrush(canvas, color),
        NotchPreviewCanvas canvas => GetBrush(canvas, color),
        _ => throw new ArgumentException("Expected a pad or notch preview canvas.", nameof(owner)),
    };

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetBrush")]
    private static extern ISolidColorBrush GetBrush(PadCanvas owner, Color color);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetBrush")]
    private static extern ISolidColorBrush GetBrush(NotchPreviewCanvas owner, Color color);
}
