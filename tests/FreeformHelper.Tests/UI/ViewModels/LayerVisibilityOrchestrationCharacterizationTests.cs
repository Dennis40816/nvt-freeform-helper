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
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OpenDxf_PublishesSelectionsEditTargetsHintsAndAggregatesBeforeFiltering(bool reload)
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new SuppressedWorkspaceBehaviorTests.WorkspaceFixture();
        var vm = fixture.CreateViewModel();
        if (reload)
        {
            await vm.OpenDxfCommand.ExecuteAsync(null);
            await vm.WaitForGridRebuildIdleAsync();
        }
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = 1;
        cascade.YChannels = 1;
        vm.RecalcBoundsOnLayerFilter = false;
        vm.SelectedBoundLayerOption = new BoundLayerOption("BETA", "previous bounds");
        vm.SelectedRegularSourceLayerOption = new RegularSourceLayerOption("ALPHA", "previous source");
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        vm.DxfEditTargetLayerName = "previous target";
        vm.DxfEditRotationLayerName = "previous rotation";
        await vm.WaitForGridRebuildIdleAsync();
        vm.BoundLayerOptionSummary = "previous summary";
        vm.DxfRegularSourceHint = "previous hint";
        using var trace = new LayerPublicationTrace(vm);

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(ExpectedPublicationEvents(reload), trace.Events);
        Assert.True(trace.SameThreadAndSender);
        Assert.True(trace.PreservedPadsUntilFilter);
        Assert.Equal("beta", vm.SelectedBoundLayerOption.Name);
        Assert.Equal("alpha", vm.SelectedRegularSourceLayerOption.Name);
        Assert.Equal("alpha", vm.DxfEditTargetLayerName);
        Assert.Equal("alpha", vm.DxfEditRotationLayerName);
        Assert.Equal("Reference layer 'alpha': pads=1, matches X*Y=1*1.", vm.DxfRegularSourceHint);
        Assert.True(vm.LayerToggles.Single(static toggle => toggle.Name == "alpha").IsSelected);
        Assert.Equal("beta", Assert.Single(vm.CadPads).Layer);
    }

    private static List<string> ExpectedPublicationEvents(bool reload)
    {
        var events = new List<string> { "changing:LayerToggles", "changed:LayerToggles" };
        if (!reload) events.AddRange(["changing:HasCadLayers", "changed:HasCadLayers"]);
        events.AddRange([
            "changing:BoundLayerOptions", "changed:BoundLayerOptions",
            "changing:SelectedBoundLayerOption", "changed:SelectedBoundLayerOption",
            "changing:BoundLayerOptionSummary", "changed:BoundLayerOptionSummary",
            "changing:RegularSourceLayerOptions", "changed:RegularSourceLayerOptions",
            "changing:SelectedRegularSourceLayerOption", "changed:SelectedRegularSourceLayerOption",
            "changing:DxfEditLayerOptions", "changed:DxfEditLayerOptions",
            "changing:DxfEditTargetLayerName", "changed:DxfEditSelectionSummary", "changed:DxfEditTargetLayerName",
            "changing:DxfEditRotationLayerName", "changed:DxfEditSelectionSummary", "changed:DxfEditRotationLayerName",
            "changed:DxfEditSelectionSummary",
            "changing:DxfRegularSourceHint", "changed:DxfRegularSourceHint",
            "changed:AreAllCadLayersSelected", "changed:AreNoCadLayersSelected", "changed:AreSomeCadLayersSelected",
            "changed:IsCadLayerBulkToggleChecked", "changed:CadLayerBulkToggleText", "changed:CadLayerBulkToggleToolTip",
            "changing:CadPads", "changed:CadPads"]);
        return events;
    }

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
        AssertBefore(trace.Events, "match", "assignment");
        AssertBefore(trace.Events, "match", "downstream");
        AssertBefore(trace.Events, "downstream", "rebuild");
        AssertBefore(trace.Events, "undo", "rebuild");
        Assert.True(trace.RebuildPendingAtUndo[0]);
        AssertBefore(trace.Events, "undo", "aggregate");
        Assert.Equal(AggregateNames(), trace.AggregateEvents);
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

    /// <summary>Layer changes remove hidden pads from the canvas and the next DXF edit.</summary>
    [AvaloniaTheory]
    [InlineData("solo")]
    [InlineData("quick")]
    [InlineData("toggle")]
    [InlineData("category")]
    [InlineData("all")]
    [InlineData("undo")]
    public async Task HidingLayers_KeepsOnlyVisiblePadsSelectedAsync(string entry)
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        vm.RecalcBoundsOnLayerFilter = false;
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = cascade.YChannels = 1;
        vm.UseAsReferenceLayer(vm.LayerToggles.Single(static row => row.Name == "signal-b"));
        await vm.WaitForGridRebuildIdleAsync();
        var frame = vm.LayerToggles.Single(static row => row.Name == "frame");
        var signal = vm.LayerToggles.Single(static row => row.Name == "signal-a");
        int sensor = vm.CadPads.First(pad => pad.Layer == frame.Name).Id;
        int other = Assert.Single(vm.CadPads, pad => pad.Layer == signal.Name).Id;
        int reference = Assert.Single(vm.DxfWorkspace.ReferencePads.Keys);
        int regular = Assert.Single(vm.RegularPads).RegularPadId;
        if (entry == "undo")
        {
            frame.IsSelected = false;
            vm.SelectAllLayers();
        }
        var canvas = new SelectionLayerCanvasProbe();
        vm.CanvasHost = canvas;
        int[] selected = entry == "solo" ? [sensor, reference] : [sensor, reference, other];
        canvas.SetSelection(selected, [regular]);
        vm.ApplyCanvasSelection(selected, [regular]);

        if (entry == "undo") vm.Undo();
        else Apply(vm, entry, entry == "solo" ? signal : frame);

        int[] expected = entry switch
        {
            "solo" or "all" => [],
            "category" => [reference],
            _ => [reference, other],
        };
        Assert.Equal(expected.Order(), canvas.SelectedCadIds.Order());
        Assert.Equal(regular, Assert.Single(canvas.SelectedRegularIds));
        Assert.Equal(regular, Assert.Single(vm.SelectedRegularPadIndices));
        if (entry == "solo")
        {
            vm.ApplyCanvasSelection([.. canvas.SelectedCadIds, other], []);
            vm.DeleteSelectedCadPadsCommand.Execute(null);
            await vm.WaitForGridRebuildIdleAsync();
            Assert.Equal(1, vm.DeletedCadPadCount);
            vm.SelectAllLayers();
            Assert.Contains(vm.CadPads, pad => pad.Id == sensor);
        }
    }

    [AvaloniaFact]
    public async Task ReferenceEye_RecordsVisibilityWithoutFilteringOrInvalidatingResults()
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
        Assert.True(source.IsSelected);
        var regular = vm.RegularPads;
        vm.MappingDiagnosticsResult = new MappingDiagnosticsResult("seeded", ["old issue"], true);
        vm.CadOutputFwDiffAssignmentSummary = "seeded assignment";
        vm.HasUnsavedChanges = false;
        using var trace = new VisibilityTrace(vm);
        vm.EnsureNoPendingEdits = () => { trace.Events.Add("guard"); return false; };

        source.IsSelected = false;

        Assert.Null(vm.DxfWorkspace.VisibleReferencePads);
        Assert.Equal("beta", Assert.Single(vm.CadPads).Layer);
        Assert.Same(regular, vm.RegularPads);
        Assert.Contains("dirty", trace.Events);
        Assert.True(vm.CanUndo);
        Assert.Equal(AggregateNames(), trace.AggregateEvents);
        Assert.DoesNotContain("filter", trace.Events);
        Assert.DoesNotContain("rebuild", trace.Events);
        Assert.Equal("seeded assignment", vm.CadOutputFwDiffAssignmentSummary);
        Assert.Equal("seeded", vm.MappingDiagnosticsResult.Summary);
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
        vm.DxfWorkspace.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, true);
        Assert.Equal(["guard"], trace.Events);
        trace.Events.Clear();
        vm.EnsureNoPendingEdits = () => { trace.Events.Add("cancel"); return false; };

        vm.SelectAllLayers();
        vm.DeselectAllLayers();
        vm.ApplyLayerSelection(target, soloSelect: true);
        vm.DxfWorkspace.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, false);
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
            case "category": vm.DxfWorkspace.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, false); break;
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

    private sealed class LayerPublicationTrace : IDisposable
    {
        private readonly FreeformHelperViewModel _vm;
        private readonly int _threadId = Environment.CurrentManagedThreadId;
        private readonly List<LayerToggle> _toggles = [];
        private object? _previousPads;
        private bool _publishing;
        private bool _filtered;

        public LayerPublicationTrace(FreeformHelperViewModel vm)
        {
            _vm = vm;
            vm.PropertyChanging += OnChanging;
            vm.PropertyChanged += OnChanged;
        }

        public List<string> Events { get; } = [];
        public bool SameThreadAndSender { get; private set; } = true;
        public bool PreservedPadsUntilFilter { get; private set; } = true;

        private void OnChanging(object? sender, PropertyChangingEventArgs args)
        {
            if (args.PropertyName == nameof(_vm.LayerToggles))
            {
                _previousPads = _vm.CadPads;
                _publishing = true;
            }
            Observe(sender, "changing:", args.PropertyName);
        }

        private void OnChanged(object? sender, PropertyChangedEventArgs args)
        {
            Observe(sender, "changed:", args.PropertyName);
            if (!_publishing || _filtered) return;
            if (args.PropertyName == nameof(_vm.LayerToggles))
            {
                _toggles.AddRange(_vm.LayerToggles);
                foreach (var toggle in _toggles) toggle.PropertyChanged += OnToggleChanged;
            }
            if (args.PropertyName == nameof(_vm.CadPads)) _filtered = true;
        }

        private void Observe(object? sender, string prefix, string? name)
        {
            if (!_publishing || _filtered) return;
            SameThreadAndSender &= ReferenceEquals(sender, _vm) && Environment.CurrentManagedThreadId == _threadId;
            if (prefix != "changed:" || name != nameof(_vm.CadPads))
                PreservedPadsUntilFilter &= ReferenceEquals(_previousPads, _vm.CadPads);
            if (name is nameof(_vm.LayerToggles) or nameof(_vm.HasCadLayers) or
                nameof(_vm.BoundLayerOptions) or nameof(_vm.SelectedBoundLayerOption) or nameof(_vm.BoundLayerOptionSummary) or
                nameof(_vm.RegularSourceLayerOptions) or nameof(_vm.SelectedRegularSourceLayerOption) or
                nameof(_vm.DxfEditLayerOptions) or nameof(_vm.DxfEditTargetLayerName) or nameof(_vm.DxfEditRotationLayerName) or
                nameof(_vm.DxfEditSelectionSummary) or nameof(_vm.DxfRegularSourceHint) or nameof(_vm.CanUndo) or
                nameof(_vm.CadPads) || (name is not null && AggregateNames().Contains(name, StringComparer.Ordinal)))
                Events.Add(prefix + name);
        }

        private void OnToggleChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (!_filtered && args.PropertyName == nameof(LayerToggle.IsSelected) && sender is LayerToggle { IsSelected: false } toggle)
            {
                SameThreadAndSender &= Environment.CurrentManagedThreadId == _threadId;
                Events.Add("auto-hide:" + toggle.Name);
            }
        }

        public void Dispose()
        {
            _vm.PropertyChanging -= OnChanging;
            _vm.PropertyChanged -= OnChanged;
            foreach (var toggle in _toggles) toggle.PropertyChanged -= OnToggleChanged;
        }
    }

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
