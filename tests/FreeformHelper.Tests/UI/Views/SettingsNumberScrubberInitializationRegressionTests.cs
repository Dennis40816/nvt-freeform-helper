// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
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
            NumberScrubber scrubber = input.FindAncestorOfType<NumberScrubber>()!;
            Assert.Equal(NotchSettings.ThresholdPercentStep, scrubber.SmallChange);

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
            Assert.Equal(3.13m, decimal.Parse(input.Text!, System.Globalization.CultureInfo.InvariantCulture));
            Assert.Equal(3.12m, draft.NotchThresholdPercent);
            Assert.Equal(4m, draft.NotchThresholdQ7);

            await CommitAsync("10");
            Assert.Equal("10.16", input.Text);
            Assert.Equal(10.16m, draft.NotchThresholdPercent);
            Assert.Equal(13m, draft.NotchThresholdQ7);

            draft.LinkNotchThresholds = false;
            Assert.Equal(0.1m, scrubber.SmallChange);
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
        ProjectFile saved = JsonProjectStore.Load(files.PathFor("project.json"));
        Assert.True(saved.Settings.Notch.LinkVersionThresholds);
        Assert.Equal(4, saved.Settings.Notch.ThresholdQ7);
        Assert.Equal(3.12, saved.Settings.Notch.ThresholdPercentV22);
        Assert.True(saved.UiSnapshot.Notch.LinkThresholds);
        Assert.Equal(4, saved.UiSnapshot.Notch.ThresholdQ7);
        Assert.Equal(3.12, saved.UiSnapshot.Notch.ThresholdPercentV22);
        FreeformHelperViewModel loaded = files.CreateViewModel();
        await loaded.LoadProjectCommand.ExecuteAsync(null);
        await loaded.WaitForGridRebuildIdleAsync();
        Assert.Equal(4m, loaded.NotchThresholdQ7);
        await AssertLinkedEditorAsync(loaded);

        loaded.NotchThresholdQ7 = 13m;
        loaded.UndoCommand.Execute(null);
        Assert.Equal(4m, loaded.NotchThresholdQ7);
        await AssertLinkedEditorAsync(loaded);
    }

    /// <summary>Turning the link off after Save shows the same share that the linked export used.</summary>
    [AvaloniaFact]
    public void UnlinkingRightAfterSaveKeepsTheQ7ShareInsteadOfTheTypedOne()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var files = new LoadingModeTestScope();
        using var scope = new SettingsDraftTestScope(files.CreateViewModel());
        SettingsWindowViewModel draft = scope.Owner.CreateSettingsWindowViewModel();
        Assert.True(draft.LinkNotchThresholds);

        draft.MinShare.Percent = 10m;
        Assert.Equal(13m, draft.NotchThresholdQ7);
        Assert.Equal(10.16m, draft.MinShare.Percent);
        draft.SaveCommand.Execute(null);
        draft.LinkNotchThresholds = false;

        Assert.Equal(10.16m, draft.MinShare.Percent);
    }

    private static async Task AssertLinkedEditorAsync(FreeformHelperViewModel owner)
    {
        Assert.Equal(3.12m, owner.NotchThresholdPercent);
        var window = new SettingsWindow { DataContext = owner.CreateSettingsWindowViewModel() };
        try
        {
            window.Show();
            window.NavigateToSection(SettingsWindowSection.Step5NotchExport);
            await HeadlessUiPump.FlushQueueAsync();
            TextBox input = FindInput(window, "Min share v2.2 (%)");
            Assert.Equal(3.13m, decimal.Parse(input.Text!, System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The earlier project format saved Q7 68 as 53.12 percent.</summary>
    [AvaloniaFact]
    public async Task UnlinkingAnEarlierProjectStillExportsTheSeventeenToFifteenSplitAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var files = new LoadingModeTestScope();
        string path = files.PathFor("project.json");
        var project = new ProjectFile();
        project.Settings.Notch.EnabledVersions = [NotchAlgorithmVersion.V22];
        project.Settings.Notch.ThresholdQ7 = project.UiSnapshot.Notch.ThresholdQ7 = 68;
        project.Settings.Notch.ThresholdPercentV22 = project.UiSnapshot.Notch.ThresholdPercentV22 = 53.12;
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);
        FreeformHelperViewModel owner = files.CreateViewModel();
        Assert.True((await owner.LoadProjectFromPathAsync(path)).IsLoaded);
        await owner.WaitForGridRebuildIdleAsync();
        SettingsWindowViewModel draft = owner.CreateSettingsWindowViewModel();
        Assert.True(draft.LinkNotchThresholds);
        draft.LinkNotchThresholds = false;
        draft.SaveCommand.Execute(null);
        Assert.True(await owner.SaveProjectAsync());
        ProjectFile saved = JsonProjectStore.Load(path);
        Assert.False(saved.Settings.Notch.LinkVersionThresholds);
        Assert.Equal(53.12, saved.Settings.Notch.ThresholdPercentV22);

        RegularGrid grid = TestGeometryFactory.CreateLinearRegularGrid([0, 1], cellWidth: 17, cellHeight: 10);
        CadPad cad = TestGeometryFactory.CreateCadPad(7, "PAD", 0, 0, 32, 10);
        foreach (RegularPad pad in grid.Pads)
        {
            pad.MatchedCadPadId = cad.Id;
            pad.MatchScore = 1;
            pad.Freeform = FreeformType.XWay;
        }

        NotchTable table = new NotchTableGenerator().Generate(new CadPadSet([cad]), grid, saved.Settings);
        NotchTableRow row = Assert.Single(table.Rows);
        Assert.Equal(NotchAlgorithmVersion.V22, row.Version);
        Assert.Equal(cad.Id, row.CadPadId);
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
