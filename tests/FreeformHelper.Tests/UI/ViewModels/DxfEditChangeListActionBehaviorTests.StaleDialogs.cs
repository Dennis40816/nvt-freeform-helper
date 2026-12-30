// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.DxfEditTransactionCharacterizationTests;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

public sealed partial class DxfEditChangeListActionBehaviorTests
{
    [AvaloniaFact]
    public async Task OldDialogCannotRestoreMatchingHiddenIdInReplacementProjectAsync()
    {
        using var files = new LoadingModeTestScope();
        using var replacementFiles = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var oldPad = vm.CadPads[0];
        await HideWithoutUndoAsync(vm, oldPad.Id);
        var dialog = await OpenChangesAsync(vm, DxfEditChangeKind.Hidden);
        var oldRow = Assert.Single(dialog.Rows);
        var replacement = await DxfCharacterizationWorkspace.OpenAsync(replacementFiles, false,
            ("replacement", 100, 0, 110, 20), ("other", 130, 0, 140, 20));
        var newPad = Assert.Single(replacement.CadPads, pad => pad.Id == oldPad.Id);
        await HideWithoutUndoAsync(replacement, newPad.Id);
        Assert.True(await replacement.SaveProjectAsync());
        Assert.True(await vm.SaveProjectAsync());
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(replacementFiles.PathFor("project.json"));
        using var duringLoad = LoadingModeTestScope.OnNextChange(vm, nameof(vm.IsProjectEditingEnabled), () =>
        {
            Assert.False(dialog.ApplySelectedEntryCommand.CanExecute(null));
            dialog.ApplySelectedEntryCommand.Execute(null);
            Assert.Same(oldRow, dialog.SelectedEntry);
        });

        await vm.LoadProjectCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        Assert.True(duringLoad.WasInvoked);
        Assert.False(dialog.ApplySelectedEntryCommand.CanExecute(null));
        Assert.False(vm.CanUndo);
        dialog.ApplySelectedEntryCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.DoesNotContain(vm.CadPads, pad => pad.Id == newPad.Id);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public async Task OldDialogCannotApplyCheckedRowsAfterDxfImportAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var id = vm.CadPads[0].Id;
        await HideWithoutUndoAsync(vm, id);
        var dialog = await OpenChangesAsync(vm, DxfEditChangeKind.Hidden);
        dialog.AreAllVisibleRowsSelected = true;
        Assert.True(dialog.ApplySelectedEntriesCommand.CanExecute(null));

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Contains(vm.CadPads, pad => pad.Id == id);
        await HideWithoutUndoAsync(vm, id);
        dialog.RefreshCommand.Execute(null);
        Assert.False(dialog.ApplySelectedEntriesCommand.CanExecute(null));
        dialog.ApplySelectedEntriesCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.DoesNotContain(vm.CadPads, pad => pad.Id == id);
        var current = await OpenChangesAsync(vm, DxfEditChangeKind.Hidden);
        Assert.True(current.ApplySelectedEntryCommand.CanExecute(null));
    }
}
