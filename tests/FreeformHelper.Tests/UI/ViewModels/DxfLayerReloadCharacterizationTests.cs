// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfLayerReloadCharacterizationTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reload_DetachesOldTogglesWithoutDirtyFilterOrUndo(bool loadProject)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        Assert.True(await vm.SaveProjectAsync());
        var oldToggles = vm.LayerToggles.ToArray();
        if (loadProject) await vm.LoadProjectCommand.ExecuteAsync(null);
        else await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.All(oldToggles, toggle => Assert.DoesNotContain(toggle, vm.LayerToggles));
        var pads = vm.CadPads;
        vm.HasUnsavedChanges = false;
        Assert.False(vm.CanUndo);
        var changes = new List<string?>();
        vm.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        foreach (var toggle in oldToggles) toggle.IsSelected = !toggle.IsSelected;

        Assert.Empty(changes);
        Assert.Same(pads, vm.CadPads);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
        vm.LayerToggles[0].IsSelected = false;
        vm.Undo();
        Assert.Equal("Undo: DXF layer selection", vm.StatusText);
        Assert.All(vm.LayerToggles, static toggle => Assert.True(toggle.IsSelected));
        Assert.False(vm.CanUndo);
        await vm.WaitForGridRebuildIdleAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reload_DetachesOldTogglesBeforePublishingTheirReplacement(bool loadProject)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        Assert.True(await vm.SaveProjectAsync());
        var oldToggles = vm.LayerToggles.ToArray();
        var changesDuringDetachProbe = new List<string?>();
        var probing = false;
        var observed = false;
        var preservedPads = false;
        vm.PropertyChanged += (_, args) =>
        {
            if (probing) changesDuringDetachProbe.Add(args.PropertyName);
        };
        vm.PropertyChanging += (_, args) =>
        {
            if (args.PropertyName != nameof(vm.LayerToggles)) return;
            observed = true;
            var pads = vm.CadPads;
            probing = true;
            foreach (var toggle in oldToggles) toggle.IsSelected = !toggle.IsSelected;
            probing = false;
            preservedPads = ReferenceEquals(pads, vm.CadPads);
        };

        if (loadProject) await vm.LoadProjectCommand.ExecuteAsync(null);
        else await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.True(observed);
        Assert.True(preservedPads);
        Assert.Empty(changesDuringDetachProbe);
        Assert.All(vm.LayerToggles, static toggle => Assert.True(toggle.IsSelected));
        Assert.Equal(2, vm.CadPads.Count);
        Assert.False(vm.CanUndo);
    }

    /// <summary>Checks a layer that exists only in the saved merge outputs when the project opens.</summary>
    [AvaloniaFact]
    public async Task Reload_RestoresVisibilityAndBoundsForAMergedPadMovedToANewLayerAsync()
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("signal", 0, 0, 10, 10), ("signal", 10, 0, 20, 10), ("guard", 30, 0, 40, 10));
        vm.ApplyCanvasSelection(vm.CadPads.Where(pad => pad.Layer == "signal").Select(pad => pad.Id).ToArray(), []);
        vm.CombineSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        vm.ApplyCanvasSelection([Assert.Single(vm.CadPads, pad => pad.Layer == "signal").Id], []);
        vm.DxfEditNewLayerName = "outline";
        vm.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);
        vm.SelectedBoundLayerOption = vm.BoundLayerOptions.Single(option => option.Name == "outline");
        vm.LayerToggles.Single(row => row.Name == "outline").IsSelected = false;
        await vm.WaitForGridRebuildIdleAsync();
        Assert.True(await vm.SaveProjectAsync());

        FreeformHelperViewModel loaded = files.CreateViewModel();
        await loaded.LoadProjectCommand.ExecuteAsync(null);
        await loaded.WaitForGridRebuildIdleAsync();

        Assert.Equal(1, loaded.CombinedCadPadCount);
        Assert.Equal("outline", loaded.SelectedBoundLayerOption.Name);
        Assert.False(Assert.Single(loaded.LayerToggles, row => row.Name == "outline").IsSelected);
        Assert.Equal("guard", Assert.Single(loaded.CadPads).Layer);
    }

    [AvaloniaFact]
    public void CollectionReplacement_ForwardsExactlyOneChangingAndChangedNotification()
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        var events = new List<string>();
        vm.PropertyChanging += (_, args) => events.Add($"changing:{args.PropertyName}");
        vm.PropertyChanged += (_, args) => events.Add($"changed:{args.PropertyName}");
        var replacement = new ObservableCollection<LayerToggle>([new("seeded", false)]);

        vm.LayerToggles = replacement;
        vm.LayerToggles = replacement;

        Assert.Equal(["changing:LayerToggles", "changed:LayerToggles"], events);
        Assert.Same(replacement, vm.DxfWorkspace.LayerToggles);
    }

    [AvaloniaFact]
    public async Task CategoryOn_PreservesUndoDescription()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        vm.DxfWorkspace.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, false);
        vm.DxfWorkspace.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, true);

        vm.Undo();

        Assert.Equal("Undo: DXF layer category Polyline On", vm.StatusText);
        Assert.All(vm.LayerToggles, static toggle => Assert.False(toggle.IsSelected));
        await vm.WaitForGridRebuildIdleAsync();
    }
}
