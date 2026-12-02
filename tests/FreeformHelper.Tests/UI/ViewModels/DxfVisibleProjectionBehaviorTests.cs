// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfVisibleProjectionBehaviorTests
{
    private static readonly (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] _pads =
        [("beta", 20, 0, 38, 10), ("alpha", 0, 0, 18, 10),
         ("alpha", 0, 0, 18, 10), ("beta", 10, 0, 28, 10)];
    private static readonly int[] _visibleIds = [1, 3, 0];
    private static readonly int[] _restoredDuplicateIds = [1, 2, 3, 0];
    private static readonly int[] _betaIds = [3, 0];
    private static readonly int[] _reverseIds = [0, 3, 1];
    private static readonly int[] _manualHideIds = [3];

    [AvaloniaFact]
    public async Task HideRestoreAndDuplicateActions_PreserveTheVisibleSubsetAndIndexOrderAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await OpenAsync(files);
        Assert.Equal(_visibleIds, vm.CadPads.Select(static pad => pad.Id));
        Assert.Equal(1, vm.DuplicateCadPadCount);
        vm.ApplyCanvasSelection(_manualHideIds, Array.Empty<int>());

        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal<int>([1, 0], vm.CadPads.Select(static pad => pad.Id));
        Assert.Equal(1, vm.DeletedCadPadCount);
        vm.RestoreLastDeletedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(_visibleIds, vm.CadPads.Select(static pad => pad.Id));
        Assert.Equal(0, vm.DeletedCadPadCount);
        DxfEditChangeListViewModel? opened = null;
        vm.OpenDxfEditChangeListAsync = list =>
        {
            opened = list;
            return Task.CompletedTask;
        };
        await vm.OpenDuplicateDxfEditChangeListCommand.ExecuteAsync(null);
        var changes = Assert.IsType<DxfEditChangeListViewModel>(opened);
        changes.SelectedEntry = Assert.Single(changes.Rows);
        Assert.Equal(2, changes.SelectedEntry.CadPadId);

        changes.ApplySelectedEntryCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(_restoredDuplicateIds, vm.CadPads.Select(static pad => pad.Id));
        changes.ApplySelectedEntryCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(_visibleIds, vm.CadPads.Select(static pad => pad.Id));
    }

    [AvaloniaFact]
    public async Task LayerChanges_ReplaceCachedVisibilityAndKeepRestoredDuplicatesOnTheirLayerAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await OpenAsync(files);
        var initial = await ReadSimulationAsync(vm);
        Assert.Equal(_visibleIds, initial.CadPads.Select(static pad => pad.Id));
        vm.OpenDxfEditChangeListAsync = list =>
        {
            list.SelectedEntry = Assert.Single(list.Rows);
            list.ApplySelectedEntryCommand.Execute(null);
            return Task.CompletedTask;
        };
        await vm.OpenDuplicateDxfEditChangeListCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(_restoredDuplicateIds, vm.CadPads.Select(static pad => pad.Id));
        var alpha = vm.LayerToggles.Single(static toggle => toggle.Name == "alpha");

        vm.ApplyLayerSelection(alpha, soloSelect: false);
        var filtered = await ReadSimulationAsync(vm);

        Assert.Equal(_betaIds, vm.CadPads.Select(static pad => pad.Id));
        Assert.Equal(_betaIds, filtered.CadPads.Select(static pad => pad.Id));
        vm.SelectAllLayers();
        var restored = await ReadSimulationAsync(vm);
        Assert.Equal(_restoredDuplicateIds, restored.CadPads.Select(static pad => pad.Id));
    }

    [AvaloniaFact]
    public async Task SimulationReads_AcceptTheCacheUntilAnExplicitVisibilityRefreshAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await OpenAsync(files);
        var initial = await ReadSimulationAsync(vm);
        Assert.Equal(_visibleIds, initial.CadPads.Select(static pad => pad.Id));
        var toggles = vm.LayerToggles;
        var publishedPads = vm.CadPads;
        // Replacing the public collection does not invoke a layer-selection operation.
        vm.LayerToggles = new ObservableCollection<LayerToggle>(
            [new LayerToggle("alpha", false), new LayerToggle("beta", false)]);
        try
        {
            Assert.True(vm.AreNoCadLayersSelected);
            var first = await vm.CreateSimulationWorkspaceSessionAsync(true);
            var second = await vm.CreateSimulationWorkspaceSessionAsync(true);
            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.Equal(_visibleIds, first.CadPads.Select(static pad => pad.Id));
            Assert.Equal(_visibleIds, second.CadPads.Select(static pad => pad.Id));
            Assert.Same(publishedPads, vm.CadPads);
        }
        finally
        {
            vm.LayerToggles = toggles;
        }

        vm.DeselectAllLayers();
        Assert.Empty(vm.CadPads);
        Assert.Null(await vm.CreateSimulationWorkspaceSessionAsync(true));
    }

    [AvaloniaFact]
    public async Task ScanOrderChange_PublishesTheNewIndexedOrderForLaterCachedReadsAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await OpenAsync(files);
        var initial = await ReadSimulationAsync(vm);
        Assert.Equal(_visibleIds, initial.CadPads.Select(static pad => pad.Id));

        vm.SelectedScanOrder = ScanOrder.RightToLeft_TopToBottom;
        await vm.WaitForGridRebuildIdleAsync();
        var reordered = await ReadSimulationAsync(vm);

        Assert.Equal(_reverseIds, vm.CadPads.Select(static pad => pad.Id));
        Assert.Equal(_reverseIds, reordered.CadPads.Select(static pad => pad.Id));
        var cached = await vm.CreateSimulationWorkspaceSessionAsync(true);
        Assert.NotNull(cached);
        Assert.Equal(_reverseIds, cached.CadPads.Select(static pad => pad.Id));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyVisibility_DoesNotReadOldPadsAndCanBeRestoredAsync(bool hidePads)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new LoadingModeTestScope();
        var vm = await OpenAsync(files);
        var initial = await ReadSimulationAsync(vm);
        Assert.NotEmpty(initial.CadPads);
        if (hidePads)
        {
            vm.ApplyCanvasSelection(_visibleIds, Array.Empty<int>());
            vm.DeleteSelectedCadPadsCommand.Execute(null);
        }
        else
        {
            vm.DeselectAllLayers();
        }
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Empty(vm.CadPads);
        Assert.Null(await vm.CreateSimulationWorkspaceSessionAsync(false));
        Assert.Equal("Simulation: import DXF and build grid first.", vm.StatusText);
        if (hidePads)
        {
            vm.RestoreAllHiddenCadPadsCommand.Execute(null);
        }
        else
        {
            vm.SelectAllLayers();
        }
        var restored = await ReadSimulationAsync(vm);
        Assert.Equal(_visibleIds, restored.CadPads.Select(static pad => pad.Id));
    }

    private static async Task<FreeformHelperViewModel> OpenAsync(LoadingModeTestScope files)
    {
        var generated = FreeformHelperViewModelTests.CreateTempDxfFile(_pads);
        var path = files.PathFor("visible-projection.dxf");
        try
        {
            TestFiles.CopyOverwriting(generated, path);
        }
        finally
        {
            File.Delete(generated);
        }

        var vm = files.CreateViewModel();
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(path);
        vm.ActiveAreaWidth = 40;
        vm.ActiveAreaHeight = 10;
        vm.PanelBiasX = 0;
        vm.PanelBiasY = 0;
        vm.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        vm.GridPaddingPercent = 0;
        vm.SelectedScanOrder = ScanOrder.LeftToRight_TopToBottom;
        vm.RecalcBoundsOnLayerFilter = false;
        vm.NotchPreviewAutoPlayEnabled = false;
        vm.EnableV22 = true;
        vm.EnableV21 = false;
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = 4;
        cascade.YChannels = 1;
        await vm.WaitForGridRebuildIdleAsync();
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(4, vm.RegularPads.Count);
        return vm;
    }

    private static async Task<SimulationWorkspaceSession> ReadSimulationAsync(FreeformHelperViewModel vm)
    {
        await vm.WaitForGridRebuildIdleAsync();
        await vm.MatchCommand.ExecuteAsync(null);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        var session = await vm.CreateSimulationWorkspaceSessionAsync(true);
        Assert.NotNull(session);
        return session;
    }
}
