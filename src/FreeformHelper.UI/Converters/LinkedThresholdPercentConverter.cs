// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.Converters;

/// <summary>Edits the linked Q7 gate in percent without writing display rounding to the project.</summary>
public sealed class LinkedThresholdPercentConverter : IValueConverter
{
    /// <inheritdoc/>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is decimal q7
            ? Math.Round(q7 * NotchSettings.ThresholdPercentStep, 2, MidpointRounding.AwayFromZero)
            : BindingOperations.DoNothing;
    }

    /// <inheritdoc/>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is decimal percent ? (decimal)NotchSettings.ThresholdQ7FromPercent(percent) : BindingOperations.DoNothing;
    }
}
