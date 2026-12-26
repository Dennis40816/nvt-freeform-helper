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
            TextBox input = FindInput(first, "AA pixels X");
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
            TextBox input = FindInput(reopened, "AA pixels X");
            Assert.True(input.IsEffectivelyVisible);
            Assert.Equal("2300", input.Text);
        }
        finally
        {
            reopened.Close();
        }
    }

    [AvaloniaFact]
    public async Task LinkedMinShareCommitsTheQ7PercentageEvenWhenQ7StaysZeroAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        SettingsWindowViewModel draft = new FreeformHelperViewModel().CreateSettingsWindowViewModel();
        draft.EnableV21 = false;
        draft.NotchThresholdQ7 = 0m;
        var window = new SettingsWindow { DataContext = draft };
        try
        {
            window.Show();
            window.NavigateToSection(SettingsWindowSection.Step5NotchExport);
            await HeadlessUiPump.FlushQueueAsync();
            TextBox input = FindInput(window, "Min share v2.2 (%)");
            TextBox next = FindInput(window, "Null value");

            async Task CommitAsync(string text)
            {
                Assert.True(input.Focus());
                input.Text = text;
                Assert.True(next.Focus());
                await HeadlessUiPump.FlushQueueAsync();
            }

            await CommitAsync("0.1");
            Assert.Equal("0", input.Text);
            Assert.Equal(0m, draft.NotchThresholdPercent);
            Assert.Equal(0m, draft.NotchThresholdQ7);

            await CommitAsync("10");
            Assert.Equal("10.16", input.Text);
            Assert.Equal(13m, draft.NotchThresholdQ7);

            draft.LinkNotchThresholds = false;
            await CommitAsync("0.1");
            Assert.Equal("0.1", input.Text);
            Assert.Equal(0.1m, draft.NotchThresholdPercent);
            Assert.Equal(13m, draft.NotchThresholdQ7);
        }
        finally
        {
            window.Close();
        }
    }

    private static TextBox FindInput(SettingsWindow window, string labelText)
    {
        var label = Assert.Single(window.GetVisualDescendants().OfType<Nvt.Core.Avalonia.Primitives.InfoLabel>(),
            label => label.Text == labelText);
        var field = Assert.IsAssignableFrom<Panel>(label.Parent);
        var scrubber = Assert.Single(field.GetVisualDescendants().OfType<NumberScrubber>());
        return Assert.IsType<TextBox>(scrubber.FindControl<TextBox>("InputBox"));
    }
}
