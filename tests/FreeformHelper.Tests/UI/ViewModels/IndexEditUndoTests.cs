// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class IndexEditUndoTests
{
    [AvaloniaFact]
    public async Task UndoingAnAnchorOnASecondIc_RemovesThatAnchorAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var first = Assert.Single(vm.CadPads, static pad => pad.Layer == "alpha").Id;
        var second = Assert.Single(vm.CadPads, static pad => pad.Layer == "beta").Id;
        using (FreeformHelperViewModelPrivateAccess.UndoSuppression(vm).Enter())
        {
            vm.CascadeNum = 2;
            foreach (var ic in vm.CascadeIcSettings)
            {
                ic.XChannels = 1;
                ic.YChannels = 1;
            }
        }

        await WaitForGridRebuildAsync(vm);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(first);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(second);
        Assert.True(vm.IsCadOutputFwDiffIndexAnchorCadPad(first));
        Assert.True(vm.IsCadOutputFwDiffIndexAnchorCadPad(second));

        vm.UndoCommand.Execute(null);

        Assert.True(vm.IsCadOutputFwDiffIndexAnchorCadPad(first));
        Assert.False(vm.IsCadOutputFwDiffIndexAnchorCadPad(second));
        Assert.Equal((decimal)first, vm.CadOutputFwDiffIndexAnchorCadId);
    }

    /// <summary>Moving a matched pad clears Step 1, so its old match must no longer give the pad its index.</summary>
    [AvaloniaFact]
    public async Task MovingAMatchedPadToAnotherLayerDropsTheIndexThatCameFromTheMatchAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files, false, ("alpha", 0, 0, 10, 20), ("beta", 30, 0, 40, 20));
        using (FreeformHelperViewModelPrivateAccess.UndoSuppression(vm).Enter())
        {
            Assert.Single(vm.CascadeIcSettings).XChannels = 4;
        }

        await WaitForGridRebuildAsync(vm);
        var id = Assert.Single(vm.CadPads, static pad => pad.Layer == "beta").Id;
        Assert.DoesNotContain(id, vm.CadIndexMaps.OutputFwDiffIndexByCadId.Keys);
        await vm.MatchCommand.ExecuteAsync(null);
        Assert.Contains(id, vm.CadIndexMaps.OutputFwDiffIndexByCadId.Keys);
        await SelectCadPadsAsync(vm, [id]);
        vm.DxfEditTargetLayerName = "alpha";

        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.DoesNotContain(id, vm.CadIndexMaps.OutputFwDiffIndexByCadId.Keys);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UndoingAnOverrideEditAfterSaving_MarksTheProjectUnsavedAsync(bool clear)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var id = vm.CadPads[0].Id;
        vm.SetCadOutputFwDiffIndexOverride(id, 37);
        if (clear)
        {
            vm.ClearCadOutputFwDiffIndexOverride(id);
        }

        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        Assert.False(vm.HasUnsavedChanges);

        vm.UndoCommand.Execute(null);

        Assert.True(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task UndoingAnOffsetAfterSaving_MarksTheProjectUnsavedAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var id = vm.CadPads[0].Id;
        vm.SetCadOutputFwDiffIndexOverride(id, 5);
        await SelectCadPadsAsync(vm, [id]);
        vm.Step4Index.ShiftDelta = 1;
        vm.OffsetSelectedCadOutputFwDiffIndicesCommand.Execute(null);
        Assert.Equal(6, vm.GetCadOutputFwDiffIndexOverride(id));
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);

        vm.UndoCommand.Execute(null);

        Assert.Equal(5, vm.GetCadOutputFwDiffIndexOverride(id));
        Assert.True(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task UndoingAnchorClear_RestoresTheOtherIcBeforeUndoingTheReplacementAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("alpha", 0, 0, 10, 20), ("beta", 30, 0, 40, 20), ("gamma", 11, 0, 19, 20));
        var first = Assert.Single(vm.CadPads, static pad => pad.Layer == "alpha").Id;
        var other = Assert.Single(vm.CadPads, static pad => pad.Layer == "beta").Id;
        var replacement = Assert.Single(vm.CadPads, static pad => pad.Layer == "gamma").Id;
        using (FreeformHelperViewModelPrivateAccess.UndoSuppression(vm).Enter())
        {
            vm.CascadeNum = 2;
            foreach (var ic in vm.CascadeIcSettings)
            {
                ic.XChannels = 1;
                ic.YChannels = 1;
            }
        }

        await WaitForGridRebuildAsync(vm);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(other);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(first);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(replacement);
        vm.ClearCadOutputFwDiffIndexAnchorCadPad(other);
        Assert.False(vm.IsCadOutputFwDiffIndexAnchorCadPad(other));

        vm.UndoCommand.Execute(null);

        Assert.True(vm.IsCadOutputFwDiffIndexAnchorCadPad(other));
        Assert.True(vm.IsCadOutputFwDiffIndexAnchorCadPad(replacement));
        Assert.Equal((decimal)replacement, vm.CadOutputFwDiffIndexAnchorCadId);

        vm.UndoCommand.Execute(null);

        Assert.True(vm.IsCadOutputFwDiffIndexAnchorCadPad(first));
        Assert.True(vm.IsCadOutputFwDiffIndexAnchorCadPad(other));
        Assert.Equal((decimal)first, vm.CadOutputFwDiffIndexAnchorCadId);
    }

    [AvaloniaFact]
    public async Task UndoingSelectedAnchorClear_RestoresSelectionAndCanvasAfterSavingAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var id = vm.CadPads[0].Id;
        vm.SetCadOutputFwDiffIndexAnchorCadPad(id);
        vm.ClearCadOutputFwDiffIndexAnchorCadPad(id);
        Assert.Empty(vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);

        vm.UndoCommand.Execute(null);

        Assert.Equal(id, Assert.Single(vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas));
        Assert.Equal((decimal)id, vm.CadOutputFwDiffIndexAnchorCadId);
        Assert.True(vm.HasUnsavedChanges);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoadingAProject_DropsUndoForPadSizesAndCustomValuesAsync(bool size)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        if (size)
        {
            vm.ApplySizingToCells([0], [0], 15, null);
            await WaitForGridRebuildAsync(vm);
        }
        else
        {
            vm.SetCadPadCustomValues([vm.CadPads[0].Id], 5);
        }

        Assert.True(vm.CanUndo);

        await vm.LoadProjectCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);

        Assert.False(vm.CanUndo);
    }
}
