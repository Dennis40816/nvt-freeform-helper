// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Fixes the order of hooks, notifications and the write in the record-backed grid build setters.</summary>
[Collection("HeadlessUiSerial")]
public sealed class GridBuildSetterOrderCharacterizationTests
{
    // The undo hook raises CanUndo. The other names are raised by the setters or their change handlers.
    private static readonly string[] _followingNotifications =
    [
        "CanUndo", "SelectedScanOrderOption", "SelectedGridAlignmentOption", "SelectedRegularSourceModeOption",
        "UseLocalSizing", "IsWidthRowLocal", "IsHeightColumnLocal",
    ];

    // On the UI thread a grid rebuild cannot resume between Undo and the status check.
    [AvaloniaTheory]
    [InlineData("CoordinatePreferredAaOutlineLayerName", "?value= !value=OTHER", null, null)]
    [InlineData("MaxAreaBuckets", "!CanUndo ?value=32 !value=33",
        "Undo: Max area buckets", "?value=33 !value=32 !CanUndo")]
    [InlineData("AreaBucketTolerance", "!CanUndo ?value=0.001 !value=1.001",
        "Undo: Area bucket tolerance", "?value=1.001 !value=0.001 !CanUndo")]
    [InlineData("IsHeightColumnLocal", "?value=True ?UseLocalSizing !UseLocalSizing !value=False", null, null)]
    [InlineData("IsWidthRowLocal", "?value=True ?UseLocalSizing !UseLocalSizing !value=False", null, null)]
    [InlineData("UseLocalSizing", "?value=True ?IsWidthRowLocal !IsWidthRowLocal ?IsHeightColumnLocal !IsHeightColumnLocal !value=False", null, null)]
    [InlineData("RegularSourceMode", "?value=GeneratedGrid !SelectedRegularSourceModeOption !value=FromDxfLayer", null, null)]
    [InlineData("GridAlignmentMode", "!CanUndo ?value=FromCadBounds !SelectedGridAlignmentOption !value=FromPanelAa",
        "Undo: Alignment mode", "?value=FromPanelAa !SelectedGridAlignmentOption !value=FromCadBounds !CanUndo")]
    [InlineData("SelectedScanOrder", "!CanUndo ?value=LeftToRight_TopToBottom !SelectedScanOrderOption !value=RightToLeft_TopToBottom",
        "Undo: Scan order", "?value=RightToLeft_TopToBottom !SelectedScanOrderOption !value=LeftToRight_TopToBottom !CanUndo")]
    [InlineData("CoordinatePixelWidth", "?value=32 !value=33", null, null)]
    [InlineData("CoordinatePixelHeight", "?value=20 !value=21", null, null)]
    public void ChangingAValueKeepsItsHookAndNotificationOrder(
        string name, string expected, string? expectedStatus, string? expectedUndo)
    {
        var viewModel = new FreeformHelperViewModel();
        var property = typeof(FreeformHelperViewModel).GetProperty(name)!;
        var oldValue = property.GetValue(viewModel)!;
        var newValue = OtherThan(oldValue);
        var trace = PropertyNotificationTrace.Record(viewModel, name, () => property.GetValue(viewModel), _followingNotifications);

        property.SetValue(viewModel, oldValue);
        Assert.Empty(trace);
        property.SetValue(viewModel, newValue);

        Assert.Equal(expected, string.Join(' ', trace));
        Assert.Equal(expectedUndo is not null, viewModel.CanUndo);
        if (expectedUndo is null)
        {
            return;
        }

        trace.Clear();
        viewModel.Undo();

        Assert.Equal(expectedUndo, string.Join(' ', trace));
        Assert.Equal(expectedStatus, viewModel.StatusText);
        Assert.Equal(oldValue, property.GetValue(viewModel));
    }

    private static object OtherThan(object value) => value switch
    {
        bool flag => !flag,
        decimal number => number + 1m,
        string text => text + "OTHER",
        Enum choice => Enum.GetValues(choice.GetType()).Cast<object>().First(other => !other.Equals(choice)),
        _ => throw new InvalidOperationException($"No other value for {value.GetType().Name}."),
    };
}
