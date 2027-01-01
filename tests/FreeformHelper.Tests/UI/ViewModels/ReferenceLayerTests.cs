// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ReferenceLayerTests
{
    [AvaloniaFact]
    public async Task SwitchingToAHiddenSource_RefiltersBothLayersBeforeTheGridRebuild()
    {
        using var files = new DxfEditingBehaviorTestScope();
        var vm = await OpenAsync(files);
        var sensor = vm.LayerToggles.Single(static row => row.Name == "sensor");
        sensor.IsSelected = false;
        Assert.Empty(vm.CadPads);

        vm.UseAsReferenceLayer(sensor);

        Assert.Equal("sensor", vm.SelectedRegularSourceLayerOption.Name);
        Assert.True(sensor.IsReference);
        Assert.Null(vm.DxfWorkspace.VisibleReferencePads);
        Assert.Equal("reference", Assert.Single(vm.CadPads).Layer);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(6, Assert.Single(vm.RegularPads).Bounds.Width, 5);

        vm.RegularSourceMode = RegularSourceMode.GeneratedGrid;
        Assert.False(sensor.IsReference);
        Assert.Equal("reference", Assert.Single(vm.CadPads).Layer);
        await vm.WaitForGridRebuildIdleAsync();
    }

    [AvaloniaFact]
    public async Task ReferenceSelection_ShowsGeometryWithoutIndexNotchOrMixedMerge()
    {
        using var files = new DxfEditingBehaviorTestScope();
        var vm = await OpenAsync(files);
        var pad = Assert.Single(vm.DxfWorkspace.ReferencePads.Values);
        var sensor = Assert.Single(vm.CadPads);
        var opened = false;
        vm.OpenNotchDetailAsync = _ => { opened = true; return Task.CompletedTask; };

        vm.ApplyCanvasSelection([pad.Id], []);
        vm.SetCadOutputFwDiffIndexOverride(pad.Id, 1);
        await vm.ShowNotchDetailCommand.ExecuteAsync(null);

        Assert.Empty(vm.SelectedCadPadIds);
        Assert.Same(pad, vm.SelectionSummaryResult.ReferencePad);
        Assert.Equal("Selected: CAD 0 · Reference 1", vm.SelectionSummaryResult.HeaderText);
        Assert.False(vm.TryGetCadOutputFwDiffIndex(pad.Id, out _));
        Assert.Null(vm.GetCadOutputFwDiffIndexOverride(pad.Id));
        Assert.False(opened);
        Assert.Null(vm.NotchCacheForTests.LastGeneratedTable);

        vm.ApplyCanvasSelection([sensor.Id, pad.Id], []);
        Assert.Equal(sensor.Id, Assert.Single(vm.SelectedCadPadIds));
        Assert.Equal("Selected: CAD 1 · Reference 1", vm.SelectionSummaryResult.HeaderText);
        Assert.Null(vm.SelectionSummaryResult.ReferencePad);
        Assert.Equal("2 pads selected", vm.PadInspectorSelectionSummaryText);
        vm.CombineSelectedCadPadsCommand.Execute(null);
        Assert.False(vm.HasCombinedCadPads);
        Assert.Equal(0, vm.DeletedCadPadCount);
    }

    /// <summary>Turning the eye off leaves only visible pads selected for the next edit.</summary>
    [AvaloniaFact]
    public async Task ReferenceEyeOff_RemovesOnlyReferencePadsBeforeHideSelectedAsync()
    {
        using var files = new DxfEditingBehaviorTestScope();
        FreeformHelperViewModel vm = await OpenAsync(files);
        await vm.MatchCommand.ExecuteAsync(null);
        var matches = vm.MatchLinksForCanvas;
        Assert.NotEmpty(matches);
        var grid = vm.RegularPads;
        int regular = Assert.Single(grid).RegularPadId;
        int reference = Assert.Single(vm.DxfWorkspace.ReferencePads.Keys);
        int sensor = Assert.Single(vm.CadPads).Id;
        var canvas = new SelectionLayerCanvasProbe();
        vm.CanvasHost = canvas;
        canvas.SetSelection([sensor, reference], [regular]);
        vm.ApplyCanvasSelection([sensor, reference], [regular]);

        vm.LayerToggles.Single(static row => row.IsReference).IsSelected = false;

        Assert.Same(matches, vm.MatchLinksForCanvas);
        Assert.Same(grid, vm.RegularPads);
        Assert.Equal(sensor, Assert.Single(canvas.SelectedCadIds));
        Assert.Equal(regular, Assert.Single(canvas.SelectedRegularIds));
        Assert.Equal(regular, Assert.Single(vm.SelectedRegularPadIndices));
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.Equal(reference, Assert.Single(vm.DxfWorkspace.ReferencePads.Keys));
    }

    /// <summary>Focus follows the visible reference geometry without adding a sensor selection.</summary>
    [AvaloniaFact]
    public async Task RotatedEditFocus_SelectsAndZoomsToVisibleReferencePadAsync()
    {
        using var files = new DxfEditingBehaviorTestScope();
        FreeformHelperViewModel vm = await OpenAsync(files);
        int id = Assert.Single(vm.DxfWorkspace.ReferencePads.Keys);
        vm.ApplyCanvasSelection([id], []);
        vm.DxfEditRotationDegrees = 90;
        vm.RotateSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        vm.ApplyCanvasSelection([], []);
        var canvas = new SelectionLayerCanvasProbe();
        vm.CanvasHost = canvas;
        vm.OpenDxfEditChangeListAsync = list =>
        {
            list.FocusSelectedEntryCommand.Execute(null);
            return Task.CompletedTask;
        };

        await vm.OpenRotatedDxfEditChangeListCommand.ExecuteAsync(null);

        Assert.Equal(id, Assert.Single(canvas.SelectedCadIds));
        Assert.Equal(1, canvas.FocusWithMinZoomCount);
        Assert.Equal(id, vm.SelectionSummaryResult.ReferencePad?.Id);
        Assert.Empty(vm.SelectedCadPadIds);
    }

    [AvaloniaFact]
    public async Task RotatingThenDeletingAReferencePad_RebuildsTheGridAndUpdatesTheCountWarning()
    {
        using var files = new DxfEditingBehaviorTestScope();
        var vm = await OpenAsync(files);
        var row = vm.LayerToggles.Single(static item => item.IsReference);
        var id = Assert.Single(vm.DxfWorkspace.ReferencePads.Keys);
        vm.ApplyCanvasSelection([id], []);
        vm.DxfEditRotationDegrees = 90;
        vm.RotateSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(8, Assert.Single(vm.RegularPads).Bounds.Width, 5);

        vm.ApplyCanvasSelection([id], []);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Empty(vm.RegularPads);
        Assert.Equal("Needs 1 pads, has 0", row.ReferenceWarning);
        Assert.Empty(vm.DxfWorkspace.ReferencePads);
        vm.RestoreLastDeletedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Null(row.ReferenceWarning);
        Assert.Single(vm.RegularPads);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReplacingLayers_ClearsThePublishedReferenceWhenAbsentOrHidden(bool replaceDxf)
    {
        using var files = new DxfEditingBehaviorTestScope();
        var vm = await OpenAsync(files);
        var workspace = vm.DxfWorkspace;
        var visible = workspace.VisibleReferencePads;
        Assert.NotNull(visible);
        workspace.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(workspace.VisibleReferencePads))
            {
                visible = workspace.VisibleReferencePads;
            }
        };

        if (replaceDxf)
        {
            await files.OpenAsync(vm, ("other", 0, 0, 12, 12));
            Assert.Equal("other", Assert.Single(vm.CadPads).Layer);
        }
        else
        {
            vm.LayerToggles.Single(row => row.IsReference).IsSelected = false;
            vm.ApplyCanvasSelection([Assert.Single(vm.CadPads).Id], []);
            vm.DxfEditNewLayerName = "moved";
            vm.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);
            await vm.WaitForGridRebuildIdleAsync();
            Assert.Equal("moved", Assert.Single(vm.CadPads).Layer);
            Assert.False(vm.LayerToggles.Single(row => row.IsReference).IsSelected);
        }

        Assert.Null(visible);
    }

    /// <summary>A blocked restore preserves the grid and the batches for a later valid restore.</summary>
    [AvaloniaFact]
    public async Task RestoringExtraReferencePad_PreservesReadyGridAndRestoreHistoryAsync()
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("cells", 0, 0, 20, 20), ("cells", 20, 0, 40, 20), ("cells", 40, 0, 60, 20), ("signal", 1, 1, 9, 9));
        int extra = Assert.Single(vm.CadPads, static pad => pad.Bounds.MinX == 40).Id;
        vm.UseAsReferenceLayer(vm.LayerToggles.Single(static row => row.Name == "cells"));
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Empty(vm.RegularPads);
        vm.ApplyCanvasSelection([extra], []);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(2, vm.RegularPads.Count);
        vm.ApplyCanvasSelection([Assert.Single(vm.CadPads).Id], []);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();

        vm.RestoreAllHiddenCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Contains("needs 2 pads and would have 3", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal(2, vm.DeletedCadPadCount);
        Assert.Equal(2, vm.RegularPads.Count);
        vm.RestoreLastDeletedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal("signal", Assert.Single(vm.CadPads).Layer);
        vm.RestoreLastDeletedCadPadsCommand.Execute(null);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.Equal(2, vm.RegularPads.Count);

        vm.RegularSourceMode = RegularSourceMode.GeneratedGrid;
        await vm.WaitForGridRebuildIdleAsync();
        vm.RestoreLastDeletedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(0, vm.DeletedCadPadCount);
        Assert.Contains(vm.CadPads, pad => pad.Id == extra);
    }

    [AvaloniaFact]
    public async Task RejectedReferenceMove_KeepsTheProposedLayerName()
    {
        using var files = new DxfEditingBehaviorTestScope();
        var vm = await OpenAsync(files);
        var id = Assert.Single(vm.DxfWorkspace.ReferencePads.Keys);
        vm.ApplyCanvasSelection([id], []);
        vm.DxfEditNewLayerName = "spare";

        vm.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);

        Assert.Contains("would have 0", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal("spare", vm.DxfEditNewLayerName);
        Assert.Equal(id, Assert.Single(vm.DxfWorkspace.ReferencePads.Keys));
    }

    [AvaloniaFact]
    public async Task NotchExport_CountsOnlySensorsOnOpenAndDuringInspection()
    {
        using var files = new DxfEditingBehaviorTestScope();
        var vm = await OpenAsync(files);
        await using var fixture = new NotchExportSelectionInteractionFixture(vm);
        await HeadlessUiPump.FlushQueueAsync();
        await vm.WaitForGridRebuildIdleAsync();
        var reference = Assert.Single(vm.DxfWorkspace.ReferencePads.Keys);
        var sensor = Assert.Single(vm.CadPads).Id;
        vm.ApplyCanvasSelection([sensor, reference], []);

        var result = fixture.OpenAsync();
        await HeadlessUiPump.WaitUntilAsync(() => fixture.Owner.OwnedWindows.Count > 0, "Selection window did not open.");
        var window = fixture.Window;
        var selection = fixture.Selection;
        var initial = selection.WorkspaceSelectionSummaryText;
        selection.HidePanelForInspectCommand.Execute(null);
        vm.ApplyCanvasSelection([reference], []);
        var inspected = selection.WorkspaceSelectionSummaryText;
        window.Close();
        await result.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal("0 linked row(s) · CAD 1 · REG 0", initial);
        Assert.Equal("0 linked row(s) · CAD 0 · REG 0", inspected);
    }

    [AvaloniaFact]
    public async Task UndoingAMoveIntoTheReferenceLayer_LeavesThePadInOneListOnly()
    {
        using var files = new DxfEditingBehaviorTestScope();
        var vm = files.CreateViewModel();
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = cascade.YChannels = 1;
        await files.OpenAsync(
            vm, ("reference", 0, 0, 10, 8), ("reference", 20, 0, 24, 4), ("sensor", 2, 2, 8, 6), ("sensor", 30, 2, 34, 6));
        // Two pads for one channel: the count is already wrong, so moving a pad in is not refused.
        vm.UseAsReferenceLayer(vm.LayerToggles.Single(static row => row.Name == "reference"));
        await vm.WaitForGridRebuildIdleAsync();
        var moved = vm.CadPads[0].Id;
        vm.ApplyCanvasSelection([moved], []);
        vm.DxfEditTargetLayerName = "reference";
        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Contains(moved, vm.DxfWorkspace.ReferencePads.Keys);

        vm.UndoCommand.Execute(null);

        // The canvas can draw before the grid rebuild ends, so both lists must already agree here.
        Assert.Contains(vm.CadPads, pad => pad.Id == moved);
        Assert.DoesNotContain(moved, vm.DxfWorkspace.ReferencePads.Keys);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(2, vm.DxfWorkspace.ReferencePads.Count);
    }

    private static async Task<FreeformHelperViewModel> OpenAsync(DxfEditingBehaviorTestScope files)
    {
        var vm = files.CreateViewModel();
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = cascade.YChannels = 1;
        await files.OpenAsync(vm, ("reference", 0, 0, 10, 8), ("sensor", 2, 2, 8, 6));
        vm.UseAsReferenceLayer(vm.LayerToggles.Single(static row => row.Name == "reference"));
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(10, Assert.Single(vm.RegularPads).Bounds.Width, 5);
        return vm;
    }
}
