// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;
using static FreeformHelper.Tests.SuppressedWorkspaceBehaviorTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed partial class DxfEditChangeListActionBehaviorTests
{
    /// <summary>One undo reverses the entire restore, including rows with different original layers.</summary>
    [AvaloniaFact]
    public async Task RestoreSelectedLayers_OneUndoReturnsBothPadsToTheMovedLayerAsync()
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        int[] ids = vm.CadPads.Select(static pad => pad.Id).ToArray();
        await SelectCadPadsAsync(vm, ids);
        vm.DxfEditNewLayerName = "moved";
        vm.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        DxfEditChangeListViewModel changes = await OpenChangesAsync(vm, DxfEditChangeKind.Moved);
        Assert.Equal(2, changes.MovedCount);
        changes.AreAllVisibleRowsSelected = true;

        changes.ApplySelectedEntriesCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Empty(changes.Rows);
        Assert.Equal(["alpha", "beta"], vm.CadPads.Select(static pad => pad.Layer).Order(StringComparer.Ordinal));
        changes.CloseCommand.Execute(null);
        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(2, vm.RelayeredCadPadCount);
        Assert.Equal(ids.Order(), vm.CadPads.Select(static pad => pad.Id).Order());
        Assert.All(vm.CadPads, static pad => Assert.Equal("moved", pad.Layer));
    }

    /// <summary>Stale rows cannot reveal a layer whose pad was already restored by undo.</summary>
    [AvaloniaFact]
    public async Task RestoreSelectedLayers_AfterUndoOnlyRestoresPadsStillMovedAsync()
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        int alpha = Assert.Single(vm.CadPads, static pad => pad.Layer == "alpha").Id;
        int beta = Assert.Single(vm.CadPads, static pad => pad.Layer == "beta").Id;
        foreach (int id in new[] { alpha, beta })
        {
            await SelectCadPadsAsync(vm, [id]);
            vm.DxfEditTargetLayerName = "moved";
            vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        }

        DxfEditChangeListViewModel changes = await OpenChangesAsync(vm, DxfEditChangeKind.Moved);
        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        vm.LayerToggles.Single(static row => row.Name == "beta").IsSelected = false;
        Assert.Equal(2, changes.Rows.Count);
        changes.AreAllVisibleRowsSelected = true;

        changes.ApplySelectedEntriesCommand.Execute(null);

        Assert.Equal($"DXF edit: restored CAD {alpha} to layer 'alpha'.", vm.StatusText);
        await WaitForGridRebuildAsync(vm);
        Assert.False(vm.LayerToggles.Single(static row => row.Name == "beta").IsSelected);
        Assert.Equal("alpha", Assert.Single(vm.CadPads).Layer);
        Assert.Empty(changes.Rows);
    }

    /// <summary>Changing an explicit bounds layer must update the grid without a visibility-triggered rebuild.</summary>
    [AvaloniaFact]
    public async Task MoveBoundsPad_UpdatesGridOnMoveRestoreAndUndoAsync()
    {
        using var files = new DxfEditingBehaviorTestScope();
        FreeformHelperViewModel vm = CreateBoundsGrid(files);
        await files.OpenAsync(vm,
            ("bounds", 0, 0, 10, 10), ("bounds", 30, 0, 40, 10), ("signal", 50, 0, 60, 10));
        vm.SelectedBoundLayerOption = vm.BoundLayerOptions.Single(static option => option.Name == "bounds");
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(40, Assert.Single(vm.RegularPads).Bounds.Width, 5);
        int outer = Assert.Single(vm.CadPads, static pad => pad.Bounds.MinX == 30).Id;
        vm.ApplyCanvasSelection([outer], []);
        vm.DxfEditTargetLayerName = "signal";

        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(10, Assert.Single(vm.RegularPads).Bounds.Width, 5);

        DxfEditChangeListViewModel changes = await OpenChangesAsync(vm, DxfEditChangeKind.Moved);
        changes.ApplySelectedEntryCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(40, Assert.Single(vm.RegularPads).Bounds.Width, 5);

        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(10, Assert.Single(vm.RegularPads).Bounds.Width, 5);
    }

    /// <summary>Moving a sensor leaves an unrelated explicit bounds source unchanged, including on undo.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnrelatedMoveAndUndo_PreserveGridAndLaterSourceAsync(bool recalc)
    {
        using var files = new DxfEditingBehaviorTestScope();
        FreeformHelperViewModel vm = CreateBoundsGrid(files);
        vm.RecalcBoundsOnLayerFilter = recalc;
        await files.OpenAsync(vm, ("a", 0, 0, 10, 10), ("b", 10, 0, 20, 10), ("c", 20, 0, 40, 10));
        vm.SelectedBoundLayerOption = vm.BoundLayerOptions.Single(static option => option.Name == "a");
        await WaitForGridRebuildAsync(vm);
        ObservableCollection<RegularPad> original = vm.RegularPads;
        vm.ApplyCanvasSelection([Assert.Single(vm.CadPads, static pad => pad.Layer == "b").Id], []);
        vm.DxfEditNewLayerName = "d";
        vm.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Same(original, vm.RegularPads);

        using (FreeformHelperViewModelPrivateAccess.UndoSuppression(vm).Enter())
        {
            vm.SelectedBoundLayerOption = vm.BoundLayerOptions.Single(static option => option.Name == "c");
        }

        await WaitForGridRebuildAsync(vm);
        ObservableCollection<RegularPad> later = vm.RegularPads;
        Assert.Equal(20, Assert.Single(later).Bounds.Width, 5);
        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.DoesNotContain(vm.LayerToggles, static row => row.Name == "d");
        Assert.Equal("c", vm.SelectedBoundLayerOption.Name);
        Assert.Same(later, vm.RegularPads);
    }

    private static FreeformHelperViewModel CreateBoundsGrid(DxfEditingBehaviorTestScope files)
    {
        FreeformHelperViewModel vm = files.CreateViewModel();
        CascadeIcSetting cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = cascade.YChannels = 1;
        vm.GridAlignmentMode = GridAlignmentMode.FromCadBounds;
        vm.GridPaddingPercent = 0;
        return vm;
    }

    /// <summary>Undo must restore the grid source when its last pad and layer reappear together.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UndoRestoringLastBoundsPad_ReselectsCreatedLayerAndItsGridAsync(bool reset)
    {
        using var files = new DxfEditingBehaviorTestScope();
        FreeformHelperViewModel vm = CreateBoundsGrid(files);
        await files.OpenAsync(vm, ("signal", 0, 0, 10, 10), ("signal", 30, 0, 40, 10));
        int outer = Assert.Single(vm.CadPads, static pad => pad.Bounds.MinX == 30).Id;
        vm.ApplyCanvasSelection([outer], []);
        vm.DxfEditNewLayerName = "outline";
        vm.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);
        vm.SelectedBoundLayerOption = vm.BoundLayerOptions.Single(static option => option.Name == "outline");
        await WaitForGridRebuildAsync(vm);
        Rect2 bounds = Assert.Single(vm.RegularPads).Bounds;
        Assert.Equal(10, bounds.Width, 5);

        if (reset)
        {
            vm.LayerToggles.Single(static row => row.Name == "outline").IsSelected = false;
            vm.ResetAllDxfEditsCommand.Execute(null);
        }
        else
        {
            DxfEditChangeListViewModel changes = await OpenChangesAsync(vm, DxfEditChangeKind.Moved);
            changes.ApplySelectedEntryCommand.Execute(null);
        }

        await WaitForGridRebuildAsync(vm);
        Assert.Null(vm.SelectedBoundLayerOption.Name);
        Assert.Equal(40, Assert.Single(vm.RegularPads).Bounds.Width, 5);

        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Equal("outline", vm.SelectedBoundLayerOption.Name);
        Assert.Equal(!reset, vm.LayerToggles.Single(static row => row.Name == "outline").IsSelected);
        Assert.Equal(bounds, Assert.Single(vm.RegularPads).Bounds);
    }

    [AvaloniaFact]
    public async Task RestoreLayer_FromMovedRow_PreservesGeometryAndOtherMovesAndCanUndoAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        var firstId = Assert.Single(vm.CadPads, static pad => pad.Layer == "alpha").Id;
        var secondId = Assert.Single(vm.CadPads, static pad => pad.Layer == "beta").Id;
        await SelectCadPadsAsync(vm, [firstId]);
        vm.DxfEditRotationDegrees = 30m;
        vm.RotateSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        var rotated = Assert.Single(vm.CadPads, pad => pad.Id == firstId);
        await SelectCadPadsAsync(vm, [firstId]);
        vm.DxfEditTargetLayerName = "beta";
        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        await SelectCadPadsAsync(vm, [secondId]);
        vm.DxfEditTargetLayerName = "gamma";
        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        var changes = await OpenChangesAsync(vm, DxfEditChangeKind.Moved);
        changes.SelectEntryCommand.Execute(Assert.Single(changes.Rows, row => row.CadPadId == firstId));
        Assert.Equal(2, changes.MovedCount);
        await SelectCadPadsAsync(vm, [firstId]);

        changes.ApplySelectedEntryCommand.Execute(null);

        Assert.Equal($"DXF edit: restored CAD {firstId} to layer 'alpha'.", vm.StatusText);
        Assert.Empty(vm.SelectedCadPadIds);
        await WaitForGridRebuildAsync(vm);
        var restored = Assert.Single(vm.CadPads, pad => pad.Id == firstId);
        Assert.Equal("alpha", restored.Layer);
        Assert.Equal(rotated.Polygon.Vertices.ToArray(), restored.Polygon.Vertices.ToArray());
        Assert.Equal("gamma", Assert.Single(vm.CadPads, pad => pad.Id == secondId).Layer);
        Assert.Equal(1, vm.RelayeredCadPadCount);
        Assert.Equal(1, vm.RotatedCadPadCount);
        Assert.Equal(secondId, Assert.Single(changes.Rows).CadPadId);
        Assert.True(vm.LayerToggles.Single(static layer => layer.Name == "alpha").IsSelected);

        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        changes.RefreshCommand.Execute(null);

        var undone = Assert.Single(vm.CadPads, pad => pad.Id == firstId);
        Assert.Equal("beta", undone.Layer);
        Assert.Equal(rotated.Polygon.Vertices.ToArray(), undone.Polygon.Vertices.ToArray());
        Assert.Equal("gamma", Assert.Single(vm.CadPads, pad => pad.Id == secondId).Layer);
        Assert.Equal(2, changes.MovedCount);
    }

    [AvaloniaFact]
    public async Task RestoreLayer_FromHiddenMovedRow_RestoresLayerWithoutUnhidingPadAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        var firstId = Assert.Single(vm.CadPads, static pad => pad.Layer == "alpha").Id;
        var otherId = Assert.Single(vm.CadPads, static pad => pad.Layer == "beta").Id;
        await SelectCadPadsAsync(vm, [firstId]);
        vm.DxfEditTargetLayerName = "beta";
        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        await SelectCadPadsAsync(vm, [firstId]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        var changes = await OpenChangesAsync(vm, DxfEditChangeKind.Moved);
        var moved = Assert.Single(changes.Rows);
        Assert.Equal(firstId, moved.CadPadId);
        Assert.False(moved.CanFocus);
        Assert.False(changes.FocusSelectedEntryCommand.CanExecute(null));

        changes.ApplySelectedEntryCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Empty(changes.Rows);
        Assert.Equal(0, vm.RelayeredCadPadCount);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.Equal(otherId, Assert.Single(vm.CadPads).Id);
        changes.SetHiddenKindCommand.Execute(null);
        var hidden = Assert.Single(changes.Rows);
        Assert.Equal(firstId, hidden.CadPadId);
        Assert.Equal("Layer alpha", hidden.CurrentLayerText);
        Assert.Equal("Restore", hidden.ActionLabel);

        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        changes.RefreshCommand.Execute(null);
        changes.SetMovedKindCommand.Execute(null);

        Assert.Equal("Layer beta", Assert.Single(changes.Rows).CurrentLayerText);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.Equal(otherId, Assert.Single(vm.CadPads).Id);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RepairingTheReferenceCount_RebuildsTheGridWithAutomaticBoundsOffAsync(bool restore)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("cells", 0, 0, 20, 20), ("cells", 20, 0, 40, 20), ("signal", 1, 1, 9, 9), ("signal", 21, 1, 29, 9));
        var extra = vm.CadPads.First(pad => pad.Layer == "signal").Id;
        vm.ApplyCanvasSelection([extra], []);
        vm.DxfEditTargetLayerName = "cells";
        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        vm.UseAsReferenceLayer(vm.LayerToggles.Single(row => row.Name == "cells"));
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Empty(vm.RegularPads);

        if (restore)
        {
            var changes = await OpenChangesAsync(vm, DxfEditChangeKind.Moved);
            changes.SelectedEntry = Assert.Single(changes.Rows);
            changes.ApplySelectedEntryCommand.Execute(null);
        }
        else
        {
            vm.ApplyCanvasSelection([extra], []);
            vm.DxfEditTargetLayerName = "signal";
            vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        }

        await vm.WaitForGridRebuildIdleAsync();
        Assert.Null(vm.LayerToggles.Single(row => row.IsReference).ReferenceWarning);
        Assert.Equal(2, vm.RegularPads.Count);
    }

    private static async Task<DxfEditChangeListViewModel> OpenChangesAsync(
        FreeformHelperViewModel vm, DxfEditChangeKind kind)
    {
        DxfEditChangeListViewModel? opened = null;
        vm.OpenDxfEditChangeListAsync = changes =>
        {
            opened = changes;
            return Task.CompletedTask;
        };
        var command = kind switch
        {
            DxfEditChangeKind.Hidden => vm.OpenHiddenDxfEditChangeListCommand,
            DxfEditChangeKind.Moved => vm.OpenMovedDxfEditChangeListCommand,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        await command.ExecuteAsync(null);
        var result = Assert.IsType<DxfEditChangeListViewModel>(opened);
        Assert.Equal(kind, result.SelectedKind);
        return result;
    }
}
