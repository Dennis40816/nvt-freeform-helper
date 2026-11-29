using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class ActiveAreaPixelsSettingsTests
{
    [Fact]
    public void NewViewModel_HasNoPixelCounts()
    {
        var vm = new FreeformHelperViewModel();

        Assert.Equal(0m, vm.ActiveAreaPixelsX);
        Assert.Equal(0m, vm.ActiveAreaPixelsY);
    }

    [Fact]
    public void SetPixelCounts_MarksTheProjectUnsavedAndNormalizesTheValue()
    {
        var vm = new FreeformHelperViewModel();
        vm.HasUnsavedChanges = false;

        vm.ActiveAreaPixelsX = 6480.4m;
        vm.ActiveAreaPixelsY = 848m;

        Assert.Equal(6480m, vm.ActiveAreaPixelsX);
        Assert.Equal(848m, vm.ActiveAreaPixelsY);
        Assert.True(vm.HasUnsavedChanges);

        vm.ActiveAreaPixelsX = -5m;
        vm.ActiveAreaPixelsY = 500_000m;

        Assert.Equal(0m, vm.ActiveAreaPixelsX);
        Assert.Equal(100_000m, vm.ActiveAreaPixelsY);
    }

    [Fact]
    public async Task SetPixelCounts_DoesNotRebuildTheGridOrChangeTheAreaSize()
    {
        var vm = new FreeformHelperViewModel();
        await vm.WaitForGridRebuildIdleAsync();
        var width = vm.ActiveAreaWidth;
        var height = vm.ActiveAreaHeight;
        const string sentinel = "AA pixels test sentinel";
        vm.StatusText = sentinel;

        vm.ActiveAreaPixelsX = 6480m;
        vm.ActiveAreaPixelsY = 848m;
        await vm.WaitForGridRebuildIdleAsync();

        // A grid rebuild always writes its own status text, so an untouched sentinel proves there was none.
        Assert.Equal(sentinel, vm.StatusText);
        Assert.Equal(width, vm.ActiveAreaWidth);
        Assert.Equal(height, vm.ActiveAreaHeight);
    }

    [Fact]
    public void SetPixelCounts_ToZeroAfterValuesReadsBackAsNotSet()
    {
        var vm = new FreeformHelperViewModel();
        vm.ActiveAreaPixelsX = 6480m;
        vm.ActiveAreaPixelsY = 848m;

        vm.ActiveAreaPixelsX = 0m;
        vm.ActiveAreaPixelsY = 0m;

        Assert.Equal(0m, vm.ActiveAreaPixelsX);
        Assert.Equal(0m, vm.ActiveAreaPixelsY);
    }

    [Fact]
    public void SettingsWindowDraft_OpensCleanWithoutAStatusLine()
    {
        var vm = new FreeformHelperViewModel();

        var settings = vm.CreateSettingsWindowViewModel();

        Assert.Equal(0m, settings.ActiveAreaPixels.PixelsX);
        Assert.Equal(0m, settings.ActiveAreaPixels.PixelsY);
        Assert.False(settings.IsEdited(nameof(FreeformHelperViewModel.ActiveAreaPixelsX)));
        Assert.False(settings.IsEdited(nameof(FreeformHelperViewModel.ActiveAreaPixelsY)));
        Assert.False(settings.ActiveAreaPixels.HasStatus);
    }

    [Fact]
    public void SettingsWindowDraft_SavingUntouchedKeepsCountsOfAProjectLoadedAfterItOpened()
    {
        var vm = new FreeformHelperViewModel();
        var settings = vm.CreateSettingsWindowViewModel();

        // The settings window is not modal. Loading project B replaces the counts while it stays open.
        vm.ActiveAreaPixelsX = 6480m;
        vm.ActiveAreaPixelsY = 848m;
        settings.SaveCommand.Execute(null);

        Assert.Equal(6480m, vm.ActiveAreaPixelsX);
        Assert.Equal(848m, vm.ActiveAreaPixelsY);
    }

    [Fact]
    public void SettingsWindowDraft_SavingWritesOnlyTheEditedAxis()
    {
        var vm = new FreeformHelperViewModel();
        vm.ActiveAreaPixelsX = 6480m;
        vm.ActiveAreaPixelsY = 848m;
        var settings = vm.CreateSettingsWindowViewModel();

        vm.ActiveAreaPixelsX = 3240m;
        settings.ActiveAreaPixels.PixelsY = 424m;
        settings.SaveCommand.Execute(null);

        Assert.Equal(3240m, vm.ActiveAreaPixelsX);
        Assert.Equal(424m, vm.ActiveAreaPixelsY);
    }

    [Fact]
    public void Undo_RestoresThePreviousPixelCount()
    {
        var vm = new FreeformHelperViewModel();
        vm.ActiveAreaPixelsX = 6480m;
        vm.ActiveAreaPixelsX = 3000m;

        vm.Undo();

        Assert.Equal(6480m, vm.ActiveAreaPixelsX);
    }

    [Fact]
    public void SettingsWindowDraft_StartsFromTheViewModelAndAppliesOnlyOnSave()
    {
        var vm = new FreeformHelperViewModel();
        vm.ActiveAreaPixelsX = 6480m;
        vm.ActiveAreaPixelsY = 848m;

        var settings = vm.CreateSettingsWindowViewModel();
        Assert.Equal(6480m, settings.ActiveAreaPixels.PixelsX);
        Assert.Equal(848m, settings.ActiveAreaPixels.PixelsY);

        settings.ActiveAreaPixels.PixelsX = 3240m;
        settings.ActiveAreaPixels.PixelsY = 424m;
        Assert.Equal(6480m, vm.ActiveAreaPixelsX);
        Assert.Equal(848m, vm.ActiveAreaPixelsY);

        settings.CancelCommand.Execute(null);
        Assert.Equal(6480m, vm.ActiveAreaPixelsX);

        var second = vm.CreateSettingsWindowViewModel();
        second.ActiveAreaPixels.PixelsX = 3240m;
        second.ActiveAreaPixels.PixelsY = 424m;
        second.SaveCommand.Execute(null);

        Assert.Equal(3240m, vm.ActiveAreaPixelsX);
        Assert.Equal(424m, vm.ActiveAreaPixelsY);
    }

    [Fact]
    public void SettingsWindowDraft_StatusFollowsTheDraftAreaSize()
    {
        var vm = new FreeformHelperViewModel();
        var settings = vm.CreateSettingsWindowViewModel();
        Assert.False(settings.ActiveAreaPixels.HasStatus);
        Assert.Equal(string.Empty, settings.ActiveAreaPixels.StatusText);

        settings.ActiveAreaWidth = 915.52m;
        settings.ActiveAreaHeight = 119.59m;
        settings.ActiveAreaPixels.PixelsX = 6480m;
        Assert.True(settings.ActiveAreaPixels.HasStatus);
        Assert.StartsWith("Check:", settings.ActiveAreaPixels.StatusText, StringComparison.Ordinal);

        settings.ActiveAreaPixels.PixelsY = 848m;
        Assert.StartsWith("Pixel size", settings.ActiveAreaPixels.StatusText, StringComparison.Ordinal);

        settings.ActiveAreaPixels.PixelsY = 600m;
        Assert.StartsWith("Check:", settings.ActiveAreaPixels.StatusText, StringComparison.Ordinal);

        settings.ActiveAreaHeight = 85m;
        Assert.StartsWith("Pixel size", settings.ActiveAreaPixels.StatusText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public Task SettingsWindowDraft_SavedAfterTheMenuLoadedAnotherProject_KeepsTheLoadedCounts()
    {
        return AssertEditedDraftDoesNotOverwriteALoadedProjectAsync(loadThroughMenu: true);
    }

    [AvaloniaFact]
    public Task SettingsWindowDraft_SavedAfterRuntimeQueryLoadedAnotherProject_KeepsTheLoadedCounts()
    {
        return AssertEditedDraftDoesNotOverwriteALoadedProjectAsync(loadThroughMenu: false);
    }

    [AvaloniaFact]
    public async Task ClearedCounts_AreSavedAndReadBackAsNotSet()
    {
        using var files = new LoadingModeTestScope();
        await files.SaveAsync(saved =>
        {
            saved.ActiveAreaPixelsX = 6480m;
            saved.ActiveAreaPixelsY = 848m;
            saved.ActiveAreaPixelsX = 0m;
            saved.ActiveAreaPixelsY = 0m;
        });
        var vm = files.CreateViewModel();
        vm.ActiveAreaPixelsX = 100m;
        vm.ActiveAreaPixelsY = 100m;

        var result = await vm.LoadProjectFromPathAsync(files.PathFor("project.json"));

        Assert.True(result.IsLoaded);
        Assert.Equal(0m, vm.ActiveAreaPixelsX);
        Assert.Equal(0m, vm.ActiveAreaPixelsY);
    }

    private static async Task AssertEditedDraftDoesNotOverwriteALoadedProjectAsync(bool loadThroughMenu)
    {
        using var files = new LoadingModeTestScope();
        await files.SaveAsync(saved =>
        {
            saved.ActiveAreaPixelsX = 3240m;
            saved.ActiveAreaPixelsY = 424m;
        });
        var vm = files.CreateViewModel();
        vm.ActiveAreaPixelsX = 6480m;
        vm.ActiveAreaPixelsY = 848m;
        var settings = vm.CreateSettingsWindowViewModel();
        settings.ActiveAreaPixels.PixelsX = 0m;

        if (loadThroughMenu)
        {
            await vm.LoadProjectCommand.ExecuteAsync(null);
        }
        else
        {
            Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        }

        Assert.Equal(3240m, vm.ActiveAreaPixelsX);
        Assert.Equal(424m, vm.ActiveAreaPixelsY);
        settings.SaveCommand.Execute(null);

        Assert.Equal(3240m, vm.ActiveAreaPixelsX);
        Assert.Equal(424m, vm.ActiveAreaPixelsY);
    }

    [AvaloniaFact]
    public async Task LoadProject_WithANullPixelCountSection_ReadsNotSetAndOpensSettings()
    {
        using var files = new LoadingModeTestScope();
        await files.SaveAsync();
        var path = files.PathFor("project.json");
        var root = JsonNode.Parse(TestFiles.ReadContent(path))!.AsObject();
        root["settings"]!.AsObject()["activeAreaPixels"] = null;
        TestFiles.WriteText(path, root.ToJsonString());
        var vm = files.CreateViewModel();

        var result = await vm.LoadProjectFromPathAsync(path);

        Assert.True(result.IsLoaded);
        Assert.Equal(0m, vm.ActiveAreaPixelsX);
        Assert.Equal(0m, vm.ActiveAreaPixelsY);
        var settings = vm.CreateSettingsWindowViewModel();
        Assert.Equal(0m, settings.ActiveAreaPixels.PixelsX);
    }
}
