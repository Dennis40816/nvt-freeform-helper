// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LayerSelectionBatchEffectsBehaviorTests
{
    [AvaloniaTheory]
    [InlineData(ScanOrder.LeftToRight_TopToBottom, 1)]
    [InlineData(ScanOrder.RightToLeft_TopToBottom, 2)]
    public async Task ToggleAndUndoOrderOncePerRequiredDirectionAsync(ScanOrder order, int sortsPerUpdate)
    {
        using var files = new LoadingModeTestScope();
        (string, double, double, double, double)[] pads = Enumerable.Range(0, 20)
            .Select(static i => (FormattableString.Invariant($"L{i}"), i * 2.0, 0.0, i * 2.0 + 1, 10.0)).ToArray();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files, true, pads);
        vm.SelectedScanOrder = order;
        await vm.WaitForGridRebuildIdleAsync();
        IndexAssignmentOwner owner = vm.DxfWorkspace.IndexMapping.Assignment;
        (string Name, bool IsSelected)[] flags = vm.LayerToggles.Select(static layer => (layer.Name, layer.IsSelected)).ToArray();
        Assert.Equal(20, flags.Length);
        KeyValuePair<int, int>[] assignments = owner.Maps.OutputFwDiffIndexByCadId.OrderBy(static pair => pair.Key).ToArray();
        int before = owner.OrderCount;
        int cells = DxfIndexAssigner.CellResolutionCount;

        vm.ApplyLayerSelection(vm.LayerToggles[5], soloSelect: false);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(before + 2 * sortsPerUpdate, owner.OrderCount);
        Assert.Equal(19, vm.CadPads.Count);
        Assert.Equal(cells + 2 * vm.CadPads.Count, DxfIndexAssigner.CellResolutionCount);
        cells = DxfIndexAssigner.CellResolutionCount;
        Assert.Equal(Enumerable.Range(1, 19),
            vm.CadPads.OrderBy(static pad => pad.Centroid.X).Select(pad => owner.Maps.DisplayIndexByCadId[pad.Id]));

        vm.Undo();
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(before + 4 * sortsPerUpdate, owner.OrderCount);
        Assert.Equal(cells + 2 * vm.CadPads.Count, DxfIndexAssigner.CellResolutionCount);
        Assert.Equal(flags, vm.LayerToggles.Select(static layer => (layer.Name, layer.IsSelected)));
        Assert.Equal(assignments, owner.Maps.OutputFwDiffIndexByCadId.OrderBy(static pair => pair.Key));
        Assert.Equal(Enumerable.Range(1, 20),
            vm.CadPads.OrderBy(static pad => pad.Centroid.X).Select(pad => owner.Maps.DisplayIndexByCadId[pad.Id]));

        cells = DxfIndexAssigner.CellResolutionCount;
        await vm.MatchCommand.ExecuteAsync(null);

        Assert.Equal(cells, DxfIndexAssigner.CellResolutionCount);
        Assert.True(vm.GetWorkflowStateSnapshot().HasStep1Result, vm.StatusText);
        Assert.NotEmpty(vm.MatchLinksForCanvas);
    }

    [AvaloniaFact]
    public async Task DeselectAllLayers_DefersFilteringUntilTheBatchEndsAndOneUndoRestoresEveryLayerAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        Assert.True(vm.RecalcBoundsOnLayerFilter);
        await vm.MatchCommand.ExecuteAsync(null);
        Assert.NotEmpty(vm.MatchLinksForCanvas);
        Assert.True(vm.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.False(vm.CanUndo);
        var originalIds = vm.CadPads.Select(static pad => pad.Id).Order().ToArray();
        var originalGrid = vm.RegularPads;
        var padCountsDuringChanges = new List<int>();
        foreach (var toggle in vm.LayerToggles)
        {
            toggle.PropertyChanged += (_, _) => padCountsDuringChanges.Add(vm.CadPads.Count);
        }

        vm.DeselectAllLayers();
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(vm.LayerToggles.Count, padCountsDuringChanges.Count);
        Assert.All(padCountsDuringChanges, count => Assert.Equal(originalIds.Length, count));
        Assert.All(vm.LayerToggles, static toggle => Assert.False(toggle.IsSelected));
        Assert.Empty(vm.CadPads);
        Assert.NotSame(originalGrid, vm.RegularPads);
        Assert.Equal(9, vm.RegularPads.Count);
        Assert.Empty(vm.MatchLinksForCanvas);
        Assert.All(vm.RegularPads, static pad => Assert.Null(pad.MatchedCadPadId));
        Assert.False(vm.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.True(vm.CanUndo);

        vm.Undo();
        await vm.WaitForGridRebuildIdleAsync();

        Assert.All(vm.LayerToggles, static toggle => Assert.True(toggle.IsSelected));
        Assert.Equal(originalIds, vm.CadPads.Select(static pad => pad.Id).Order());
        Assert.Empty(vm.MatchLinksForCanvas);
        Assert.False(vm.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public async Task ApplyLayerSelection_SingleToggleInvalidatesMatchesAndOneUndoRestoresVisibilityAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        Assert.True(vm.RecalcBoundsOnLayerFilter);
        await vm.MatchCommand.ExecuteAsync(null);
        Assert.NotEmpty(vm.MatchLinksForCanvas);
        Assert.True(vm.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.False(vm.CanUndo);
        var originalIds = vm.CadPads.Select(static pad => pad.Id).Order().ToArray();
        var expectedIds = vm.CadPads.Where(static pad => pad.Layer != "signal-b")
            .Select(static pad => pad.Id).Order().ToArray();
        var originalGrid = vm.RegularPads;
        var target = vm.LayerToggles.Single(static toggle => toggle.Name == "signal-b");
        var padCountsDuringChanges = new List<int>();
        target.PropertyChanged += (_, _) => padCountsDuringChanges.Add(vm.CadPads.Count);

        vm.ApplyLayerSelection(target, soloSelect: false);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(originalIds.Length, Assert.Single(padCountsDuringChanges));
        Assert.False(target.IsSelected);
        Assert.All(vm.LayerToggles.Where(toggle => !ReferenceEquals(toggle, target)),
            static toggle => Assert.True(toggle.IsSelected));
        Assert.Equal(expectedIds, vm.CadPads.Select(static pad => pad.Id).Order());
        Assert.NotSame(originalGrid, vm.RegularPads);
        Assert.Equal(9, vm.RegularPads.Count);
        Assert.Empty(vm.MatchLinksForCanvas);
        Assert.All(vm.RegularPads, static pad => Assert.Null(pad.MatchedCadPadId));
        Assert.False(vm.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.True(vm.CanUndo);

        vm.Undo();
        await vm.WaitForGridRebuildIdleAsync();

        Assert.All(vm.LayerToggles, static toggle => Assert.True(toggle.IsSelected));
        Assert.Equal(originalIds, vm.CadPads.Select(static pad => pad.Id).Order());
        Assert.Empty(vm.MatchLinksForCanvas);
        Assert.False(vm.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.False(vm.CanUndo);
    }
}
