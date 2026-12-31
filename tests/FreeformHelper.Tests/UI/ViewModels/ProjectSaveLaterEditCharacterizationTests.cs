// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.ViewModels;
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
        var path = files.PathFor("project.json");
        var defaultThreshold = vm.MatchThreshold;
        Assert.NotEqual(EditedThreshold, defaultThreshold);
        Assert.False(vm.HasUnsavedChanges);

        var saved = await SaveWithLaterEditAsync(vm, path, () =>
        {
            vm.MatchThreshold = EditedThreshold;
            Assert.True(vm.HasUnsavedChanges);
        });

        Assert.False(saved);
        Assert.Equal(EditedThreshold, vm.MatchThreshold);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.ShouldPromptSaveOnExit());
        Assert.Contains("Save again.", vm.StatusText, StringComparison.Ordinal);
        var reloaded = files.CreateViewModel();
        var result = await reloaded.LoadProjectFromPathAsync(path);
        Assert.True(result.IsLoaded);
        Assert.Equal(defaultThreshold, reloaded.MatchThreshold);

        Assert.True(await vm.SaveProjectAsync());
        Assert.False(vm.HasUnsavedChanges);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveProject_ClearRemovesManualTagWhileSavePending_StaysUnsavedAsync(bool clearStep1)
    {
        using var files = new ProjectLoadCharacterizationScope();
        var vm = await files.CreateSavedCadAsync("project.json");
        var pad = vm.RegularPads[0];
        vm.ApplyCanvasSelection([], [pad.RegularPadId]);
        vm.SetFreeformXCommand.Execute(null);
        Assert.Equal(FreeformType.XWay, pad.Freeform);

        var path = files.PathFor("project.json");
        var clear = clearStep1 ? vm.ClearStep1ResultCommand : vm.ClearStep2ResultCommand;
        var saved = await SaveWithLaterEditAsync(vm, path, () => clear.Execute(null));

        Assert.False(saved);
        Assert.Equal(FreeformType.None, pad.Freeform);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.ShouldPromptSaveOnExit());
        Assert.Contains("Save again.", vm.StatusText, StringComparison.Ordinal);

        Assert.True(await vm.SaveProjectAsync());
        Assert.Empty(JsonProjectStore.Load(path).FreeformOverrides);
        clear.Execute(null);
        Assert.False(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task SaveProject_OpacityChangesWhileSavePending_DefersAppSettingsUntilCompleteSaveAsync()
    {
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("project.json");
        files.AppStore.Save(new() { View = new() { CadFillOpacity = 0.25 } });
        var vm = files.CreateViewModel();
        var path = files.PathFor("project.json");
        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);
        var originalOpacity = vm.CadFillOpacity;

        var saved = await SaveWithLaterEditAsync(vm, path, () => vm.CadFillOpacity = 0.75m);

        Assert.False(saved);
        Assert.Equal((double)originalOpacity, JsonProjectStore.Load(path).UiSnapshot.View.CadFillOpacity);
        Assert.Equal(0.25, files.AppStore.TryLoad()!.View.CadFillOpacity);

        Assert.True(await vm.SaveProjectAsync());
        Assert.Equal(0.75, JsonProjectStore.Load(path).UiSnapshot.View.CadFillOpacity);
        Assert.Equal(0.75, files.AppStore.TryLoad()!.View.CadFillOpacity);
    }

    private static Task<bool> SaveWithLaterEditAsync(FreeformHelperViewModel vm, string path, Action edit)
    {
        // The picker runs after capture. Its completed task also supplies the path for the next save.
        var picker = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PickSaveProjectPathAsync = () => picker.Task.WaitAsync(TestContext.Current.CancellationToken);
        var save = vm.SaveProjectAsync();
        try
        {
            edit();
        }
        finally
        {
            picker.SetResult(path);
        }

        return save;
    }
}
