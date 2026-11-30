// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LayerVisibilityOrchestrationCharacterizationTests
{
    [AvaloniaFact]
    public async Task CatalogCollections_AreSharedAcrossTheRootFacadeAndChildAfterLoad()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        Assert.NotEmpty(vm.LayerToggles);
        Assert.NotEmpty(vm.BoundLayerOptions);
        Assert.NotEmpty(vm.RegularSourceLayerOptions);
        Assert.Same(vm.LayerToggles, vm.DxfWorkspace.LayerToggles);
        Assert.Same(vm.BoundLayerOptions, vm.DxfWorkspace.BoundLayerOptions);
        Assert.Same(vm.RegularSourceLayerOptions, vm.DxfWorkspace.RegularSourceLayerOptions);
    }

    [AvaloniaTheory]
    [InlineData("all")]
    [InlineData("select")]
    [InlineData("quick")]
    [InlineData("solo")]
    [InlineData("category")]
    [InlineData("toggle")]
    public async Task VisibilityChange_PreservesOrderedEffectsAndSingleUndo(string entry)
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        if (entry == "select")
        {
            vm.ApplyLayerSelection(vm.LayerToggles[0], soloSelect: false);
            await vm.WaitForGridRebuildIdleAsync();
        }
        await vm.MatchCommand.ExecuteAsync(null);
        Assert.NotEmpty(vm.MatchLinksForCanvas);
        vm.MappingDiagnosticsResult = new MappingDiagnosticsResult("seeded", ["old issue"], true);
        vm.NotchExportSummary = "seeded export";
        vm.HasUnsavedChanges = false;
        var originalIds = vm.CadPads.Select(static pad => pad.Id).Order().ToArray();
        var originalSelection = vm.LayerToggles.Select(static toggle => toggle.IsSelected).ToArray();
        var originalGrid = vm.RegularPads;
        var canvas = new SelectionLayerCanvasProbe();
        vm.CanvasHost = canvas;
        using var trace = new VisibilityTrace(vm);
        vm.EnsureNoPendingEdits = () => { trace.Events.Add("guard"); return true; };
        var target = vm.LayerToggles.Single(static toggle => toggle.Name == "signal-a");

        Apply(vm, entry, target);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(entry == "toggle" ? "dirty" : "guard", trace.Events[0]);
        AssertBefore(trace.Events, "dirty", "filter");
        AssertBefore(trace.Events, "filter", "assignment");
        AssertBefore(trace.Events, "assignment", "match");
        AssertBefore(trace.Events, "match", "downstream");
        AssertBefore(trace.Events, "downstream", "rebuild");
        AssertBefore(trace.Events, "undo", "rebuild");
        Assert.True(trace.RebuildPendingAtUndo[0]);
        if (entry != "category") AssertBefore(trace.Events, "undo", "aggregate");
        Assert.Equal(entry == "category" ? [] : AggregateNames(), trace.AggregateEvents);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.CanUndo);
        Assert.Empty(vm.MatchLinksForCanvas);
        Assert.Equal(MappingDiagnosticsResult.NotRunSummary, vm.MappingDiagnosticsResult.Summary);
        Assert.NotEqual("seeded export", vm.NotchExportSummary);
        Assert.NotSame(originalGrid, vm.RegularPads);
        Assert.Equal(0, canvas.FitToContentCount);
        Assert.Equal(0, canvas.ResetViewCount);
        if (entry != "toggle")
        {
            Assert.NotEmpty(trace.ToggleObservations);
            Assert.All(trace.ToggleObservations, observation =>
                Assert.Equal((false, originalIds.Length), observation));
        }

        trace.Events.Clear();
        vm.Undo();
        Assert.Equal(entry switch
        {
            "all" => "Undo: Deselect all DXF layers",
            "select" => "Undo: Select all DXF layers",
            "quick" or "solo" => "Undo: DXF layer quick select",
            "category" => "Undo: DXF layer category Polyline Off",
            _ => "Undo: DXF layer selection",
        }, vm.StatusText);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(originalIds, vm.CadPads.Select(static pad => pad.Id).Order());
        Assert.Equal(originalSelection, vm.LayerToggles.Select(static toggle => toggle.IsSelected));
        Assert.Equal(entry == "select", vm.CanUndo);
        Assert.Empty(vm.MatchLinksForCanvas);
        Assert.DoesNotContain("guard", trace.Events);
        AssertBefore(trace.Events, "filter", "aggregate");
    }

    [AvaloniaFact]
    public async Task RegularSourceToggle_AutoHidesBeforeFilteringWithoutGuardUndoOrAggregateNotifications()
    {
        using var fixture = new SuppressedWorkspaceBehaviorTests.WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = 1;
        cascade.YChannels = 1;
        vm.RecalcBoundsOnLayerFilter = false;
        vm.SelectedRegularSourceLayerOption = vm.RegularSourceLayerOptions.Single(static option => option.Name == "alpha");
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        await vm.WaitForGridRebuildIdleAsync();
        var source = vm.LayerToggles.Single(static toggle => toggle.Name == "alpha");
        Assert.False(source.IsSelected);
        var regular = vm.RegularPads;
        vm.MappingDiagnosticsResult = new MappingDiagnosticsResult("seeded", ["old issue"], true);
        vm.CadOutputFwDiffAssignmentSummary = "seeded assignment";
        vm.HasUnsavedChanges = false;
        using var trace = new VisibilityTrace(vm);
        vm.EnsureNoPendingEdits = () => { trace.Events.Add("guard"); return false; };

        source.IsSelected = true;

        Assert.False(source.IsSelected);
        Assert.Equal("beta", Assert.Single(vm.CadPads).Layer);
        Assert.Same(regular, vm.RegularPads);
        AssertBefore(trace.Events, "dirty", "filter");
        AssertBefore(trace.Events, "filter", "assignment");
        AssertBefore(trace.Events, "assignment", "downstream");
        Assert.DoesNotContain("guard", trace.Events);
        Assert.DoesNotContain("undo", trace.Events);
        Assert.Empty(trace.AggregateEvents);
        Assert.DoesNotContain("rebuild", trace.Events);
        Assert.NotEqual("seeded assignment", vm.CadOutputFwDiffAssignmentSummary);
        Assert.Equal(MappingDiagnosticsResult.NotRunSummary, vm.MappingDiagnosticsResult.Summary);
    }

    [AvaloniaFact]
    public async Task RepeatedAndCancelledEntries_PreserveTheirDistinctNotificationPaths()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        vm.RecalcBoundsOnLayerFilter = false;
        vm.HasUnsavedChanges = false;
        var pads = vm.CadPads;
        var target = vm.LayerToggles[0];
        using var trace = new VisibilityTrace(vm);
        vm.EnsureNoPendingEdits = () => { trace.Events.Add("guard"); return true; };

        vm.SelectAllLayers();
        Assert.Equal(["guard", "aggregate"], trace.Events);
        Assert.Equal(AggregateNames(), trace.AggregateEvents);
        trace.Events.Clear();
        trace.AggregateEvents.Clear();
        vm.IsCadLayerBulkToggleChecked = true;
        Assert.Empty(trace.Events);
        vm.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, true);
        Assert.Equal(["guard"], trace.Events);
        trace.Events.Clear();
        vm.EnsureNoPendingEdits = () => { trace.Events.Add("cancel"); return false; };

        vm.SelectAllLayers();
        vm.DeselectAllLayers();
        vm.ApplyLayerSelection(target, soloSelect: true);
        vm.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, false);
        vm.IsCadLayerBulkToggleChecked = false;

        Assert.Equal(["cancel", "cancel", "cancel", "cancel", "cancel", "aggregate"], trace.Events);
        Assert.Equal(AggregateNames(), trace.AggregateEvents);
        Assert.Same(pads, vm.CadPads);
        Assert.All(vm.LayerToggles, static toggle => Assert.True(toggle.IsSelected));
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
    }

    private static void Apply(FreeformHelperViewModel vm, string entry, LayerToggle target)
    {
        switch (entry)
        {
            case "all": vm.DeselectAllLayers(); break;
            case "select": vm.SelectAllLayers(); break;
            case "quick": vm.ApplyLayerSelection(target, soloSelect: false); break;
            case "solo": vm.ApplyLayerSelection(target, soloSelect: true); break;
            case "category": vm.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, false); break;
            default: target.IsSelected = false; break;
        }
    }

    private static void AssertBefore(List<string> events, string first, string second)
    {
        Assert.Contains(first, events);
        Assert.Contains(second, events);
        Assert.True(events.IndexOf(first) < events.IndexOf(second), string.Join(", ", events));
    }

    private static string[] AggregateNames() =>
        [nameof(FreeformHelperViewModel.AreAllCadLayersSelected), nameof(FreeformHelperViewModel.AreNoCadLayersSelected),
            nameof(FreeformHelperViewModel.AreSomeCadLayersSelected), nameof(FreeformHelperViewModel.IsCadLayerBulkToggleChecked),
            nameof(FreeformHelperViewModel.CadLayerBulkToggleText), nameof(FreeformHelperViewModel.CadLayerBulkToggleToolTip)];

    private sealed class VisibilityTrace : IDisposable
    {
        private readonly FreeformHelperViewModel _vm;
        private readonly LayerToggle[] _toggles;

        public VisibilityTrace(FreeformHelperViewModel vm)
        {
            _vm = vm;
            _toggles = vm.LayerToggles.ToArray();
            vm.PropertyChanged += OnChanged;
            foreach (var toggle in _toggles) toggle.PropertyChanged += OnToggleChanged;
        }

        public List<string> Events { get; } = [];
        public List<string> AggregateEvents { get; } = [];
        public List<bool> RebuildPendingAtUndo { get; } = [];
        public List<(bool Dirty, int Count)> ToggleObservations { get; } = [];

        private void OnToggleChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(LayerToggle.IsSelected))
                ToggleObservations.Add((_vm.HasUnsavedChanges, _vm.CadPads.Count));
        }

        private void OnChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(_vm.CanUndo))
                RebuildPendingAtUndo.Add(!_vm.WaitForGridRebuildIdleAsync().IsCompleted);
            if (args.PropertyName is { } name && AggregateNames().Contains(name, StringComparer.Ordinal))
                AggregateEvents.Add(name);
            var entry = args.PropertyName switch
            {
                nameof(_vm.HasUnsavedChanges) => "dirty",
                nameof(_vm.CadPads) => "filter",
                nameof(_vm.CadOutputFwDiffAssignmentSummary) => "assignment",
                nameof(_vm.MatchLinksForCanvas) => "match",
                nameof(_vm.MappingDiagnosticsResult) => "downstream",
                nameof(_vm.CanUndo) => "undo",
                nameof(_vm.StatusText) when _vm.StatusText == "Building regular grid..." => "rebuild",
                nameof(_vm.AreAllCadLayersSelected) => "aggregate",
                _ => null,
            };
            if (entry is not null) Events.Add(entry);
        }

        public void Dispose()
        {
            _vm.PropertyChanged -= OnChanged;
            foreach (var toggle in _toggles) toggle.PropertyChanged -= OnToggleChanged;
        }
    }
}
