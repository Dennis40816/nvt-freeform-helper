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

        Assert.Same(vm.DxfEdit, vm.DxfWorkspace.DxfEdit);
        Assert.Same(vm.CadExport, vm.DxfWorkspace.CadExport);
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
        var document = vm.ProjectSession.Document;
        var savedPath = vm.ProjectSession.LastSavedPath;
        Assert.NotNull(savedPath);
        var dxfPath = document.LastDxfPath;
        var pads = vm.CadPads;
        var grid = vm.RegularPads;
        var toggles = vm.LayerToggles;
        var originalStatus = vm.StatusText;
        var picks = 0;
        vm.EnsureNoPendingEdits = () => entry != "guard";
        vm.PickOpenDxfPathAsync = entry == "unwired" ? null : () =>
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

        Assert.Equal(entry is "guard" or "unwired" ? 0 : 1, picks);
        Assert.Same(vm.DxfEdit, vm.DxfWorkspace.DxfEdit);
        Assert.Same(vm.CadExport, vm.DxfWorkspace.CadExport);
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
        if (entry == "unwired") Assert.Equal("Open DXF: dialog handler not wired.", vm.StatusText);
        else if (entry == "missing") Assert.Equal("DXF import failed: file not found.", vm.StatusText);
        else if (entry == "invalid") Assert.StartsWith("DXF import failed:", vm.StatusText, StringComparison.Ordinal);
        else Assert.Equal(originalStatus, vm.StatusText);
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

    private static void AssertBefore(List<ImportFrame> frames, string first, string second)
    {
        var left = frames.FindIndex(frame => frame.Name == first);
        var right = frames.FindIndex(frame => frame.Name == second);
        Assert.True(left >= 0 && right > left, string.Join(", ", frames.Select(static frame => frame.Name)));
    }

    private sealed record ImportFrame(string Name, int Deleted, int Duplicates, bool Mask, int FitCount);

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
                    _vm.DeletedCadPadCount, _vm.DuplicateCadPadCount, _vm.RegularMask.IsEnabled, _canvas.FitToContentCount));
        }

        public void Dispose() => _vm.PropertyChanged -= OnChanged;
    }
}
