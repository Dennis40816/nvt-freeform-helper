// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>
/// A setting that changes while a save is still writing is not in the file, so the save keeps the
/// project unsaved and reports that it did not finish (issue #64, inventory finding SETTINGS-D03).
/// </summary>
[Collection("HeadlessUiSerial")]
public sealed class ProjectSaveLaterEditCharacterizationTests
{
    private const decimal EditedThreshold = 0.43m;

    [AvaloniaFact]
    public async Task SaveProject_SettingChangesWhileSavePending_StaysUnsavedAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        using var gate = new SemaphoreSlim(0, 1);
        var path = files.PathFor("project.json");
        vm.PickSaveProjectPathAsync = () => WaitForGateAsync(gate, path);
        var defaultThreshold = vm.MatchThreshold;
        Assert.NotEqual(EditedThreshold, defaultThreshold);
        Assert.False(vm.HasUnsavedChanges);

        var save = vm.SaveProjectAsync();
        try
        {
            vm.MatchThreshold = EditedThreshold;
            Assert.True(vm.HasUnsavedChanges);
        }
        finally
        {
            gate.Release();
        }

        var saved = await save;

        Assert.False(saved);
        Assert.Equal(EditedThreshold, vm.MatchThreshold);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.ShouldPromptSaveOnExit());
        Assert.Contains("Save again.", vm.StatusText, StringComparison.Ordinal);
        var reloaded = files.CreateViewModel();
        var result = await reloaded.LoadProjectFromPathAsync(path);
        Assert.True(result.IsLoaded);
        Assert.Equal(defaultThreshold, reloaded.MatchThreshold);

        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(path);
        Assert.True(await vm.SaveProjectAsync());
        Assert.False(vm.HasUnsavedChanges);
    }

    private static async Task<string?> WaitForGateAsync(SemaphoreSlim gate, string path)
    {
        await gate.WaitAsync();
        return path;
    }
}
