// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class CadOutputDiffOffsetTests : FreeformHelperViewModelTestBase
{
    private static readonly int[] _selectedCad23 = [2, 3];
    private static readonly double[] _shiftGridXEdges = [0d, 10d, 20d, 30d];
    private static readonly double[] _shiftGridYEdges = [0d, 10d];
    private static readonly (int CadPadId, int RegularPadId)[] _shiftVisibleCadMatches =
    [
        (1, 100),
        (2, 101),
        (3, 102),
    ];

    private static void InitializeVisibleCadIndexing(FreeformHelperViewModel vm, IReadOnlyList<CadPad> source, RegularGrid grid)
    {
        var cad = new CadPadSet(source);

        FreeformHelperViewModelPrivateAccess.Cad(vm) = cad;
        FreeformHelperViewModelPrivateAccess.Grid(vm) = grid;
        vm.CadPads = new System.Collections.ObjectModel.ObservableCollection<CadPad>(source);

        var projectFile = Assert.IsType<ProjectFile>(FreeformHelperViewModelPrivateAccess.ProjectFile(vm));
        projectFile.Settings.Grid.XChannels = grid.Cols;
        projectFile.Settings.Grid.YChannels = grid.Rows;
        projectFile.Settings.Grid.ActiveAreaWidth = grid.XEdges[^1] - grid.XEdges[0];
        projectFile.Settings.Grid.ActiveAreaHeight = grid.YEdges[^1] - grid.YEdges[0];
    }

    private static RegularPad CreateRegularPad(int regularPadId, int row, int col, double minX, double minY, double maxX, double maxY, int diffIndex)
        => TestGeometryFactory.CreateRegularPad(row, col, regularPadId, minX, minY, maxX, maxY, diffIndex);


    [Fact]
    public async Task OffsetSelectedCadOutputFwDiffIndicesCommand_ShiftsSelectedVisibleCadDiffsAndCanUndo()
    {
        var vm = new FreeformHelperViewModel();
        var source = new[]
        {
            CreateCad(1, "signal", 0, 0, 10, 10),
            CreateCad(2, "signal", 10, 0, 20, 10),
            CreateCad(3, "signal", 20, 0, 30, 10),
        };
        var grid = new RegularGrid(
            rows: 1,
            cols: 3,
            xEdges: _shiftGridXEdges,
            yEdges: _shiftGridYEdges,
            pads: new[]
            {
                CreateRegularPad(100, row: 0, col: 0, minX: 0, minY: 0, maxX: 10, maxY: 10, diffIndex: 10),
                CreateRegularPad(101, row: 0, col: 1, minX: 10, minY: 0, maxX: 20, maxY: 10, diffIndex: 11),
                CreateRegularPad(102, row: 0, col: 2, minX: 20, minY: 0, maxX: 30, maxY: 10, diffIndex: 12),
            });

        InitializeVisibleCadIndexing(vm, source, grid);
        SetPadMatchResults(vm, _shiftVisibleCadMatches);

        FreeformHelperViewModelPrivateAccess.UpdateCadOutputFwDiffIndexing(vm, source);

        await SelectCadPadsAsync(vm, _selectedCad23);
        vm.Step4Index.ShiftDelta = 1m;

        vm.OffsetSelectedCadOutputFwDiffIndicesCommand.Execute(null);

        var projectFile = FreeformHelperViewModelPrivateAccess.ProjectFile(vm);
        Assert.Equal(12, projectFile.CadOutputFwDiffIndexOverrides[2]);
        Assert.Equal(13, projectFile.CadOutputFwDiffIndexOverrides[3]);
        Assert.Equal("Shifted 2 CAD pad(s) by 1. Range 11-12 -> 12-13.", vm.StatusText);

        var cadOutputFwDiffByCad = vm.CadIndexMaps.OutputFwDiffIndexByCadId;
        Assert.Equal(10, cadOutputFwDiffByCad[1]);
        Assert.Equal(12, cadOutputFwDiffByCad[2]);
        Assert.Equal(13, cadOutputFwDiffByCad[3]);

        vm.UndoCommand.Execute(null);

        Assert.Empty(projectFile.CadOutputFwDiffIndexOverrides);
        cadOutputFwDiffByCad = vm.CadIndexMaps.OutputFwDiffIndexByCadId;
        Assert.Equal(10, cadOutputFwDiffByCad[1]);
        Assert.Equal(11, cadOutputFwDiffByCad[2]);
        Assert.Equal(12, cadOutputFwDiffByCad[3]);
    }
}
