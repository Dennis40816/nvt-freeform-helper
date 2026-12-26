// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

/// <summary>Checks clearing merge groups with and without a dependent merge (issue #64).</summary>
[Collection("HeadlessUiSerial")]
public sealed class DxfNestedCombineClearCharacterizationTests
{
    /// <summary>Only independent groups can be cleared while preserving the other merge.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClearMergedRow_RespectsDependenciesAndHiddenRowClearsItsOwnGroupAsync(bool nested)
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("signal", 0, 0, 10, 20), ("signal", 8, 0, 18, 20), ("signal", 16, 0, 26, 20),
            ("signal", 24, 0, 34, 20));
        int firstId = vm.CadPads[0].Id;
        int secondId = vm.CadPads[1].Id;
        int thirdId = vm.CadPads[2].Id;
        int fourthId = vm.CadPads[3].Id;
        await SelectCadPadsAsync(vm, [firstId, secondId]);
        vm.CombineSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        int innerId = Assert.Single(vm.CadPads, pad => pad.Id != thirdId && pad.Id != fourthId).Id;
        await SelectCadPadsAsync(vm, nested ? [innerId, thirdId, fourthId] : [thirdId, fourthId]);
        vm.CombineSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        int outerId = Assert.Single(vm.CadPads, pad => pad.Id != innerId).Id;
        Assert.Equal(2, vm.CombinedCadPadCount);
        DxfEditChangeListViewModel? list = null;
        vm.OpenDxfEditChangeListAsync = viewModel =>
        {
            list = viewModel;
            return Task.CompletedTask;
        };
        await vm.OpenCombinedDxfEditChangeListCommand.ExecuteAsync(null);
        var changeList = Assert.IsType<DxfEditChangeListViewModel>(list);
        changeList.SelectedEntry = Assert.Single(changeList.Rows, row => row.CadPadId == innerId);
        changeList.ApplySelectedEntryCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        if (!nested)
        {
            Assert.Equal(1, vm.CombinedCadPadCount);
            int[] visibleIds = vm.CadPads.Select(static pad => pad.Id).Order().ToArray();
            Assert.Equal(new[] { firstId, secondId, outerId }.Order().ToArray(), visibleIds);
            Assert.DoesNotContain(innerId, visibleIds);
            return;
        }

        Assert.Equal(2, vm.CombinedCadPadCount);
        Assert.Equal(outerId, Assert.Single(vm.CadPads).Id);
        await ClearAllAndUndoAsync();
        changeList.SetHiddenKindCommand.Execute(null);
        await ClearAllAndUndoAsync();
        changeList.SelectedEntry = Assert.Single(changeList.Rows, row => row.CadPadId == innerId);
        changeList.ApplySelectedEntryCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        int[] expected = new[] { innerId, thirdId, fourthId }.Order().ToArray();
        Assert.Equal(1, vm.CombinedCadPadCount);
        Assert.Equal(expected, vm.CadPads.Select(static pad => pad.Id).Order());
        Assert.True(await vm.SaveProjectAsync());
        FreeformHelperViewModel loaded = files.CreateViewModel();
        await loaded.LoadProjectCommand.ExecuteAsync(null);
        await loaded.WaitForGridRebuildIdleAsync();
        Assert.Equal(1, loaded.CombinedCadPadCount);
        Assert.Equal(expected, loaded.CadPads.Select(static pad => pad.Id).Order());

        async Task ClearAllAndUndoAsync()
        {
            changeList.AreAllVisibleRowsSelected = true;
            changeList.ApplySelectedEntriesCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);

            Assert.Equal(0, vm.CombinedCadPadCount);
            Assert.Equal(0, vm.DeletedCadPadCount);
            Assert.Equal(new[] { firstId, secondId, thirdId, fourthId }.Order(), vm.CadPads.Select(static pad => pad.Id).Order());

            vm.UndoCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);
            changeList.RefreshCommand.Execute(null);
            Assert.Equal(2, changeList.CombinedCount);
            Assert.Equal(outerId, Assert.Single(vm.CadPads).Id);
        }
    }
}
