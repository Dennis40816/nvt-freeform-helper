// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Pins the layer filter effects that the visibility, reload and bounds tests do not cover.</summary>
[Collection("HeadlessUiSerial")]
public sealed class LayerFilterSequenceCharacterizationTests
{
    [AvaloniaFact]
    public async Task FilterWithoutCad_ClearsPadsEditLayersAndDownstreamInOrderWithoutRebuilding()
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        using var lifetime = new SettingsDraftTestScope(vm);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Null(vm.CadDocument.Cad);
        Assert.True(vm.RecalcBoundsOnLayerFilter);
        vm.LayerToggles = new ObservableCollection<LayerToggle>([new LayerToggle("alpha")]);
        vm.DxfEditLayerOptions = new ObservableCollection<string>(["alpha"]);
        vm.CadIndexMaps.OutputFwDiffIndexByCadId[7] = 3;
        vm.CadIndexMaps.DisplayIndexByCadId[7] = 1;
        vm.CadIndexMaps.IcIndexByCadId[7] = 0;
        vm.MappingDiagnosticsResult = new MappingDiagnosticsResult("seeded", ["old issue"], true);
        vm.CadDocument.PublishFilteredCad(new CadPadSet([]));
        vm.CadIndexMaps.AssignmentConflicts = [new CadOutputFwDiffConflict(7, 0, 3)];
        vm.CadIndexMaps.LatestAssignmentDecisionsByCadId = new Dictionary<int, CadOutputFwDiffAssignmentDecision> { [7] = null! };
        vm.MatchLinksForCanvas = [new PadMatchLink(11, 101, 4, 0.5, 1)];
        vm.HasUnsavedChanges = false;
        var events = RecordFirstChanges(vm, nameof(vm.HasUnsavedChanges), nameof(vm.CadPads), nameof(vm.DxfEditLayerOptions),
            nameof(vm.HiddenDxfEditBadgeTooltip), nameof(vm.MatchLinksForCanvas), nameof(vm.MappingDiagnosticsResult), nameof(vm.CanUndo));

        vm.DeselectAllLayers();

        Assert.True(vm.WaitForGridRebuildIdleAsync().IsCompleted);
        Assert.Equal([nameof(vm.HasUnsavedChanges), nameof(vm.CadPads), nameof(vm.DxfEditLayerOptions),
            nameof(vm.HiddenDxfEditBadgeTooltip), nameof(vm.MatchLinksForCanvas), nameof(vm.MappingDiagnosticsResult), nameof(vm.CanUndo)], events);
        Assert.Null(vm.CadDocument.FilteredCad);
        Assert.Empty(vm.CadIndexMaps.AssignmentConflicts);
        Assert.Empty(vm.CadIndexMaps.LatestAssignmentDecisionsByCadId);
        Assert.Empty(vm.MatchLinksForCanvas);
        Assert.Empty(vm.DxfEditLayerOptions);
        Assert.Empty(vm.CadIndexMaps.OutputFwDiffIndexByCadId);
        Assert.Empty(vm.CadIndexMaps.DisplayIndexByCadId);
        // Characterization: the IC map is the only index map that this path keeps.
        Assert.Equal(0, Assert.Single(vm.CadIndexMaps.IcIndexByCadId).Value);
    }

    [AvaloniaFact]
    public async Task ChoosingDxfRegularSourceLayer_HidesTheLayerThenMarksDirtyThenFiltersThenRefreshesTheHint()
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new SuppressedWorkspaceBehaviorTests.WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = 1;
        cascade.YChannels = 1;
        vm.RecalcBoundsOnLayerFilter = false;
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(2, vm.CadPads.Count);
        // The layer choice itself is not a dirty setting, so the dirty flag here comes from the auto-hide.
        vm.HasUnsavedChanges = false;
        var events = RecordFirstChanges(vm, nameof(vm.HasUnsavedChanges), nameof(vm.CadPads), nameof(vm.DxfRegularSourceHint));
        var source = vm.LayerToggles.Single(static toggle => toggle.Name == "alpha");
        source.PropertyChanged += (_, _) => events.Add($"hidden:{vm.CadPads.Count}");

        vm.SelectedRegularSourceLayerOption = vm.RegularSourceLayerOptions.Single(static option => option.Name == "alpha");
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(["hidden:2", nameof(vm.HasUnsavedChanges), nameof(vm.CadPads), nameof(vm.DxfRegularSourceHint)], events);
        Assert.False(source.IsSelected);
        Assert.Equal("beta", Assert.Single(vm.CadPads).Layer);
        Assert.Equal("Reference layer 'alpha': pads=1, matches X*Y=1*1.", vm.DxfRegularSourceHint);
    }

    [AvaloniaFact]
    public async Task LayerChangeWhileSettingsLoad_FiltersPadsWithoutDirtyUndoResetOrRebuild()
    {
        using var fixture = new SuppressedWorkspaceBehaviorTests.WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        Assert.True(vm.RecalcBoundsOnLayerFilter);
        var seeded = new MappingDiagnosticsResult("seeded", ["old issue"], true);
        vm.MappingDiagnosticsResult = seeded;
        vm.HasUnsavedChanges = false;
        var canUndo = vm.CanUndo;
        var regular = vm.RegularPads;

        using (FreeformHelperViewModelPrivateAccess.SettingsSuppression(vm).EnterSettingsLoading())
        {
            vm.LayerToggles.Single(static toggle => toggle.Name == "alpha").IsSelected = false;
        }

        Assert.True(vm.WaitForGridRebuildIdleAsync().IsCompleted);
        Assert.Equal("beta", Assert.Single(vm.CadPads).Layer);
        Assert.Same(regular, vm.RegularPads);
        Assert.Same(seeded, vm.MappingDiagnosticsResult);
        Assert.False(vm.HasUnsavedChanges);
        Assert.Equal(canUndo, vm.CanUndo);
    }

    [AvaloniaFact]
    public async Task RegularSourceLayerShownWhileSettingsLoad_IsHiddenAgainWithoutMarkingDirty()
    {
        using var fixture = new SuppressedWorkspaceBehaviorTests.WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        vm.RecalcBoundsOnLayerFilter = false;
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        vm.SelectedRegularSourceLayerOption = vm.RegularSourceLayerOptions.Single(static option => option.Name == "alpha");
        await vm.WaitForGridRebuildIdleAsync();
        var source = vm.LayerToggles.Single(static toggle => toggle.Name == "alpha");
        Assert.False(source.IsSelected);
        vm.HasUnsavedChanges = false;

        using (FreeformHelperViewModelPrivateAccess.SettingsSuppression(vm).EnterSettingsLoading())
        {
            source.IsSelected = true;
        }

        Assert.False(source.IsSelected);
        Assert.Equal("beta", Assert.Single(vm.CadPads).Layer);
        Assert.False(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task RecalcBoundsOnLayerFilter_RaisesChangingThenChangedOnceFromTheRoot()
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        const string name = nameof(vm.RecalcBoundsOnLayerFilter);

        ViewModelPropertyTestHarness.AssertChangeNotifications(vm, name, false, [name]);
        await vm.WaitForGridRebuildIdleAsync();
    }

    private static List<string> RecordFirstChanges(FreeformHelperViewModel vm, params string[] names)
    {
        var events = new List<string>();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is { } name && names.Contains(name, StringComparer.Ordinal) && !events.Contains(name)) events.Add(name);
        };
        return events;
    }
}
