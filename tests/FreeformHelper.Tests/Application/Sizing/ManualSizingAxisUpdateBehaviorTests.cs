using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class ManualSizingAxisUpdateBehaviorTests
{
    private static readonly double[] _initialSizes = [20, 30, 50];
    private static readonly double[] _redistributedSizes = [20, 40, 40];
    private static readonly double[] _zeroSizes = [0, 0, 0];
    private static readonly bool[] _fixedFirst = [true, false, false];
    private static readonly bool[] _fixedFirstAndSecond = [true, true, false];
    private static readonly bool[] _allAutomatic = [false, false, false];
    private static readonly int[] _firstIndex = [0];
    private static readonly int[] _secondIndex = [1];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyThenResetPreservesFixedSiblingAndEquallyRedistributesReleasedSizes(bool local)
    {
        var grid = CreateGrid(local);

        var applied = ManualSizingService.ApplySizing(grid, GridAlignmentMode.FromPanelAa, cad: null,
            rows: _secondIndex, cols: _secondIndex, width: 30, height: 30);

        Assert.True(applied.Success);
        Assert.Null(applied.Error);
        Assert.Equal(_initialSizes, local ? grid.RowWidthOverrides[1] : grid.ColumnWidths);
        Assert.Equal(_initialSizes, local ? grid.ColumnHeightOverrides[1] : grid.RowHeights);
        Assert.Equal(_fixedFirstAndSecond, local ? grid.RowWidthOverrideFlags[1] : grid.ColumnOverrides);
        Assert.Equal(_fixedFirstAndSecond, local ? grid.ColumnHeightOverrideFlags[1] : grid.RowOverrides);

        var reset = ManualSizingService.ResetSizing(grid, GridAlignmentMode.FromPanelAa, cad: null,
            rows: _secondIndex, cols: _secondIndex);

        Assert.True(reset.Success);
        Assert.Null(reset.Error);
        Assert.Equal(_redistributedSizes, local ? grid.RowWidthOverrides[1] : grid.ColumnWidths);
        Assert.Equal(_redistributedSizes, local ? grid.ColumnHeightOverrides[1] : grid.RowHeights);
        Assert.Equal(_fixedFirst, local ? grid.RowWidthOverrideFlags[1] : grid.ColumnOverrides);
        Assert.Equal(_fixedFirst, local ? grid.ColumnHeightOverrideFlags[1] : grid.RowOverrides);
        if (local)
        {
            Assert.Equal(_initialSizes, grid.ColumnWidths);
            Assert.Equal(_initialSizes, grid.RowHeights);
            Assert.Equal(_initialSizes, grid.RowWidthOverrides[0]);
            Assert.Equal(_initialSizes, grid.ColumnHeightOverrides[0]);
        }

        ManualSizingService.RestoreSnapshot(grid, reset.Snapshot);
        Assert.Equal(_initialSizes, local ? grid.RowWidthOverrides[1] : grid.ColumnWidths);
        Assert.Equal(_initialSizes, local ? grid.ColumnHeightOverrides[1] : grid.RowHeights);
        Assert.Equal(_fixedFirstAndSecond, local ? grid.RowWidthOverrideFlags[1] : grid.ColumnOverrides);
        Assert.Equal(_fixedFirstAndSecond, local ? grid.ColumnHeightOverrideFlags[1] : grid.RowOverrides);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResetLastLocalOverrideReturnsToGlobalSizesIncludingGlobalFixedCells(bool width)
    {
        var grid = CreateGrid(local: true);
        var result = ManualSizingService.ResetSizing(grid, GridAlignmentMode.FromPanelAa, cad: null,
            rows: width ? _secondIndex : _firstIndex, cols: width ? _firstIndex : _secondIndex);

        Assert.True(result.Success);
        Assert.Null(result.Error);
        Assert.Equal(_zeroSizes, width ? grid.RowWidthOverrides[1] : grid.ColumnHeightOverrides[1]);
        Assert.Equal(_allAutomatic, width ? grid.RowWidthOverrideFlags[1] : grid.ColumnHeightOverrideFlags[1]);
        Assert.Equal(_initialSizes, width
            ? RegularGridBuilder.GetRowWidths(grid, 1, 3)
            : RegularGridBuilder.GetColumnHeights(grid, 1, 3));
        Assert.Equal(_initialSizes, grid.ColumnWidths);
        Assert.Equal(_initialSizes, grid.RowHeights);
        Assert.Equal(_fixedFirst, grid.ColumnOverrides);
        Assert.Equal(_fixedFirst, grid.RowOverrides);
    }

    private static GridSettings CreateGrid(bool local)
    {
        return new GridSettings
        {
            XChannels = 3,
            YChannels = 3,
            ActiveAreaWidth = 100,
            ActiveAreaHeight = 100,
            ColumnWidths = _initialSizes.ToList(),
            RowHeights = _initialSizes.ToList(),
            ColumnOverrides = _fixedFirst.ToList(),
            RowOverrides = _fixedFirst.ToList(),
            WidthScope = local ? WidthAdjustmentScope.RowLocal : WidthAdjustmentScope.ColumnGlobal,
            HeightScope = local ? HeightAdjustmentScope.ColumnLocal : HeightAdjustmentScope.RowGlobal,
            RowWidthOverrides = Enumerable.Range(0, 3).Select(_ => _initialSizes.ToList()).ToList(),
            ColumnHeightOverrides = Enumerable.Range(0, 3).Select(_ => _initialSizes.ToList()).ToList(),
            RowWidthOverrideFlags = Enumerable.Range(0, 3).Select(_ => _fixedFirst.ToList()).ToList(),
            ColumnHeightOverrideFlags = Enumerable.Range(0, 3).Select(_ => _fixedFirst.ToList()).ToList(),
        };
    }
}
