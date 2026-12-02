// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SizingSelectionLayoutCharacterizationTests
{
    private static readonly int[] _fallbackChannels = [8, 8, 8];
    private static readonly int[] _allocatedChannels = [3, 3, 2];
    private static readonly int[] _partialXChannels = [1, 7, 7];
    private static readonly int[] _partialYChannels = [4, 1, 9];
    private static readonly int[] _icIndices = [1, 2, 3];
    private static readonly int[] _parsedIndices = [1, 3, 4];

    [Fact]
    public void ApplySizing_NegativeCadPadding_KeepsItsTargetDifferentFromGridBuilder()
    {
        var settings = new GridSettings
        {
            XChannels = 2,
            YChannels = 2,
            BoundsPaddingRatio = -0.1,
            WidthScope = WidthAdjustmentScope.ColumnGlobal,
            HeightScope = HeightAdjustmentScope.RowGlobal,
        };
        var cad = new CadPadSet([TestGeometryFactory.CreateCadPad(1, "Copper", 0, 0, 20, 10)]);

        var result = ManualSizingService.ApplySizing(
            settings, GridAlignmentMode.FromCadBounds, cad, rows: [0], cols: [0], width: 6, height: 3);
        var built = RegularGridBuilder.BuildFromCadBounds(cad, settings);

        Assert.True(result.Success);
        Assert.Equal(16, settings.ColumnWidths.Sum(), 6);
        Assert.Equal(8, settings.RowHeights.Sum(), 6);
        Assert.Equal(20, built.Bounds.Width, 6);
        Assert.Equal(10, built.Bounds.Height, 6);
    }

    [Fact]
    public void ApplySizing_UnsetCell_KeepsZeroWhileGridBuilderFillsUnsetSizes()
    {
        var settings = new GridSettings
        {
            XChannels = 3,
            YChannels = 1,
            ActiveAreaWidth = 100,
            ActiveAreaHeight = 10,
            ColumnWidths = [20, 0, 40],
            WidthScope = WidthAdjustmentScope.ColumnGlobal,
            HeightScope = HeightAdjustmentScope.RowGlobal,
        };

        var result = ManualSizingService.ApplySizing(
            settings, GridAlignmentMode.FromPanelAa, null, rows: [0], cols: [0], width: 20, height: null);
        var built = RegularGridBuilder.BuildFromSettings(settings);

        Assert.True(result.Success);
        Assert.Equal(0, settings.ColumnWidths[1]);
        Assert.Equal(80, settings.ColumnWidths[2]);
        Assert.Equal(100.0 / 3, built.GetPad(0, 1).Bounds.Width, 6);
    }

    [Fact]
    public void Build_MissingChannels_UsesPerIcFallbackWhileAllocationPartitionsTheTotal()
    {
        var settings = new GridSettings { CascadeNum = 3, XChannels = 8, YChannels = 4 };

        var layout = CascadeIcLayoutService.Build(
            settings.CascadeNum, settings.XChannels, settings.YChannels, null, null);
        var allocation = GridIcChannelAllocationService.ResolvePerIcColumns(settings);

        Assert.Equal(_fallbackChannels, layout.PerIcXChannels);
        Assert.Equal(24, layout.TotalXChannels);
        Assert.Equal(_allocatedChannels, allocation);
    }

    [Fact]
    public void Build_PartialAndExcessChannels_ClampsThenRepeatsOrTruncates()
    {
        var layout = CascadeIcLayoutService.Build(3, 20, 10, [0, 7], [4, -2, 9, 8]);

        Assert.Equal(_partialXChannels, layout.PerIcXChannels);
        Assert.Equal(_partialYChannels, layout.PerIcYChannels);
        Assert.Equal(_icIndices, layout.Rows.Select(row => row.IcIndex));
        Assert.Equal(15, layout.TotalXChannels);
        Assert.Equal(9, layout.TotalYChannels);
    }

    [Fact]
    public void Build_NonPositiveCountAndFallbacks_KeepsOneChannelOnOneIc()
    {
        var layout = CascadeIcLayoutService.Build(0, -2, 0, null, null);

        Assert.Equal(new CascadeIcLayoutRow(1, 1, 1), Assert.Single(layout.Rows));
    }

    [Fact]
    public void EmptyLayout_HasNoColumnsAndOneRow()
    {
        var layout = new CascadeIcLayout([]);

        Assert.Equal(0, layout.TotalXChannels);
        Assert.Equal(1, layout.TotalYChannels);
        Assert.Empty(layout.PerIcXChannels);
        Assert.Empty(layout.PerIcYChannels);
    }

    [Fact]
    public void Compute_NearEqualWidths_UsesExtremeMidpointAndMeasuresHeightIndependently()
    {
        var grid = new RegularGrid(1, 3, [], [],
        [
            TestGeometryFactory.CreateRegularPad(0, 0, 0, 0, 0, 2, 3),
            TestGeometryFactory.CreateRegularPad(0, 1, 1, 0, 0, 2.00002, 3.0002),
            TestGeometryFactory.CreateRegularPad(0, 2, 2, 0, 0, 2.00008, 3),
        ]);

        var summary = SelectionSummaryUseCase.Compute(grid, [], [0, 1, 2]);

        Assert.False(summary.WidthMixed);
        Assert.Equal(2.00004m, summary.PendingWidth, 8);
        Assert.True(summary.HeightMixed);
        Assert.Equal(0m, summary.PendingHeight);
    }

    [Theory]
    [InlineData(-2, 4, 3)]
    [InlineData(6, 4, 0)]
    [InlineData(2, 0, 2)]
    [InlineData(2, -1, 2)]
    [InlineData(1, 4, 2)]
    public void RowConversion_ReversesAndClampsOnlyWhenRowsExist(int row, int count, int expected)
    {
        Assert.Equal(expected, ManualSizingService.ToDisplayRow(row, count));
        Assert.Equal(expected, ManualSizingService.ToActualRow(row, count));
    }

    [Fact]
    public void TryParseIndexRange_OutOfBoundsRange_PreservesIndicesBeforeTheFailure()
    {
        var success = ManualSizingService.TryParseIndexRange("1,3-5", 0, 4, out var indices, out var error);

        Assert.False(success);
        Assert.Equal(_parsedIndices, indices);
        Assert.Equal("Index 5 in range '3-5' is out of bounds (0-4).", error);
    }
}
