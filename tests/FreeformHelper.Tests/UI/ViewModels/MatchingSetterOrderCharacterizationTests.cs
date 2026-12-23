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

    // The channel counts show a second pass: with nothing loaded, the old value comes back within the same set.
    [Theory]
    [InlineData("XChannels", "!CanUndo ?value=32 !PitchSizeX !PitchSizeXSummary !value=33 ?value=33 !PitchSizeX !PitchSizeXSummary !value=32")]
    [InlineData("YChannels", "!CanUndo ?value=20 !PitchSizeY !PitchSizeYSummary !value=21 ?value=21 !PitchSizeY !PitchSizeYSummary !value=20")]
    [InlineData("CascadeNum", "!CanUndo ?value=1 !value=2 !PitchSizeX !PitchSizeXSummary")]
    [InlineData("GridPaddingPercent", "!CanUndo ?value=0 !value=1")]
    [InlineData("ActiveAreaWidth", "!CanUndo ?value=310 !PitchSizeX !PitchSizeXSummary !value=311")]
    [InlineData("ActiveAreaHeight", "!CanUndo ?value=174 !PitchSizeY !PitchSizeYSummary !value=175")]
    [InlineData("PanelBiasX", "?value=0 !value=1")]
    [InlineData("PanelBiasY", "?value=0 !value=1")]
    [InlineData("MatchThreshold", "!CanUndo ?value=0.35 !value=1.35")]
    [InlineData("FreeformAxisThreshold", "!CanUndo ?value=0.1 !value=1.1")]
    [InlineData("EnableAutoDetectXy", "!CanUndo ?value=False !value=True")]
    [InlineData("EnableFreeformEdgeSpecialization", "!CanUndo ?value=False !value=True")]
    public void ChangingAValueKeepsItsHookAndNotificationOrder(string name, string expected)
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
}
