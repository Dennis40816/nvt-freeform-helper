// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Fixes the order of hooks, notifications and the write in the record-backed grid and matching setters.</summary>
[Collection("HeadlessUiSerial")]
public sealed class MatchingSetterOrderCharacterizationTests
{
    // The undo hook raises CanUndo. The pitch names are raised by the setters after the write.
    private static readonly string[] _hookNotifications =
    [
        "CanUndo", "PitchSizeX", "PitchSizeXSummary", "PitchSizeY", "PitchSizeYSummary",
    ];

    // The channel counts show a second pass: with nothing loaded, the old value comes back within the same set,
    // so their undo step has nothing to write and only CanUndo is raised.
    [Theory]
    [InlineData("XChannels", "!CanUndo ?value=32 !PitchSizeX@33 !PitchSizeXSummary@33 !value=33 ?value=33 !PitchSizeX@32 !PitchSizeXSummary@32 !value=32",
        "Undo: X channels", "!CanUndo")]
    [InlineData("YChannels", "!CanUndo ?value=20 !PitchSizeY@21 !PitchSizeYSummary@21 !value=21 ?value=21 !PitchSizeY@20 !PitchSizeYSummary@20 !value=20",
        "Undo: Y channels", "!CanUndo")]
    [InlineData("CascadeNum", "!CanUndo ?value=1 !value=2 !PitchSizeX@2 !PitchSizeXSummary@2",
        "Undo: Cascade count", "?value=2 !value=1 !PitchSizeX@1 !PitchSizeXSummary@1 !CanUndo")]
    [InlineData("GridPaddingPercent", "!CanUndo ?value=0 !value=1",
        "Undo: Grid padding", "?value=1 !value=0 !CanUndo")]
    [InlineData("ActiveAreaWidth", "!CanUndo ?value=310 !PitchSizeX@311 !PitchSizeXSummary@311 !value=311",
        "Undo: AA width", "?value=311 !PitchSizeX@310 !PitchSizeXSummary@310 !value=310 !CanUndo")]
    [InlineData("ActiveAreaHeight", "!CanUndo ?value=174 !PitchSizeY@175 !PitchSizeYSummary@175 !value=175",
        "Undo: AA height", "?value=175 !PitchSizeY@174 !PitchSizeYSummary@174 !value=174 !CanUndo")]
    [InlineData("PanelBiasX", "?value=0 !value=1", null, null)]
    [InlineData("PanelBiasY", "?value=0 !value=1", null, null)]
    [InlineData("MatchThreshold", "!CanUndo ?value=0.35 !value=1.35",
        "Undo: Match threshold", "?value=1.35 !value=0.35 !CanUndo")]
    [InlineData("FreeformAxisThreshold", "!CanUndo ?value=0.1 !value=1.1",
        "Undo: Freeform TH", "?value=1.1 !value=0.1 !CanUndo")]
    [InlineData("EnableAutoDetectXy", "!CanUndo ?value=False !value=True",
        "Undo: Auto XY detect", "?value=True !value=False !CanUndo")]
    [InlineData("EnableFreeformEdgeSpecialization", "!CanUndo ?value=False !value=True",
        "Undo: Edge freeform", "?value=True !value=False !CanUndo")]
    public void ChangingAValueKeepsItsHookAndNotificationOrder(
        string name, string expected, string? expectedStatus, string? expectedUndo)
    {
        var viewModel = new FreeformHelperViewModel();
        var property = typeof(FreeformHelperViewModel).GetProperty(name)!;
        var oldValue = property.GetValue(viewModel)!;
        object newValue = oldValue is bool flag ? !flag : (decimal)oldValue + 1m;
        var trace = new List<string>();
        // "?" is PropertyChanging and "!" is PropertyChanged. The value shows whether the write already happened.
        void Record(string mark, string? changed)
        {
            if (changed == name)
            {
                trace.Add($"{mark}value={property.GetValue(viewModel)}");
            }
            else if (_hookNotifications.Contains(changed))
            {
                // The pitch notices also record the value, so a notice raised before the write shows.
                var written = changed!.StartsWith("PitchSize", StringComparison.Ordinal) ? $"@{property.GetValue(viewModel)}" : "";
                trace.Add($"{mark}{changed}{written}");
            }
        }

        viewModel.PropertyChanging += (_, args) => Record("?", args.PropertyName);
        viewModel.PropertyChanged += (_, args) => Record("!", args.PropertyName);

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
}
