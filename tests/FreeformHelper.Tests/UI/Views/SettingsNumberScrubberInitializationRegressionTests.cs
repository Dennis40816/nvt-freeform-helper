// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SettingsNumberScrubberInitializationRegressionTests
{
    [AvaloniaFact]
    public async Task NonDefaultDraftTextIsShownEditedAndShownAgainOnReopen()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var draft = new FreeformHelperViewModel().CreateSettingsWindowViewModel();
        draft.ActiveAreaPixels.PixelsX = 1700m;
        var first = new SettingsWindow { DataContext = draft };
        try
        {
            first.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var input = FindPixelsInput(first);
            Assert.True(input.IsEffectivelyVisible);
            Assert.Equal("1700", input.Text);
            Assert.True(input.Focus());
            // The box writes through while typing; no commit key is needed.
            input.Text = "2300";
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal(2300m, draft.ActiveAreaPixels.PixelsX);
        }
        finally
        {
            first.Close();
        }

        var reopened = new SettingsWindow { DataContext = draft };
        try
        {
            reopened.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var input = FindPixelsInput(reopened);
            Assert.True(input.IsEffectivelyVisible);
            Assert.Equal("2300", input.Text);
        }
        finally
        {
            reopened.Close();
        }
    }

    private static TextBox FindPixelsInput(SettingsWindow window)
    {
        var label = Assert.Single(window.GetVisualDescendants().OfType<Nvt.Core.Avalonia.Primitives.InfoLabel>(),
            static label => label.Text == "AA pixels X");
        var field = Assert.IsAssignableFrom<Panel>(label.Parent);
        var scrubber = Assert.Single(field.GetVisualDescendants().OfType<NumberScrubber>());
        return Assert.IsType<TextBox>(scrubber.FindControl<TextBox>("InputBox"));
    }
}
