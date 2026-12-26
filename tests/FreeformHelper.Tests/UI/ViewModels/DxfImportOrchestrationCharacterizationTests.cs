// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfImportOrchestrationCharacterizationTests
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OpenDxfBuildsAndFitsOnceAsync(bool recalculate)
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files, recalculate);
        var canvas = new SelectionLayerCanvasProbe();
        vm.CanvasHost = canvas;
        using var trace = new ImportTrace(vm, canvas);

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.NotEmpty(vm.RegularPads);
        Assert.Single(trace.Frames, static frame => frame.Name == "Building regular grid...");
        Assert.Single(trace.Frames, static frame => frame.Name == nameof(vm.RegularPads));
        Assert.Equal(2, trace.Frames.Count(static frame => frame.Name == nameof(vm.CadPads)));
        Assert.Equal(1, canvas.ClearSelectionCount);
        Assert.Equal(1, canvas.FitToContentCount);
    }

    [AvaloniaFact]
    public async Task Reload_ResetsEditsBeforeLayersThenFiltersDirtiesReportsRebuildsAndFits()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("alpha", 0, 0, 10, 20), ("alpha", 0, 0, 10, 20), ("beta", 30, 0, 40, 20));
        Assert.Equal(1, vm.DuplicateCadPadCount);
        vm.ApplyCanvasSelection([vm.CadPads[0].Id], []);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        Assert.Equal(1, vm.DeletedCadPadCount);
        vm.RegularMask.IsEnabled = true;
        await vm.WaitForGridRebuildIdleAsync();
        Assert.True(await vm.SaveProjectAsync());
        var editChild = vm.DxfEdit;
        var exportChild = vm.CadExport;
        var document = vm.ProjectSession.Document;
        var reloadPath = files.PathFor("reload.dxf");
        TestFiles.CopyOverwriting(files.PathFor("input.dxf"), reloadPath);
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(reloadPath);
        Assert.NotEqual(reloadPath, document.LastDxfPath);
        var commands = (vm.OpenDxfCommand, vm.DeleteSelectedCadPadsCommand, vm.ExportDxfAllCommand);
        var canvas = new SelectionLayerCanvasProbe();
        vm.CanvasHost = canvas;
        using var trace = new ImportTrace(vm, canvas);

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Same(editChild, vm.DxfEdit);
        Assert.Same(exportChild, vm.CadExport);
        Assert.Same(document, vm.ProjectSession.Document);
        Assert.Equal(reloadPath, document.LastDxfPath);
        Assert.Null(vm.ProjectSession.LastSavedPath);
        Assert.True(vm.HasUnsavedChanges);
        Assert.False(vm.RegularMask.IsEnabled);
        Assert.Equal(0, vm.DeletedCadPadCount);
        Assert.Equal(1, vm.DuplicateCadPadCount);
        Assert.Equal(2, vm.CadPads.Count);
        Assert.Equal(commands, (vm.OpenDxfCommand, vm.DeleteSelectedCadPadsCommand, vm.ExportDxfAllCommand));
        var layers = Assert.Single(trace.Frames, static frame => frame.Name == nameof(vm.LayerToggles));
        Assert.Equal((0, 1, false), (layers.Deleted, layers.Duplicates, layers.Mask));
        AssertBefore(trace.Frames, nameof(vm.DeletedCadPadCount), nameof(vm.LayerToggles));
        AssertBefore(trace.Frames, nameof(vm.LayerToggles), nameof(vm.CadPads));
        AssertBefore(trace.Frames, nameof(vm.CadPads), nameof(vm.HasUnsavedChanges));
        AssertBefore(trace.Frames, nameof(vm.HasUnsavedChanges), "DXF imported (path). CAD pads: 2/3. Auto-hidden same-layer duplicates: 1.");
        AssertBefore(trace.Frames, "DXF imported (path). CAD pads: 2/3. Auto-hidden same-layer duplicates: 1.", "Building regular grid...");
        AssertBefore(trace.Frames, "Building regular grid...", nameof(vm.RegularPads));
        Assert.Equal(0, trace.Frames.Last().FitCount);
        Assert.Equal(1, canvas.FitToContentCount);
        Assert.False(vm.IsCadLoadCanvasOverlayVisible);
    }

    [AvaloniaTheory]
    [InlineData("unwired")]
    [InlineData("guard")]
    [InlineData("unwired-guard")]
    [InlineData("cancel")]
    [InlineData("missing")]
    [InlineData("invalid")]
    public async Task UnsuccessfulOpen_PreservesDocumentEditsPathsDirtyAndGrid(string entry)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        vm.ApplyCanvasSelection([vm.CadPads[0].Id], []);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.True(await vm.SaveProjectAsync());
        vm.RegularMask.IsEnabled = true;
        await vm.WaitForGridRebuildIdleAsync();
        vm.HasUnsavedChanges = false;
        var editChild = vm.DxfEdit;
        var exportChild = vm.CadExport;
        var document = vm.ProjectSession.Document;
        var savedPath = vm.ProjectSession.LastSavedPath;
        Assert.NotNull(savedPath);
        var dxfPath = document.LastDxfPath;
        var pads = vm.CadPads;
        var grid = vm.RegularPads;
        var toggles = vm.LayerToggles;
        var originalStatus = vm.StatusText;
        var picks = 0;
        var guards = 0;
        vm.EnsureNoPendingEdits = () =>
        {
            guards++;
            return entry is not ("guard" or "unwired-guard");
        };
        vm.PickOpenDxfPathAsync = entry is "unwired" or "unwired-guard" ? null : () =>
        {
            picks++;
            return Task.FromResult<string?>(entry switch
            {
                "cancel" => " ",
                "missing" => files.PathFor("missing.dxf"),
                "invalid" => files.PathFor("invalid.dxf"),
                _ => files.PathFor("input.dxf"),
            });
        };
        TestFiles.WriteBytes(files.PathFor("invalid.dxf"), []);
        var canvas = new SelectionLayerCanvasProbe();
        vm.CanvasHost = canvas;

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(entry is "unwired" or "unwired-guard" ? 0 : 1, guards);
        Assert.Equal(entry is "guard" or "unwired" or "unwired-guard" ? 0 : 1, picks);
        Assert.Same(editChild, vm.DxfEdit);
        Assert.Same(exportChild, vm.CadExport);
        Assert.Same(document, vm.ProjectSession.Document);
        Assert.Equal(savedPath, vm.ProjectSession.LastSavedPath);
        Assert.Equal(dxfPath, document.LastDxfPath);
        Assert.Same(pads, vm.CadPads);
        Assert.Same(grid, vm.RegularPads);
        Assert.Same(toggles, vm.LayerToggles);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.True(vm.RegularMask.IsEnabled);
        Assert.False(vm.HasUnsavedChanges);
        Assert.Equal(0, canvas.FitToContentCount);
        Assert.False(vm.IsCadLoadCanvasOverlayVisible);
        if (entry is "unwired" or "unwired-guard") Assert.Equal("Open DXF: dialog handler not wired.", vm.StatusText);
        else if (entry == "missing") Assert.Equal("DXF import failed: file not found.", vm.StatusText);
        else if (entry == "invalid") Assert.StartsWith("DXF import failed:", vm.StatusText, StringComparison.Ordinal);
        else Assert.Equal(originalStatus, vm.StatusText);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProjectReloadPublishesOnlyTheEffectiveLayersBeforeMatchAsync(bool edited)
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel original = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("signal", 0, 0, 10, 10), ("signal", 10, 0, 20, 10), ("guard", 30, 0, 40, 10), ("spare", 20, 10, 30, 20));
        if (edited)
        {
            original.ApplyCanvasSelection([original.CadPads.Single(static pad => pad.Layer == "spare").Id], []);
            original.DeleteSelectedCadPadsCommand.Execute(null);
            await original.WaitForGridRebuildIdleAsync();
            original.ApplyCanvasSelection(original.CadPads.Where(static pad => pad.Layer == "signal")
                .Select(static pad => pad.Id).ToArray(), []);
            original.CombineSelectedCadPadsCommand.Execute(null);
            await original.WaitForGridRebuildIdleAsync();
            original.ApplyCanvasSelection([Assert.Single(original.CadPads, static pad => pad.Layer == "signal").Id], []);
            original.DxfEditNewLayerName = "outline";
            original.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);
            original.LayerToggles.Single(static row => row.Name == "outline").IsSelected = false;
            await original.WaitForGridRebuildIdleAsync();
            Assert.True(original.HasCombinedCadPads);
            Assert.True(original.DeletedCadPadCount > 0);
        }

        Assert.True(await original.SaveProjectAsync());
        FreeformHelperViewModel vm = files.CreateViewModel();
        await vm.WaitForGridRebuildIdleAsync();
        var canvas = new SelectionLayerCanvasProbe();
        using var trace = new ImportTrace(vm, canvas);

        Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Single(trace.Frames, static frame => frame.Name == nameof(vm.LayerToggles));
        Assert.Single(trace.Frames, static frame => frame.Name == "Building regular grid...");
        Assert.Single(trace.Frames, static frame => frame.Name == nameof(vm.RegularPads));
        const string replay = "Project loaded: replaying Step 1 match...";
        ImportFrame start = Assert.Single(trace.Frames, static frame => frame.Name == replay);
        AssertBefore(trace.Frames, nameof(vm.RegularPads), replay);
        Assert.Equal(start.OrderCount, vm.DxfWorkspace.IndexMapping.Assignment.OrderCount);
        Assert.True(vm.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.Equal(vm.CadPads.Select(static pad => pad.Id).Order(),
            vm.MatchLinksForCanvas.Select(static link => link.CadPadId).Order());
        if (edited)
        {
            int guard = Assert.Single(vm.CadPads, static pad => pad.Layer == "guard").Id;
            Assert.Equal(guard, Assert.Single(vm.RegularPads, static pad => pad.Col == 1).MatchedCadPadId);
        }

        Assert.Single(trace.Frames.SkipWhile(static frame => frame.Name != nameof(vm.LayerToggles))
            .TakeWhile(static frame => frame.Name != nameof(vm.RegularPads)), static frame => frame.Name == nameof(vm.CadPads));
        Assert.Equal(original.LayerToggles.Select(static row => (row.Name, row.IsSelected)),
            vm.LayerToggles.Select(static row => (row.Name, row.IsSelected)));
        Assert.Equal(original.CadPads.Select(static pad => pad.Id), vm.CadPads.Select(static pad => pad.Id));
        Assert.Equal(original.DeletedCadPadCount, vm.DeletedCadPadCount);
        Assert.Equal(original.CombinedCadPadCount, vm.CombinedCadPadCount);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public async Task ProjectReload_ReplaysSavedEditsAndLayerSelectionsAndRetainsProjectPath()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        vm.ApplyCanvasSelection([vm.CadPads[0].Id], []);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        vm.LayerToggles.Single(static toggle => toggle.Name == "beta").IsSelected = false;
        await vm.WaitForGridRebuildIdleAsync();
        Assert.True(await vm.SaveProjectAsync());
        var original = vm.ProjectSession.Document;
        vm.RestoreAllHiddenCadPadsCommand.Execute(null);
        vm.SelectAllLayers();
        await vm.WaitForGridRebuildIdleAsync();
        Assert.NotEmpty(vm.CadPads);
        Assert.Equal(0, vm.DeletedCadPadCount);

        Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.NotSame(original, vm.ProjectSession.Document);
        Assert.Equal(files.PathFor("project.json"), vm.ProjectSession.LastSavedPath);
        Assert.Equal(files.PathFor("input.dxf"), vm.ProjectSession.Document.LastDxfPath);
        Assert.False(vm.HasUnsavedChanges);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.False(vm.LayerToggles.Single(static toggle => toggle.Name == "beta").IsSelected);
        Assert.Empty(vm.CadPads);
    }

    [AvaloniaFact]
    public async Task ProjectReload_AppliesImportSnapshotBeforeReplayingSavedEdits()
    {
        using var files = new LoadingModeTestScope();
        var vm = await SaveMaskedProjectWithDeletedPadAsync(files);
        var maskAtReplay = new List<bool>();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(vm.DeletedCadPadCount) && vm.DeletedCadPadCount == 1)
                maskAtReplay.Add(vm.RegularMask.IsEnabled);
        };

        Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);

        // Loading the CAD resets the mask, so it is on during the replay only if the snapshot was applied first.
        Assert.NotEmpty(maskAtReplay);
        Assert.True(maskAtReplay[0]);
    }

    [AvaloniaFact]
    public async Task ProjectReload_EditReplayFails_KeepsTheLoadedStateWithoutRebuildingTheGrid()
    {
        using var files = new LoadingModeTestScope();
        var vm = await SaveMaskedProjectWithDeletedPadAsync(files);
        var original = vm.ProjectSession.Document;
        var cad = vm.CadDocument.Cad;
        var grid = vm.RegularPads;
        var failed = false;
        vm.PropertyChanged += (_, args) =>
        {
            if (failed || args.PropertyName != nameof(vm.DeletedCadPadCount) || vm.DeletedCadPadCount != 1) return;
            failed = true;
            throw new InvalidOperationException("Edit replay failed.");
        };

        var result = await vm.LoadProjectFromPathAsync(files.PathFor("project.json"));
        await vm.WaitForGridRebuildIdleAsync();

        Assert.True(failed);
        Assert.Equal("LOAD_FAILED", result.Code);
        Assert.Contains("Edit replay failed.", vm.StatusText, StringComparison.Ordinal);
        Assert.NotSame(original, vm.ProjectSession.Document);
        Assert.Equal(files.PathFor("project.json"), vm.ProjectSession.LastSavedPath);
        Assert.NotSame(cad, vm.CadDocument.Cad);
        Assert.True(vm.RegularMask.IsEnabled);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.Same(grid, vm.RegularPads);
        Assert.False(vm.HasUnsavedChanges);
        Assert.True(vm.IsProjectEditingEnabled);
        Assert.False(vm.IsCadLoadCanvasOverlayVisible);
    }

    private static async Task<FreeformHelperViewModel> SaveMaskedProjectWithDeletedPadAsync(LoadingModeTestScope files)
    {
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        vm.ApplyCanvasSelection([vm.CadPads[0].Id], []);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        vm.RegularMask.IsEnabled = true;
        await vm.WaitForGridRebuildIdleAsync();
        Assert.True(await vm.SaveProjectAsync());
        return vm;
    }

    [AvaloniaFact]
    public async Task Reload_DifferentContent_ReplacesCadDocumentAndLayerCatalog()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var cad = vm.CadDocument.Cad;
        var catalog = vm.DxfWorkspace.CatalogSource.Catalog;
        var layers = vm.LayerToggles;
        using var replacement = new DxfEditingBehaviorTestScope();

        await replacement.OpenAsync(vm, ("replacement", 2, 3, 7, 9));

        Assert.NotSame(cad, vm.CadDocument.Cad);
        Assert.NotSame(catalog, vm.DxfWorkspace.CatalogSource.Catalog);
        var replacementCatalog = vm.DxfWorkspace.CatalogSource.Catalog;
        Assert.Contains(replacementCatalog.Layers, static layer => layer.Name == "replacement");
        Assert.DoesNotContain(replacementCatalog.Layers, static layer => layer.Name is "alpha" or "beta");
        Assert.NotSame(layers, vm.LayerToggles);
        Assert.Equal("replacement", Assert.Single(vm.CadDocument.Cad!.Pads).Layer);
        Assert.Contains(vm.LayerToggles, static layer => layer.Name == "replacement");
        Assert.DoesNotContain(vm.LayerToggles, static layer => layer.Name is "alpha" or "beta");
    }

    [AvaloniaFact]
    public async Task Reload_LayerPublicationFails_PreservesPathsAndDirtyAndClosesOverlay()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        Assert.True(await vm.SaveProjectAsync());
        var document = vm.ProjectSession.Document;
        var dxfPath = document.LastDxfPath;
        var savedPath = vm.ProjectSession.LastSavedPath;
        Assert.NotNull(savedPath);
        Assert.False(vm.HasUnsavedChanges);
        var overlay = new List<bool>();
        var published = false;
        void OnChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(vm.IsCadLoadCanvasOverlayVisible))
                overlay.Add(vm.IsCadLoadCanvasOverlayVisible);
            if (args.PropertyName != nameof(vm.LayerToggles)) return;
            published = true;
            Assert.True(vm.IsCadLoadCanvasOverlayVisible);
            throw new InvalidOperationException("Layer publication failed.");
        }
        vm.PropertyChanged += OnChanged;
        try
        {
            using var replacement = new DxfEditingBehaviorTestScope();
            await replacement.OpenAsync(vm, ("replacement", 2, 3, 7, 9));
        }
        finally
        {
            vm.PropertyChanged -= OnChanged;
        }

        Assert.True(published);
        Assert.Equal("replacement", Assert.Single(vm.CadDocument.Cad!.Pads).Layer);
        Assert.Same(document, vm.ProjectSession.Document);
        Assert.Equal(dxfPath, document.LastDxfPath);
        Assert.Equal(savedPath, vm.ProjectSession.LastSavedPath);
        Assert.False(vm.HasUnsavedChanges);
        Assert.Equal([true, false], overlay);
        Assert.False(vm.IsCadLoadCanvasOverlayVisible);
        Assert.Contains("Layer publication failed.", vm.StatusText, StringComparison.Ordinal);
    }

    private static void AssertBefore(List<ImportFrame> frames, string first, string second)
    {
        var left = frames.FindIndex(frame => frame.Name == first);
        var right = frames.FindIndex(frame => frame.Name == second);
        Assert.True(left >= 0 && right > left, string.Join(", ", frames.Select(static frame => frame.Name)));
    }

    private sealed record ImportFrame(string Name, int Deleted, int Duplicates, bool Mask, int FitCount, int OrderCount);

    private sealed class ImportTrace : IDisposable
    {
        private readonly FreeformHelperViewModel _vm;
        private readonly SelectionLayerCanvasProbe _canvas;

        public ImportTrace(FreeformHelperViewModel vm, SelectionLayerCanvasProbe canvas)
        {
            _vm = vm;
            _canvas = canvas;
            vm.PropertyChanged += OnChanged;
        }

        public List<ImportFrame> Frames { get; } = [];

        private void OnChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName is nameof(_vm.DeletedCadPadCount) or nameof(_vm.LayerToggles)
                or nameof(_vm.CadPads) or nameof(_vm.HasUnsavedChanges) or nameof(_vm.RegularPads) or nameof(_vm.StatusText))
                Frames.Add(new(args.PropertyName == nameof(_vm.StatusText) ? _vm.StatusText : args.PropertyName,
                    _vm.DeletedCadPadCount, _vm.DuplicateCadPadCount, _vm.RegularMask.IsEnabled, _canvas.FitToContentCount,
                    _vm.DxfWorkspace.IndexMapping.Assignment.OrderCount));
        }

        public void Dispose() => _vm.PropertyChanged -= OnChanged;
    }
}
