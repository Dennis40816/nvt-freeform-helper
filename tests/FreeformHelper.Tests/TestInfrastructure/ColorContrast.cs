// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Media;

namespace FreeformHelper.Tests.TestInfrastructure;

internal static class ColorContrast
{
    public static double Ratio(Color first, Color second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    public static Color CompositeOver(Color color, double opacity, Color backdrop)
    {
        var foregroundAlpha = color.A / 255d * opacity;
        var backgroundAlpha = backdrop.A / 255d * (1d - foregroundAlpha);
        var alpha = foregroundAlpha + backgroundAlpha;
        if (alpha == 0d) return Colors.Transparent;
        static byte Channel(byte value, byte background, double sourceWeight, double backgroundWeight, double totalWeight) =>
            (byte)Math.Round((value * sourceWeight + background * backgroundWeight) / totalWeight, MidpointRounding.AwayFromZero);

        return Color.FromArgb((byte)Math.Round(alpha * 255d, MidpointRounding.AwayFromZero),
            Channel(color.R, backdrop.R, foregroundAlpha, backgroundAlpha, alpha),
            Channel(color.G, backdrop.G, foregroundAlpha, backgroundAlpha, alpha),
            Channel(color.B, backdrop.B, foregroundAlpha, backgroundAlpha, alpha));
    }

    private static double Luminance(Color color)
    {
        static double Channel(byte value)
        {
            var c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
    }
}
