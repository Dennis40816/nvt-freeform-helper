// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using FreeformHelper.Application.Services;
using FreeformHelper.UI.Services;
using Nvt.Core.Avalonia.Theme;

namespace FreeformHelper.UI.Controls;

/// <summary>Samples the canvas color function, with zero at the center of signed bands.</summary>
public sealed class SimulationColorLegend : Control
{
    public static readonly StyledProperty<SimulationScaleRange> RangeProperty =
        AvaloniaProperty.Register<SimulationColorLegend, SimulationScaleRange>(nameof(Range));
    public static readonly StyledProperty<bool> IsBeforeAfterViewProperty =
        AvaloniaProperty.Register<SimulationColorLegend, bool>(nameof(IsBeforeAfterView));
    public static readonly StyledProperty<bool> IsThresholdModeProperty =
        AvaloniaProperty.Register<SimulationColorLegend, bool>(nameof(IsThresholdMode));
    public static readonly StyledProperty<double> ThresholdProperty =
        AvaloniaProperty.Register<SimulationColorLegend, double>(nameof(Threshold));

    // UI thread only; the same ARGB cache policy as PadCanvas.
    private readonly Dictionary<uint, ISolidColorBrush> _brushCache = new();
    private readonly SimulationRegularFillBrushBuilder _builder;

    static SimulationColorLegend()
    {
        AffectsRender<SimulationColorLegend>(RangeProperty, IsBeforeAfterViewProperty, IsThresholdModeProperty, ThresholdProperty);
    }

    public SimulationColorLegend()
    {
        _builder = new(new(
            (key, fallback) => UiResourceResolver.GetColor(this, key, fallback),
            (key, fallback) => UiResourceResolver.GetDouble(this, key, fallback),
            color => ThemeBrushResolver.GetCachedBrush(_brushCache, color)));
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public SimulationScaleRange Range
    {
        get => GetValue(RangeProperty);
        set => SetValue(RangeProperty, value);
    }

    public bool IsBeforeAfterView
    {
        get => GetValue(IsBeforeAfterViewProperty);
        set => SetValue(IsBeforeAfterViewProperty, value);
    }

    public bool IsThresholdMode
    {
        get => GetValue(IsThresholdModeProperty);
        set => SetValue(IsThresholdModeProperty, value);
    }

    public double Threshold
    {
        get => GetValue(ThresholdProperty);
        set => SetValue(ThresholdProperty, value);
    }

    internal IBrush GetBrush(double value) => _builder.Build(value, isChanged: true, new(
        IsChangedOnlyView: false, IsBeforeAfterView, IsAutoColorMode: !IsThresholdMode,
        IsThresholdColorMode: IsThresholdMode, Threshold, Range));

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var (minimum, maximum) = Range.GetColorBounds(IsBeforeAfterView, IsThresholdMode, Threshold);
        var signed = Range.UsesSignedScale(IsBeforeAfterView);
        var samples = (int)Math.Ceiling(Bounds.Width);
        for (var index = 0; index < samples; index++)
        {
            var position = (double)index / samples;
            var value = signed
                ? position < 0.5d ? minimum * (1d - (2d * position)) : maximum * ((2d * position) - 1d)
                : maximum * position;
            context.DrawRectangle(GetBrush(value), null,
                new Rect(Bounds.Width * position, 0d, Bounds.Width / samples, Bounds.Height));
        }
    }
}
