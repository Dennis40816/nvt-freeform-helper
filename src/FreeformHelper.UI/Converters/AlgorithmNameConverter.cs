// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;
using Avalonia.Data.Converters;

namespace FreeformHelper.UI.Converters;

/// <summary>Maps exact format labels and the preview message pinned by Runtime Query.</summary>
public sealed class AlgorithmNameConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string text)
        {
            return value ?? string.Empty;
        }

        return parameter is "Format"
            ? text switch
            {
                "v2.1" => "V2.1 (per target)",
                "v2.2" => "V2.2 (per source)",
                "C v2.1 (.c)" => "C V2.1 (per target) (.c)",
                "C v2.2 (.c)" => "C V2.2 (per source) (.c)",
                _ => text,
            }
            : text switch
            {
                "Notch 2.2 preview: selected CAD has no effective To Full result." =>
                    "Notch 2.2 preview: selected CAD has no effective Expand to empty result.",
                _ => text,
            };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Avalonia.Data.BindingOperations.DoNothing;
}
