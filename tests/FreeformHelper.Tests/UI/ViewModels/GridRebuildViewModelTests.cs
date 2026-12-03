// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class GridRebuildViewModelTests : FreeformHelperViewModelTestBase
{
    [AvaloniaFact]
    public async Task ScanOrderRebuild_FirstGridFitsOnceAndMissingDxfSourceClearsCanvasAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        var host = new TestCanvasHost();
        vm.CanvasHost = host;
        Assert.Empty(vm.RegularPads);
        var originalScanOrder = vm.SelectedScanOrder;

        vm.SelectedScanOrder = ScanOrder.RightToLeft_TopToBottom;
        await WaitForGridRebuildAsync(vm);

        Assert.NotEmpty(vm.RegularPads);
        Assert.Equal(1, host.FitToContentCount);
        Assert.True(host.InvalidateCount > 0);
        var regularId = vm.RegularPads[0].Index;
        vm.HighlightRegularPadGroup([regularId]);
        Assert.Equal(regularId, Assert.Single(vm.SelectedRegularPadIndices));
        Assert.Equal(regularId, Assert.Single(host.SelectedRegularIds));
        host.ResetCounters();

        vm.SelectedScanOrder = originalScanOrder;
        await WaitForGridRebuildAsync(vm);

        Assert.Equal(0, host.FitToContentCount);
        Assert.True(host.InvalidateCount > 0);
        Assert.Empty(vm.SelectedRegularPadIndices);
        Assert.Empty(host.SelectedRegularIds);
        vm.HighlightRegularPadGroup([vm.RegularPads[0].Index]);
        host.ResetCounters();

        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        await WaitForGridRebuildAsync(vm);

        Assert.Empty(vm.RegularPads);
        Assert.Empty(vm.SelectedRegularPadIndices);
        Assert.Empty(host.SelectedRegularIds);
        Assert.Equal("DXF not loaded; unable to use DXF layer regular source.", vm.StatusText);
        Assert.Equal("Load DXF first.\nThen select a regular source layer.", vm.CanvasHintText);
        Assert.True(host.InvalidateCount > 0);
        Assert.Equal(0, host.FitToContentCount);
    }

    [Fact]
    public async Task RebuildGrid_WhenDxfBoundsWithoutDxf_FallsBackToPanelAaAlignment()
    {
        var vm = new FreeformHelperViewModel
        {
            PanelBiasX = 12.5m,
            PanelBiasY = -3.75m,
            GridAlignmentMode = GridAlignmentMode.FromCadBounds,
            ActiveAreaWidth = 120m,
            ActiveAreaHeight = 80m,
        };

        await WaitForGridRebuildAsync(vm);

        Assert.Equal("Ready (DXF not loaded; using panel AA alignment).", vm.StatusText);
        Assert.NotEmpty(vm.RegularPads);
        Assert.Equal(12.5, vm.RegularPads.Min(p => p.Bounds.MinX), 3);
        Assert.Equal(-3.75, vm.RegularPads.Min(p => p.Bounds.MinY), 3);
    }


    [Fact]
    public void PitchSizeSummary_ListsDistinctGridWidthsAndHeights()
    {
        var vm = new FreeformHelperViewModel();

        var pads = new List<RegularPad>
        {
            CreateRectRegular(0, 0, 0, 0, 0, 10, 4),
            CreateRectRegular(0, 1, 1, 10, 0, 30, 4),
            CreateRectRegular(1, 0, 2, 0, 4, 10, 10),
            CreateRectRegular(1, 1, 3, 10, 4, 30, 10),
        };
        var pitchXEdges = new[] { 0.0, 10.0, 30.0 };
        var pitchYEdges = new[] { 0.0, 4.0, 10.0 };
        var grid = new RegularGrid(
            rows: 2,
            cols: 2,
            xEdges: pitchXEdges,
            yEdges: pitchYEdges,
            pads: pads);

        FreeformHelperViewModelPrivateAccess.Grid(vm) = grid;

        Assert.Equal("Pitch X: X1=10 mm, X2=20 mm", vm.PitchSizeXSummary);
        Assert.Equal("Pitch Y: Y1=4 mm, Y2=6 mm", vm.PitchSizeYSummary);
    }


    [Fact]
    public async Task RebuildGrid_RaisesPitchSizeSummaryPropertyChanged()
    {
        var vm = new FreeformHelperViewModel
        {
            ActiveAreaWidth = 120m,
            ActiveAreaHeight = 80m,
            XChannels = 4m,
            YChannels = 2m,
        };
        var changed = new System.Collections.Concurrent.ConcurrentQueue<string>();
        vm.PropertyChanged += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.PropertyName))
            {
                changed.Enqueue(e.PropertyName!);
            }
        };

        await WaitForGridRebuildAsync(vm);
        changed.Clear();
        vm.GridPaddingPercent += 5m;
        await WaitForGridRebuildAsync(vm);

        Assert.Contains(nameof(FreeformHelperViewModel.PitchSizeXSummary), changed);
        Assert.Contains(nameof(FreeformHelperViewModel.PitchSizeYSummary), changed);
        Assert.StartsWith("Pitch X: X1=", vm.PitchSizeXSummary, StringComparison.Ordinal);
        Assert.StartsWith("Pitch Y: Y1=", vm.PitchSizeYSummary, StringComparison.Ordinal);
    }
}
