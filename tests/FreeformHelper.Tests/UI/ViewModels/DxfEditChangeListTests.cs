// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Nvt.Core.Avalonia.Icons;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfEditChangeListTests : FreeformHelperViewModelTestBase
{

    [Fact]
    public async Task RestoreHiddenCadPad_PreservesRemainingUndoBatches()
    {
        var vm = new FreeformHelperViewModel();
        var source = new[]
        {
            CreateRectCad(1, 0, 0, 10, 10),
            CreateRectCad(2, 12, 0, 22, 10),
        };

        FreeformHelperViewModelPrivateAccess.Cad(vm) = new CadPadSet(source);

        await SelectCadPadsAsync(vm, [1]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await SelectCadPadsAsync(vm, [2]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        Assert.Equal(2, vm.DeletedCadPadCount);

        FreeformHelperViewModelPrivateAccess.RestoreHiddenCadPad(vm, 2);
        Assert.Equal(1, vm.DeletedCadPadCount);

        vm.RestoreLastDeletedCadPadsCommand.Execute(null);

        Assert.Equal(0, vm.DeletedCadPadCount);
    }


    [Fact]
    public async Task DxfEditChangeList_ListsEveryChangeKindWithStableRowContent()
    {
        var path = CreateTempDxfFile(
            ("signal", 0, 0, 10, 10),
            ("signal", 0, 0, 10, 10),
            ("signal", 20, 0, 30, 10),
            ("signal", 40, 0, 50, 10),
            ("signal", 60, 0, 70, 10),
            ("signal", 80, 0, 90, 10),
            ("signal", 100, 0, 110, 10));
        try
        {
            var vm = new FreeformHelperViewModel { PickOpenDxfPathAsync = () => Task.FromResult<string?>(path) };
            await vm.OpenDxfCommand.ExecuteAsync(null);
            var ids = vm.CadPads.Select(static pad => pad.Id).OrderBy(static id => id).ToArray();
            vm.DxfEditTargetLayerName = "moved";
            await SelectCadPadsAsync(vm, [ids[1]]);
            vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
            vm.DxfEditRotationDegrees = 90m;
            await SelectCadPadsAsync(vm, [ids[2]]);
            vm.RotateSelectedCadPadsCommand.Execute(null);
            await SelectCadPadsAsync(vm, [ids[3], ids[4]]);
            vm.CombineSelectedCadPadsCommand.Execute(null);
            await SelectCadPadsAsync(vm, [ids[5]]);
            vm.DeleteSelectedCadPadsCommand.Execute(null);

            DxfEditChangeListViewModel? list = null;
            vm.OpenDxfEditChangeListAsync = viewModel =>
            {
                list = viewModel;
                return Task.CompletedTask;
            };
            await vm.OpenHiddenDxfEditChangeListCommand.ExecuteAsync(null);
            var changeList = Assert.IsType<DxfEditChangeListViewModel>(list);
            var lines = DescribeChangeListRows(changeList);

            var clearGroupHint = "Clear this merge group and restore its source pads.";
            Assert.Equal(
                [
                    $"Hidden|4|4|PAD_5|Hidden by merge|Layer signal|Group 1|Merge group 1 hides this source pad. Source pads: 2.|{NvtIcons.Remove}|Clear group|{clearGroupHint}|False|True",
                    $"Hidden|5|5|PAD_6|Hidden by merge|Layer signal|Group 1|Merge group 1 hides this source pad. Source pads: 2.|{NvtIcons.Remove}|Clear group|{clearGroupHint}|False|True",
                    $"Hidden|6|6|PAD_7|Hidden|Layer signal|Manual hide|Hidden manually from the current DXF edit session.|{NvtIcons.Undo}|Restore|Restore this hidden CAD pad.|False|True",
                    $"Duplicate|1|0|PAD_2|Auto-hidden duplicate|Layer signal · Canonical CAD 0|Canonical CAD 0|Exact same-layer duplicate of CAD 0 (PAD_1).|{NvtIcons.Undo}|Restore|Restore this duplicate CAD pad into the active working set.|True|True",
                    $"Combined|1500000000|1500000000|COMB_1500000000|Synthetic|Layer signal|Group 1 · 2 src|Merge group 1 output. Source pads: 2.|{NvtIcons.Remove}|Clear group|{clearGroupHint}|True|True",
                    $"Combined|1500000001|1500000001|COMB_1500000001|Synthetic|Layer signal|Group 1 · 2 src|Merge group 1 output. Source pads: 2.|{NvtIcons.Remove}|Clear group|{clearGroupHint}|True|True",
                    $"Moved|2|2|PAD_3|Moved|Layer moved|signal -> moved|Original layer: signal -> Current layer: moved.|{NvtIcons.Undo}|Restore layer|Move this CAD pad back to layer 'signal'.|True|True",
                    $"Rotated|3|3|PAD_4|Rotated|Layer signal|Geometry differs from DXF baseline|Polygon vertices were rotated relative to the imported DXF baseline. Restore resets this pad geometry only.|{NvtIcons.Undo}|Restore geometry|Restore this CAD pad geometry back to DXF baseline.|True|True",
                ],
                lines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static List<string> DescribeChangeListRows(DxfEditChangeListViewModel changeList)
    {
        var lines = new List<string>();
        foreach (var selectKind in new[]
        {
            changeList.SetHiddenKindCommand,
            changeList.SetDuplicateKindCommand,
            changeList.SetCombinedKindCommand,
            changeList.SetMovedKindCommand,
            changeList.SetRotatedKindCommand,
        })
        {
            selectKind.Execute(null);
            lines.AddRange(changeList.Rows.Select(static entry => string.Join(
                "|",
                entry.Kind,
                entry.CadPadId,
                entry.FocusCadPadId,
                entry.CadName,
                entry.StatusText,
                entry.CurrentLayerText,
                entry.ListDetailText,
                entry.DetailText,
                entry.ActionGlyph,
                entry.ActionLabel,
                entry.ActionHint,
                entry.CanFocus,
                entry.CanApply)));
        }

        return lines;
    }


    [Fact]
    public async Task OpenMovedAndRotatedDxfEditChangeListCommands_ShowFocusAndRefreshEditedPadsAsync()
    {
        var dxfPath = CreateTempDxfFile(("signal", 0, 0, 10, 20), ("signal", 20, 0, 30, 20));
        try
        {
            var vm = new FreeformHelperViewModel { PickOpenDxfPathAsync = () => Task.FromResult<string?>(dxfPath) };
            await vm.OpenDxfCommand.ExecuteAsync(null);
            var ids = vm.CadPads.OrderBy(static pad => pad.Id).Select(static pad => pad.Id).ToArray();
            Assert.Equal(2, ids.Length);
            vm.DxfEditTargetLayerName = "moved";
            await SelectCadPadsAsync(vm, [ids[0]]);
            vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
            vm.DxfEditRotationDegrees = 90m;
            await SelectCadPadsAsync(vm, [ids[1]]);
            vm.RotateSelectedCadPadsCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);
            var canvasHost = new TestCanvasHost();
            vm.CanvasHost = canvasHost;
            var openedLists = new List<DxfEditChangeListViewModel>();
            vm.OpenDxfEditChangeListAsync = list =>
            {
                openedLists.Add(list);
                return Task.CompletedTask;
            };

            await vm.OpenMovedDxfEditChangeListCommand.ExecuteAsync(null);

            var movedList = Assert.Single(openedLists);
            Assert.Equal(DxfEditChangeKind.Moved, movedList.SelectedKind);
            var movedEntry = Assert.Single(movedList.Rows);
            Assert.Equal(ids[0], movedEntry.CadPadId);
            movedList.FocusSelectedEntryCommand.Execute(null);
            Assert.Equal(ids[0], Assert.Single(vm.SelectedCadPadIds));
            Assert.Equal(ids[0], Assert.Single(canvasHost.SelectedCadIds));
            Assert.Equal(1, canvasHost.FocusWithMinZoomCount);

            await vm.OpenRotatedDxfEditChangeListCommand.ExecuteAsync(null);

            Assert.Equal(2, openedLists.Count);
            var rotatedList = openedLists[1];
            Assert.Equal(DxfEditChangeKind.Rotated, rotatedList.SelectedKind);
            var rotatedEntry = Assert.Single(rotatedList.Rows);
            Assert.Equal(ids[1], rotatedEntry.CadPadId);
            rotatedList.FocusSelectedEntryCommand.Execute(null);
            Assert.Equal(ids[1], Assert.Single(vm.SelectedCadPadIds));
            Assert.Equal(ids[1], Assert.Single(canvasHost.SelectedCadIds));
            Assert.Equal(2, canvasHost.FocusWithMinZoomCount);

            vm.UndoCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);
            rotatedList.RefreshCommand.Execute(null);
            movedList.RefreshCommand.Execute(null);
            Assert.Empty(rotatedList.Rows);
            Assert.Null(rotatedList.SelectedEntry);
            Assert.False(rotatedList.FocusSelectedEntryCommand.CanExecute(null));
            Assert.Equal(ids[0], Assert.Single(movedList.Rows).CadPadId);

            vm.UndoCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);
            movedList.RefreshCommand.Execute(null);
            Assert.Empty(movedList.Rows);
            Assert.Null(movedList.SelectedEntry);
        }
        finally
        {
            File.Delete(dxfPath);
        }
    }

    [Fact]
    public async Task DxfEditChangeListApply_OnCombinedRow_ClearsWholeCombineGroup()
    {
        var vm = new FreeformHelperViewModel();
        var source = new[]
        {
            CreateRectCad(1, 0, 0, 10, 10),
            CreateRectCad(2, 30, 0, 40, 10),
        };

        FreeformHelperViewModelPrivateAccess.Cad(vm) = new CadPadSet(source);
        FreeformHelperViewModelPrivateAccess.ResetDxfEditBaseline(vm, new CadPadSet(source));
        await SelectCadPadsAsync(vm, _pairCadSelection);
        vm.CombineSelectedCadPadsCommand.Execute(null);

        Assert.Equal(2, vm.CombinedCadPadCount);

        var entries = (List<DxfEditChangeListEntry>)FreeformHelperViewModelPrivateAccess.BuildDxfEditChangeEntries(vm)!;
        var combinedEntry = Assert.Single(entries.Where(entry => entry.Kind == DxfEditChangeKind.Combined).Take(1));
        FreeformHelperViewModelPrivateAccess.ApplyDxfEditChangeEntry(vm, combinedEntry);

        Assert.Equal(0, vm.CombinedCadPadCount);
        Assert.Equal(0, vm.DeletedCadPadCount);
    }


    [Fact]
    public async Task DxfEditChangeListApply_OnRotatedRow_RestoresGeometry()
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
        Assert.Equal(1, vm.RotatedCadPadCount);

        var entries = Assert.IsType<List<DxfEditChangeListEntry>>(FreeformHelperViewModelPrivateAccess.BuildDxfEditChangeEntries(vm));
        var rotatedEntry = Assert.Single(entries, entry => entry.Kind == DxfEditChangeKind.Rotated);
        FreeformHelperViewModelPrivateAccess.ApplyDxfEditChangeEntry(vm, rotatedEntry);

        Assert.Equal(0, vm.RotatedCadPadCount);
        var restoredPad = Assert.Single(GetCurrentCadPadSet(vm).Pads);
        Assert.Equal(source[0].Bounds.MinX, restoredPad.Bounds.MinX, 6);
        Assert.Equal(source[0].Bounds.MinY, restoredPad.Bounds.MinY, 6);
        Assert.Equal(source[0].Bounds.MaxX, restoredPad.Bounds.MaxX, 6);
        Assert.Equal(source[0].Bounds.MaxY, restoredPad.Bounds.MaxY, 6);
    }
}
