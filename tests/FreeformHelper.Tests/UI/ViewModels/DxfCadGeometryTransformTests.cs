// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfCadGeometryTransformTests : FreeformHelperViewModelTestBase
{

    [Fact]
    public async Task RotateSelectedCadPadsCommand_RotatesSelectedPadAndCanUndo()
    {
        var vm = new FreeformHelperViewModel();
        var source = new[]
        {
            CreateCad(1, "signal", 0, 0, 10, 20),
        };
        InitializeDxfEditCadState(vm, source);
        vm.DxfEditRotationDegrees = 90m;

        await SelectCadPadsAsync(vm, [1]);
        vm.RotateSelectedCadPadsCommand.Execute(null);

        Assert.True(vm.HasRotatedCadPads);
        Assert.Equal(1, vm.RotatedCadPadCount);

        var rotatedPad = Assert.Single(GetCurrentCadPadSet(vm).Pads);
        Assert.Equal(source[0].Centroid.X, rotatedPad.Centroid.X, 6);
        Assert.Equal(source[0].Centroid.Y, rotatedPad.Centroid.Y, 6);
        Assert.Equal(-5, rotatedPad.Bounds.MinX, 6);
        Assert.Equal(5, rotatedPad.Bounds.MinY, 6);
        Assert.Equal(15, rotatedPad.Bounds.MaxX, 6);
        Assert.Equal(15, rotatedPad.Bounds.MaxY, 6);

        vm.UndoCommand.Execute(null);

        Assert.False(vm.HasRotatedCadPads);
        Assert.Equal(0, vm.RotatedCadPadCount);

        var restoredPad = Assert.Single(GetCurrentCadPadSet(vm).Pads);
        Assert.Equal(source[0].Bounds.MinX, restoredPad.Bounds.MinX, 6);
        Assert.Equal(source[0].Bounds.MinY, restoredPad.Bounds.MinY, 6);
        Assert.Equal(source[0].Bounds.MaxX, restoredPad.Bounds.MaxX, 6);
        Assert.Equal(source[0].Bounds.MaxY, restoredPad.Bounds.MaxY, 6);
    }


    [Fact]
    public async Task RotateSelectedCadPadsCommand_RotatesSelectedPadsAsGroupAroundSelectionCenter()
    {
        var vm = new FreeformHelperViewModel();
        var source = new[]
        {
            CreateCad(1, "signal", 0, 0, 4, 2),
            CreateCad(2, "signal", 8, 0, 12, 2),
        };
        InitializeDxfEditCadState(vm, source);
        vm.DxfEditRotationDegrees = 90m;

        await SelectCadPadsAsync(vm, [1, 2]);
        vm.RotateSelectedCadPadsCommand.Execute(null);

        Assert.Equal(2, vm.RotatedCadPadCount);
        var rotatedPads = GetCurrentCadPadSet(vm).Pads.OrderBy(static pad => pad.Id).ToArray();
        Assert.Equal(6, rotatedPads[0].Centroid.X, 6);
        Assert.Equal(-3, rotatedPads[0].Centroid.Y, 6);
        Assert.Equal(6, rotatedPads[1].Centroid.X, 6);
        Assert.Equal(5, rotatedPads[1].Centroid.Y, 6);
    }


    [Fact]
    public void RotateSelectedCadPadsCommand_WhenScopeIsTargetLayer_RotatesVisibleBaselinePadsInLayer()
    {
        var vm = new FreeformHelperViewModel();
        var source = new[]
        {
            CreateCad(1, "signal", 0, 0, 4, 2),
            CreateCad(2, "signal", 8, 0, 12, 2),
            CreateCad(3, "aux", 20, 0, 24, 2),
        };
        InitializeDxfEditCadState(vm, source);
        vm.SelectedDxfEditRotationScopeOption = vm.DxfEditRotationScopeOptions.Single(static option => option.Value == FreeformHelper.UI.CadEditing.DxfEditRotationScope.TargetLayer);
        vm.DxfEditRotationLayerName = "signal";
        vm.DxfEditRotationDegrees = 90m;

        vm.RotateSelectedCadPadsCommand.Execute(null);

        Assert.Equal(2, vm.RotatedCadPadCount);
        var rotatedPads = GetCurrentCadPadSet(vm).Pads.OrderBy(static pad => pad.Id).ToArray();
        Assert.Equal(6, rotatedPads[0].Centroid.X, 6);
        Assert.Equal(-3, rotatedPads[0].Centroid.Y, 6);
        Assert.Equal(6, rotatedPads[1].Centroid.X, 6);
        Assert.Equal(5, rotatedPads[1].Centroid.Y, 6);
        Assert.Equal(source[2].Centroid.X, rotatedPads[2].Centroid.X, 6);
        Assert.Equal(source[2].Centroid.Y, rotatedPads[2].Centroid.Y, 6);
    }


    [Fact]
    public async Task ResetAllDxfEditsCommand_RestoresBaselineAcrossHiddenCombinedLayerMovesAndRotation()
    {
        var vm = new FreeformHelperViewModel();
        var source = new[]
        {
            CreateCad(1, "signal", 0, 0, 10, 10),
            CreateCad(2, "signal", 12, 0, 22, 10),
            CreateCad(3, "signal", 20, 0, 30, 10),
        };
        InitializeDxfEditCadState(vm, source);

        vm.DxfEditTargetLayerName = "moved";
        await SelectCadPadsAsync(vm, [1]);
        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        await SelectCadPadsAsync(vm, [1]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        vm.DxfEditRotationDegrees = 90m;
        await SelectCadPadsAsync(vm, [2]);
        vm.RotateSelectedCadPadsCommand.Execute(null);
        await SelectCadPadsAsync(vm, [2, 3]);
        vm.CombineSelectedCadPadsCommand.Execute(null);

        Assert.True(vm.HasAnyCadEdits);
        Assert.True(vm.HasDeletedCadPads);
        Assert.True(vm.HasCombinedCadPads);
        Assert.True(vm.HasRelayeredCadPads);
        Assert.True(vm.HasRotatedCadPads);
        Assert.Equal(1, vm.CombinedCadPadCount);

        vm.ResetAllDxfEditsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.False(vm.HasAnyCadEdits);
        Assert.False(vm.HasDeletedCadPads);
        Assert.False(vm.HasCombinedCadPads);
        Assert.False(vm.HasRelayeredCadPads);
        Assert.False(vm.HasRotatedCadPads);
        Assert.Equal(0, vm.DeletedCadPadCount);
        Assert.Equal(0, vm.CombinedCadPadCount);
        Assert.Equal(0, vm.RelayeredCadPadCount);
        Assert.Equal(0, vm.RotatedCadPadCount);

        var currentCad = GetCurrentCadPadSet(vm);
        Assert.Equal(source.Length, currentCad.Pads.Count);
        Assert.DoesNotContain(currentCad.Pads, pad => pad.Name.StartsWith("COMB_", StringComparison.Ordinal));
        foreach (var expected in source)
        {
            var restored = Assert.Single(currentCad.Pads, pad => pad.Id == expected.Id);
            Assert.Equal(expected.Layer, restored.Layer);
            Assert.Equal(expected.Area, restored.Area, 6);
        }
    }
}
