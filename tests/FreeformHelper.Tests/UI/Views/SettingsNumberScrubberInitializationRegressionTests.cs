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

            await CommitAsync("3");
            Assert.Equal("3.13", input.Text);
            Assert.Equal(3.13m, draft.NotchThresholdPercent);
            Assert.Equal(4m, draft.NotchThresholdQ7);

            await CommitAsync("10");
            Assert.Equal("10.16", input.Text);
            Assert.Equal(10.16m, draft.NotchThresholdPercent);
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

    /// <summary>The editor, reload and undo agree on the same linked threshold.</summary>
    [AvaloniaFact]
    public async Task LinkedQ7MidpointKeepsItsDisplayedPercentageAfterReloadAndUndoAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var files = new LoadingModeTestScope();
        using var scope = new SettingsDraftTestScope(files.CreateViewModel());
        FreeformHelperViewModel owner = scope.Owner;
        SettingsWindowViewModel draft = owner.CreateSettingsWindowViewModel();
        var window = new SettingsWindow { DataContext = draft };
        try
        {
            window.Show();
            window.NavigateToSection(SettingsWindowSection.Step5NotchExport);
            await HeadlessUiPump.FlushQueueAsync();
            TextBox q7 = FindInput(window, "Min share v2.1 (Q7/128)");
            Assert.True(q7.Focus());
            q7.Text = "4";
            Assert.True(FindInput(window, "Null value").Focus());
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal("3.13", FindInput(window, "Min share v2.2 (%)").Text);
            Assert.Equal(4m, draft.NotchThresholdQ7);
            draft.SaveCommand.Execute(null);
        }
        finally
        {
            window.Close();
        }

        Assert.True(await owner.SaveProjectAsync());
        FreeformHelperViewModel loaded = files.CreateViewModel();
        await loaded.LoadProjectCommand.ExecuteAsync(null);
        await loaded.WaitForGridRebuildIdleAsync();
        Assert.Equal(4m, loaded.NotchThresholdQ7);
        Assert.Equal(3.13m, loaded.NotchThresholdPercent);

        loaded.NotchThresholdQ7 = 13m;
        loaded.UndoCommand.Execute(null);
        Assert.Equal(4m, loaded.NotchThresholdQ7);
        Assert.Equal(3.13m, loaded.NotchThresholdPercent);
    }

    /// <summary>Tabbing through a rounded percentage must leave the draft and Step 5 intact.</summary>
    [AvaloniaFact]
    public async Task LeavingLinkedPercentageUntouchedPreservesTheGeneratedTableAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var files = new NotchDataEditExportTestScope();
        using var scope = new SettingsDraftTestScope(await files.CreateAsync());
        FreeformHelperViewModel owner = scope.Owner;
        owner.NotchThresholdQ7 = 13m;
        await files.ExportAsync(owner);
        owner.HasUnsavedChanges = false;
        Assert.True(owner.GetWorkflowStateSnapshot().Step5.IsCurrent);
        SettingsWindowViewModel draft = owner.CreateSettingsWindowViewModel();
        var window = new SettingsWindow { DataContext = draft };
        try
        {
            window.Show();
            window.NavigateToSection(SettingsWindowSection.Step5NotchExport);
            await HeadlessUiPump.FlushQueueAsync();
            TextBox input = FindInput(window, "Min share v2.2 (%)");
            Assert.Equal("10.16", input.Text);
            Assert.True(input.Focus());
            Assert.True(FindInput(window, "Null value").Focus());
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal(10.16m, draft.NotchThresholdPercent);
            Assert.Equal(13m, draft.NotchThresholdQ7);
            Assert.False(draft.IsEdited(nameof(draft.NotchThresholdPercent)));
            draft.SaveCommand.Execute(null);

            Assert.False(owner.HasUnsavedChanges);
            Assert.True(owner.GetWorkflowStateSnapshot().Step5.IsCurrent);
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
