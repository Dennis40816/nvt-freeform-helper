using Avalonia.Media;
using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Controls;

internal static class SimulationColorScaleResolver
{
    private const double PositiveGreenBand = 0.18d;
    private const double PositiveWarmPivot = 0.58d;
    private const double NegativeGreenBand = 0.32d;

    public static SimulationScaleRange ComputeScaleRange<TItem>(
        IReadOnlyList<TItem>? items,
        Func<TItem, double> displayValueOf,
        Func<TItem, double> deltaValueOf)
    {
        if (items is not { Count: > 0 })
        {
            return default;
        }

        return new SimulationScaleRange(
            items.Min(displayValueOf),
            items.Max(displayValueOf),
            items.Max(item => Math.Abs(deltaValueOf(item))));
    }

    public static Color ResolvePositiveColor(
        double value,
        double max,
        Color zeroColor,
        Color midColor,
        Color warmColor,
        Color highColor)
    {
        if (max <= 1e-9 || value <= 1e-9)
        {
            return zeroColor;
        }

        var normalized = Math.Clamp(value / max, 0d, 1d);
        if (normalized <= PositiveGreenBand)
        {
            return zeroColor;
        }

        var activeRange = (normalized - PositiveGreenBand) / (1d - PositiveGreenBand);
        var remapped = Math.Pow(activeRange, 0.72d);
        if (remapped <= 0.42d)
        {
            return Lerp(zeroColor, midColor, remapped / 0.42d);
        }

        if (remapped <= PositiveWarmPivot)
        {
            return Lerp(midColor, warmColor, (remapped - 0.42d) / (PositiveWarmPivot - 0.42d));
        }

        return Lerp(warmColor, highColor, (remapped - PositiveWarmPivot) / (1d - PositiveWarmPivot));
    }

    public static Color ResolveNegativeColor(
        double value,
        double maxAbs,
        Color lowColor,
        Color zeroColor)
    {
        if (maxAbs <= 1e-9 || value >= -1e-9)
        {
            return zeroColor;
        }

        var normalized = Math.Clamp(Math.Abs(value) / maxAbs, 0d, 1d);
        if (normalized <= NegativeGreenBand)
        {
            return zeroColor;
        }

        var activeRange = (normalized - NegativeGreenBand) / (1d - NegativeGreenBand);
        var remapped = Math.Pow(activeRange, 1.35d);
        return Lerp(zeroColor, lowColor, remapped);
    }

    public static Color ResolveSignedColor(
        double value,
        double maxAbs,
        Color lowColor,
        Color zeroColor,
        Color midColor,
        Color warmColor,
        Color highColor)
    {
        if (maxAbs <= 1e-9 || Math.Abs(value) <= 1e-9)
        {
            return zeroColor;
        }

        var normalized = Math.Clamp(Math.Abs(value) / maxAbs, 0d, 1d);
        var remapped = Math.Pow(normalized, 0.55d);

        if (value < 0d)
        {
            return Lerp(zeroColor, lowColor, remapped);
        }

        if (remapped <= 0.42d)
        {
            return Lerp(zeroColor, midColor, remapped / 0.42d);
        }

        if (remapped <= 0.76d)
        {
            return Lerp(midColor, warmColor, (remapped - 0.42d) / 0.34d);
        }

        return Lerp(warmColor, highColor, (remapped - 0.76d) / 0.24d);
    }

    private static Color Lerp(Color from, Color to, double t)
    {
        var amount = Math.Clamp(t, 0d, 1d);
        return Color.FromArgb(
            (byte)Math.Round(from.A + ((to.A - from.A) * amount)),
            (byte)Math.Round(from.R + ((to.R - from.R) * amount)),
            (byte)Math.Round(from.G + ((to.G - from.G) * amount)),
            (byte)Math.Round(from.B + ((to.B - from.B) * amount)));
    }

}
