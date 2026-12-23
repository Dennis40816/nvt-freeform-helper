// Copyright (c) 2026 Dennis Liu. All rights reserved.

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

    [Theory]
    [InlineData("CoordinatePreferredAaOutlineLayerName", "?value= !value=OTHER")]
    [InlineData("MaxAreaBuckets", "!CanUndo ?value=32 !value=33")]
    [InlineData("AreaBucketTolerance", "!CanUndo ?value=0.001 !value=1.001")]
    [InlineData("IsHeightColumnLocal", "?value=True ?UseLocalSizing !UseLocalSizing !value=False")]
    [InlineData("IsWidthRowLocal", "?value=True ?UseLocalSizing !UseLocalSizing !value=False")]
    [InlineData("UseLocalSizing", "?value=True ?IsWidthRowLocal !IsWidthRowLocal ?IsHeightColumnLocal !IsHeightColumnLocal !value=False")]
    [InlineData("RegularSourceMode", "?value=GeneratedGrid !SelectedRegularSourceModeOption !value=FromDxfLayer")]
    [InlineData("GridAlignmentMode", "!CanUndo ?value=FromCadBounds !SelectedGridAlignmentOption !value=FromPanelAa")]
    [InlineData("SelectedScanOrder", "!CanUndo ?value=LeftToRight_TopToBottom !SelectedScanOrderOption !value=RightToLeft_TopToBottom")]
    [InlineData("CoordinatePixelWidth", "?value=32 !value=33")]
    [InlineData("CoordinatePixelHeight", "?value=20 !value=21")]
    public void ChangingAValueKeepsItsHookAndNotificationOrder(string name, string expected)
    {
        var viewModel = new FreeformHelperViewModel();
        var property = typeof(FreeformHelperViewModel).GetProperty(name)!;
        var oldValue = property.GetValue(viewModel)!;
        var newValue = OtherThan(oldValue);
        var trace = new List<string>();
        // "?" is PropertyChanging and "!" is PropertyChanged. The value shows whether the write already happened.
        void Record(string mark, string? changed)
        {
            if (changed == name)
            {
                trace.Add($"{mark}value={property.GetValue(viewModel)}");
            }
            else if (_followingNotifications.Contains(changed))
            {
                trace.Add($"{mark}{changed}");
            }
        }

        viewModel.PropertyChanging += (_, args) => Record("?", args.PropertyName);
        viewModel.PropertyChanged += (_, args) => Record("!", args.PropertyName);

        property.SetValue(viewModel, oldValue);
        Assert.Empty(trace);
        property.SetValue(viewModel, newValue);

        Assert.Equal(expected, string.Join(' ', trace));
        if (viewModel.CanUndo)
        {
            viewModel.Undo();
            Assert.Equal(oldValue, property.GetValue(viewModel));
        }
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
