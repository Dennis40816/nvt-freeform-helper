// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Load Project backs up unsaved changes first, then asks to save, discard or cancel.</summary>
[Collection("HeadlessUiSerial")]
public sealed class ProjectLoadUnsavedPromptBehaviorTests
{
    /// <summary>Automatic backup after a DXF import cannot fall back to the prior project's drawing.</summary>
    [AvaloniaFact]
    public async Task BackupAfterImportDropsThePreviousEmbeddedDrawingAsync()
    {
        using var files = new ProjectLoadCharacterizationScope();
        FreeformHelperViewModel original = await files.CreateSavedCadAsync("other.json");
        string embedded = files.PathFor("embedded.json");
        original.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        original.PickSaveProjectPathAsync = () => Task.FromResult<string?>(embedded);
        Assert.True(await original.SaveProjectAsync());
        Assert.NotNull(JsonProjectStore.Load(embedded).EmbeddedDxf);
        FreeformHelperViewModel vm = files.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(embedded)).IsLoaded);
        string replacement = FreeformHelperViewModelTests.CreateTempDxfFile(("replacement", 0, 0, 10, 20));
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(replacement);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal("replacement", Assert.Single(vm.CadPads).Layer);
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("other.json"));
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = _ => Task.FromResult<bool?>(false);
        await vm.LoadProjectCommand.ExecuteAsync(null);

        string backup = UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath);
        ProjectFile saved = JsonProjectStore.Load(backup);
        Assert.Equal(replacement, saved.LastDxfPath);
        Assert.Null(saved.EmbeddedDxf);
        Assert.Null(saved.EmbeddedDxfName);
        File.Delete(replacement);
        FreeformHelperViewModel reopened = files.CreateViewModel();
        Assert.True((await reopened.LoadProjectFromPathAsync(backup)).IsLoaded);
        await reopened.WaitForGridRebuildIdleAsync();
        Assert.Empty(reopened.CadPads);
    }

    [AvaloniaTheory]
    [InlineData(null, false)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task OpenDxfBacksUpAfterPickingAndHonorsTheSaveDecisionAsync(bool? save, bool cancelSave)
    {
        using var files = new ProjectLoadCharacterizationScope();
        var vm = await files.CreateSavedCadAsync("current.json");
        await ProjectLoadCharacterizationScope.HideOnlyPadAsync(vm);
        var backup = UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath);
        var saved = files.PathFor("kept.json");
        var pick = vm.PickOpenDxfPathAsync!;
        var events = new List<string>();
        vm.PickOpenDxfPathAsync = () =>
        {
            events.Add("pick");
            return pick();
        };
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = path =>
        {
            events.Add("prompt");
            Assert.Equal(backup, path);
            Assert.Single(JsonProjectStore.Load(backup).HiddenCadPadIds);
            return Task.FromResult(save);
        };
        vm.PickSaveProjectPathAsync = () =>
        {
            events.Add("save");
            return Task.FromResult<string?>(cancelSave ? null : saved);
        };

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();

        string[] expected = save == true ? ["pick", "prompt", "save"] : ["pick", "prompt"];
        Assert.Equal(expected, events);
        var savedFirst = save == true && !cancelSave;
        Assert.Equal(savedFirst, File.Exists(saved));
        Assert.Equal(!savedFirst, File.Exists(backup));
        if (savedFirst) Assert.Single(JsonProjectStore.Load(saved).HiddenCadPadIds);
        var replaced = save == false || savedFirst;
        Assert.Equal(replaced ? 0 : 1, vm.DeletedCadPadCount);
        if (replaced) Assert.Single(vm.CadPads);
        else Assert.Empty(vm.CadPads);
        Assert.True(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task LoadCommand_UnsavedChanges_BacksUpBeforePromptAndCancelKeepsCurrentProjectAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("replacement.json");
        var vm = await files.CreateSavedCadAsync("current.json");
        await ProjectLoadCharacterizationScope.HideOnlyPadAsync(vm);
        var expectedBackup = UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath);
        var backupExistedAtPrompt = false;
        string? promptedBackup = null;
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = backupPath =>
        {
            promptedBackup = backupPath;
            backupExistedAtPrompt = File.Exists(backupPath);
            return Task.FromResult<bool?>(null);
        };
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("replacement.json"));

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.Equal(expectedBackup, promptedBackup);
        Assert.True(backupExistedAtPrompt);
        Assert.True(File.Exists(expectedBackup));
        Assert.Empty(vm.CadPads);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.True(vm.HasUnsavedChanges);
        Assert.Equal("Load cancelled: unsaved changes were kept.", vm.StatusText);
    }

    [AvaloniaFact]
    public async Task LoadCommand_UnsavedChanges_DiscardLoadsTheOtherProjectAndKeepsTheBackupAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new ProjectLoadCharacterizationScope();
        var saved = await files.CreateSavedCadAsync("replacement.json");
        var expectedPad = Assert.Single(saved.CadPads);
        var vm = await files.CreateSavedCadAsync("current.json");
        await ProjectLoadCharacterizationScope.HideOnlyPadAsync(vm);
        var prompts = 0;
        var savePickerCalls = 0;
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = _ =>
        {
            prompts++;
            return Task.FromResult<bool?>(false);
        };
        vm.PickSaveProjectPathAsync = () =>
        {
            savePickerCalls++;
            return Task.FromResult<string?>(null);
        };
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("replacement.json"));

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.Equal(1, prompts);
        Assert.Equal(0, savePickerCalls);
        Assert.Equal(expectedPad.Id, Assert.Single(vm.CadPads).Id);
        Assert.Equal(0, vm.DeletedCadPadCount);
        Assert.False(vm.HasUnsavedChanges);
        Assert.True(File.Exists(UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath)));
    }

    [AvaloniaFact]
    public async Task LoadCommand_UnsavedChanges_SaveWritesTheProjectThenLoadsAndRemovesTheBackupAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new ProjectLoadCharacterizationScope();
        var saved = await files.CreateSavedCadAsync("replacement.json");
        var expectedPad = Assert.Single(saved.CadPads);
        var vm = await files.CreateSavedCadAsync("current.json");
        await ProjectLoadCharacterizationScope.HideOnlyPadAsync(vm);
        var chosenPath = files.PathFor("kept-edits.json");
        var savePickerCalls = 0;
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = _ => Task.FromResult<bool?>(true);
        vm.PickSaveProjectPathAsync = () =>
        {
            savePickerCalls++;
            return Task.FromResult<string?>(chosenPath);
        };
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("replacement.json"));

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.Equal(1, savePickerCalls);
        Assert.True(File.Exists(chosenPath));
        Assert.Equal(expectedPad.Id, Assert.Single(vm.CadPads).Id);
        Assert.Equal(0, vm.DeletedCadPadCount);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(File.Exists(UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath)));

        var reopened = files.CreateViewModel();
        Assert.True((await reopened.LoadProjectFromPathAsync(chosenPath)).IsLoaded);
        Assert.Empty(reopened.CadPads);
        Assert.Equal(1, reopened.DeletedCadPadCount);
    }

    [AvaloniaFact]
    public async Task LoadCommand_UnsavedChanges_SavePickerCancelledKeepsCurrentProjectAndBackupAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("replacement.json");
        var vm = await files.CreateSavedCadAsync("current.json");
        await ProjectLoadCharacterizationScope.HideOnlyPadAsync(vm);
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = _ => Task.FromResult<bool?>(true);
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(null);
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("replacement.json"));

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.Empty(vm.CadPads);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(File.Exists(UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath)));
        Assert.Equal("Load cancelled: the project was not saved, so unsaved changes were kept.", vm.StatusText);
    }

    [AvaloniaFact]
    public async Task LoadCommand_BackupRejectedBySettingsValidation_StillPromptsWithoutBackupPathAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("replacement.json");
        var vm = await files.CreateSavedCadAsync("current.json");
        await ProjectLoadCharacterizationScope.HideOnlyPadAsync(vm);
        vm.NullValue = 70000m;
        var prompts = 0;
        string? promptedBackup = "not called";
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = backupPath =>
        {
            prompts++;
            promptedBackup = backupPath;
            return Task.FromResult<bool?>(null);
        };
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("replacement.json"));

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.Equal(1, prompts);
        Assert.Null(promptedBackup);
        Assert.False(File.Exists(UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath)));
        Assert.Empty(vm.CadPads);
        Assert.True(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task LoadCommand_FreeformTagBeforeFirstDxf_BacksUpAndKeepsTheTagOnCancelAsync()
    {
        using var files = new LoadingModeTestScope();
        await files.SaveWithCadAsync();
        var vm = files.CreateViewModel();
        vm.EnsureInitialGrid();
        await HeadlessUiPump.WaitUntilAsync(() => vm.RegularPads.Count > 0, "Initial grid did not appear.");
        await vm.WaitForGridRebuildIdleAsync();
        var index = vm.RegularPads[0].Index;
        vm.ApplyCanvasSelection([], [index]);
        vm.SetFreeformXCommand.Execute(null);

        var backup = await CancelLoadAndGetBackupAsync(vm);

        Assert.Equal(FreeformType.XWay, JsonProjectStore.Load(backup).FreeformOverrides[index]);
        Assert.Equal(FreeformType.XWay, vm.RegularPads[0].Freeform);
    }

    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task LoadCommand_ManualSizeBeforeFirstDxf_BacksUpAndKeepsTheSizeOnCancelAsync(bool local, bool width)
    {
        using var files = new LoadingModeTestScope();
        await files.SaveWithCadAsync();
        var vm = files.CreateViewModel();
        vm.UseLocalSizing = local;
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = 2;
        cascade.YChannels = 2;
        await vm.WaitForGridRebuildIdleAsync();
        var pad = vm.RegularPads[0];
        vm.ApplySizingToCells([pad.Row], [pad.Col], width ? 1m : null, width ? null : 1m);
        await vm.WaitForGridRebuildIdleAsync();

        var backup = await CancelLoadAndGetBackupAsync(vm);

        var kept = vm.RegularPads[0].Bounds;
        Assert.Equal(1d, width ? kept.Width : kept.Height, 6);
        var reopened = files.CreateViewModel();
        Assert.True((await reopened.LoadProjectFromPathAsync(backup)).IsLoaded);
        var restored = reopened.RegularPads[0].Bounds;
        Assert.Equal(kept, restored);
    }

    private static async Task<string> CancelLoadAndGetBackupAsync(FreeformHelperViewModel vm)
    {
        Assert.True(vm.HasUnsavedChanges);
        string? backup = null;
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = path =>
        {
            backup = path;
            return Task.FromResult<bool?>(null);
        };

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.NotNull(backup);
        Assert.Empty(vm.CadPads);
        Assert.True(vm.HasUnsavedChanges);
        return backup;
    }

    [AvaloniaFact]
    public async Task LoadCommand_SettingsChangedWithoutAnyProjectContent_LoadsWithoutPromptOrBackupAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("replacement.json");
        var vm = files.CreateViewModel();
        vm.MatchThreshold = 0.61m;
        Assert.True(vm.HasUnsavedChanges);
        var prompts = 0;
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = _ =>
        {
            prompts++;
            return Task.FromResult<bool?>(null);
        };
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("replacement.json"));

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.Equal(0, prompts);
        Assert.Single(vm.CadPads);
        Assert.False(File.Exists(UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath)));
    }

    [AvaloniaFact]
    public async Task LoadCommand_NoUnsavedChanges_LoadsWithoutPromptOrBackupAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("replacement.json");
        var vm = await files.CreateSavedCadAsync("current.json");
        var prompts = 0;
        vm.ProjectDialogs.ConfirmSaveBeforeLoadAsync = _ =>
        {
            prompts++;
            return Task.FromResult<bool?>(null);
        };
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("replacement.json"));

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.Equal(0, prompts);
        Assert.Single(vm.CadPads);
        Assert.False(File.Exists(UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath)));
        Assert.Equal("Project loaded: Step 1 match restored.", vm.StatusText);
    }
}
