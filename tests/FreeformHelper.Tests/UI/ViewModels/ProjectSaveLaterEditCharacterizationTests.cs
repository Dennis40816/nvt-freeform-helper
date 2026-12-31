// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>
/// Edits after capture keep the project unsaved and require another save (issue #64).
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

    [AvaloniaFact]
    public async Task SaveProject_ClearStep2RemovesManualTagWhileSavePending_StaysUnsavedAsync()
    {
        using var files = new ProjectLoadCharacterizationScope();
        var vm = await files.CreateSavedCadAsync("project.json");
        var pad = vm.RegularPads[0];
        vm.ApplyCanvasSelection([], [pad.RegularPadId]);
        vm.SetFreeformXCommand.Execute(null);
        Assert.Equal(FreeformType.XWay, pad.Freeform);

        var path = files.PathFor("project.json");
        using var gate = new SemaphoreSlim(0, 1);
        vm.PickSaveProjectPathAsync = () => WaitForGateAsync(gate, path);
        var save = vm.SaveProjectAsync();
        vm.ClearStep2ResultCommand.Execute(null);
        gate.Release();

        Assert.False(await save);
        Assert.Equal(FreeformType.None, pad.Freeform);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.ShouldPromptSaveOnExit());
        Assert.Contains("Save again.", vm.StatusText, StringComparison.Ordinal);

        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(path);
        Assert.True(await vm.SaveProjectAsync());
        Assert.Empty(JsonProjectStore.Load(path).FreeformOverrides);
        vm.ClearStep2ResultCommand.Execute(null);
        Assert.False(vm.HasUnsavedChanges);
    }

    private static async Task<string?> WaitForGateAsync(SemaphoreSlim gate, string path)
    {
        await gate.WaitAsync();
        return path;
    }
}
