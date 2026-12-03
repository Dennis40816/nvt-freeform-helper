// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.ViewModelPropertyTestHarness;

namespace FreeformHelper.Tests;

/// <summary>
/// Pins the five layer source selection settings of the main view model: the start values, the change notifications,
/// the unsaved flag, the undo entry and a project file that stays identical, except for its save time,
/// after a save, load and save.
/// </summary>
[Collection("HeadlessUiSerial")]
public sealed class LayerSourceSelectionPropertyTests
{
    // MarksUnsaved is the value after the grid rebuild that the change starts has finished.
    private sealed record Setting(string Name, object NewValue, bool HasUndo, bool MarksUnsaved);

    private static readonly Setting[] _settings =
    [
        new(nameof(FreeformHelperViewModel.HasCadLayers), true, false, false),
        new(nameof(FreeformHelperViewModel.SelectedBoundLayerOption), new BoundLayerOption("LAYER_A", "LAYER_A"), false, true),
        new(nameof(FreeformHelperViewModel.BoundLayerOptionSummary), "changed summary", false, false),
        new(nameof(FreeformHelperViewModel.SelectedRegularSourceLayerOption), new RegularSourceLayerOption("LAYER_B", "LAYER_B"), false, false),
        new(nameof(FreeformHelperViewModel.DxfRegularSourceHint), "changed hint", false, false),
    ];

    public static TheoryData<int> SettingIndexes => new(Enumerable.Range(0, _settings.Length));

    [Fact]
    public void NewViewModel_HasTheLoadedDefaults()
    {
        var vm = new FreeformHelperViewModel();

        Assert.False(vm.HasCadLayers);
        Assert.Equal(new BoundLayerOption(null, "Auto (visible layers)"), vm.SelectedBoundLayerOption);
        Assert.Equal("Hidden bounds layer is still valid.", vm.BoundLayerOptionSummary);
        Assert.Equal(new RegularSourceLayerOption(null, "Select layer"), vm.SelectedRegularSourceLayerOption);
        Assert.Equal("", vm.DxfRegularSourceHint);
    }

    [Theory]
    [MemberData(nameof(SettingIndexes))]
    public void Set_NewValue_RaisesChangingBeforeChangedOnceAndKeepsTheOtherValues(int index)
    {
        var setting = _settings[index];
        var vm = new FreeformHelperViewModel();

        AssertChangeNotifications(vm, setting.Name, setting.NewValue, _settings.Select(item => item.Name));
    }

    [Theory]
    [MemberData(nameof(SettingIndexes))]
    public void Set_SameValue_RaisesNothing(int index)
    {
        var setting = _settings[index];
        AssertSameValueRaisesNothing(vm => Write(vm, setting.Name, Read(vm, setting.Name)));
    }

    [Theory]
    [MemberData(nameof(SettingIndexes))]
    public async Task Set_NewValue_SetsTheUnsavedFlagAsBefore(int index)
    {
        var setting = _settings[index];
        // A bounds layer change marks the project unsaved immediately, before any background rebuild.
        var vm = await SetValueOnCleanProjectAsync(setting.Name, setting.NewValue);
        Assert.Equal(setting.MarksUnsaved, vm.HasUnsavedChanges);
    }

    [Theory]
    [MemberData(nameof(SettingIndexes))]
    public async Task Set_NewValue_AddsAnUndoEntryOnlyWhereTheSettingHasUndo(int index)
    {
        var setting = _settings[index];
        await AssertUndoAsync(setting.Name, setting.NewValue, setting.HasUndo);
    }

    [AvaloniaTheory]
    [MemberData(nameof(SettingIndexes))]
    public async Task LoadProject_SuppressesLayerSelectionSideEffects(int index)
    {
        using var files = new ProjectLoadCharacterizationScope();
        var saved = files.CreateViewModel();
        saved.ShowCad = false;
        Assert.True(await saved.SaveProjectAsync());
        var vm = files.CreateViewModel();
        var setting = _settings[index];
        using var edit = LoadingModeTestScope.OnNextChange(vm, nameof(vm.ShowCad), () =>
        {
            AssertChangeNotifications(vm, setting.Name, setting.NewValue, _settings.Select(item => item.Name));
            Assert.False(vm.HasUnsavedChanges);
            Assert.False(vm.CanUndo);
        });

        var result = await vm.LoadProjectFromPathAsync(files.PathFor("project.json"));

        Assert.True(result.IsLoaded, result.Message);
        Assert.True(edit.WasInvoked);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public async Task SaveLoad_WithCad_RestoresSelectedLayersAndRebuildsPresentationWithoutAddingUndo()
    {
        using var files = new LoadingModeTestScope();
        var saved = await DxfCharacterizationWorkspace.OpenAsync(files);
        using var savedLifetime = new SettingsDraftTestScope(saved);
        saved.SelectedBoundLayerOption = saved.BoundLayerOptions.Single(option => option.Name == "alpha");
        saved.SelectedRegularSourceLayerOption = saved.RegularSourceLayerOptions.Single(option => option.Name == "beta");
        await saved.WaitForGridRebuildIdleAsync();
        saved.BoundLayerOptionSummary = "saved summary";
        saved.DxfRegularSourceHint = "saved hint";
        Assert.True(saved.HasCadLayers);
        Assert.True(await saved.SaveProjectAsync());
        var first = await ReadWithoutSavedAtAsync(files.PathFor("project.json"));
        var vm = files.CreateViewModel();
        using var loadedLifetime = new SettingsDraftTestScope(vm);
        WriteValues(vm, _settings.Select(setting => (setting.Name, setting.NewValue)));
        vm.ActiveAreaWidth = 110m;
        vm.ActiveAreaWidth = 120m;
        await vm.WaitForGridRebuildIdleAsync();
        vm.DxfRegularSourceHint = "hint before load";
        vm.HasUnsavedChanges = false;
        Assert.True(vm.CanUndo);

        var result = await vm.LoadProjectFromPathAsync(files.PathFor("project.json"));

        Assert.True(result.IsLoaded, result.Message);
        AssertRestoredLayers(vm);
        Assert.False(vm.HasUnsavedChanges);
        Assert.True(vm.CanUndo);
        Assert.True(await vm.SaveProjectAsync());
        Assert.Equal(first, await ReadWithoutSavedAtAsync(files.PathFor("project.json")));
        Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        AssertRestoredLayers(vm);
        vm.Undo();
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(110m, vm.ActiveAreaWidth);
    }

    [AvaloniaFact]
    public async Task SaveLoadSave_ChangedValues_WritesTheSameProjectFileExceptTheSaveTime()
    {
        await AssertProjectRoundTripAsync(
            saved => WriteValues(saved, _settings.Select(setting => (setting.Name, RoundTripValue(setting)))),
            vm => AssertValues(vm, _settings
                .Select(setting => (setting.Name, RoundTripValue(setting)))));
    }

    [AvaloniaFact]
    public async Task SetBoundsSourceLayer_InPanelAaMode_MarksUnsavedWithoutGeneration()
    {
        using var files = new SyntheticWorkflowProjectScope();
        var vm = await files.LoadAsync();
        using var lifetime = new SettingsDraftTestScope(vm);
        Assert.True(vm.IsPanelAlignment);
        Assert.False(vm.HasUnsavedChanges);
        var grid = vm.RegularPads;

        vm.SelectedBoundLayerOption = vm.BoundLayerOptions.Single(option => option.Name == "signal-a");

        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.ShouldPromptSaveOnExit());
        Assert.Same(grid, vm.RegularPads);
    }

    [AvaloniaFact]
    public async Task RefreshLayerOptions_OnCleanProject_KeepsProjectClean()
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        using var lifetime = new SettingsDraftTestScope(vm);
        vm.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        vm.SelectedBoundLayerOption = new BoundLayerOption("removed", "removed");
        await vm.WaitForGridRebuildIdleAsync();
        Assert.True(await vm.SaveProjectAsync());
        Assert.False(vm.HasUnsavedChanges);
        var cad = new CadPadSet([TestGeometryFactory.CreateCadPad(1, "alpha", 0, 0, 10, 10)]);

        FreeformHelperViewModelPrivateAccess.UpdateLayerToggles(vm, cad);

        Assert.Contains(vm.BoundLayerOptions, option => option.Name == "alpha");
        Assert.Null(vm.SelectedBoundLayerOption.Name);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.ShouldPromptSaveOnExit());
    }

    // Without CAD the project file does not store the layer source selection, so this round trip keeps the start values.
    private static object RoundTripValue(Setting setting) =>
        setting.Name switch
        {
            nameof(FreeformHelperViewModel.HasCadLayers) => false,
            nameof(FreeformHelperViewModel.SelectedBoundLayerOption) => new BoundLayerOption(null, "Auto (visible layers)"),
            nameof(FreeformHelperViewModel.BoundLayerOptionSummary) => "Hidden bounds layer is still valid.",
            nameof(FreeformHelperViewModel.SelectedRegularSourceLayerOption) => new RegularSourceLayerOption(null, "Select layer"),
            nameof(FreeformHelperViewModel.DxfRegularSourceHint) => "",
            _ => setting.NewValue,
        };

    private static void AssertRestoredLayers(FreeformHelperViewModel vm)
    {
        Assert.True(vm.HasCadLayers);
        Assert.Equal("alpha", vm.SelectedBoundLayerOption.Name);
        Assert.Equal("beta", vm.SelectedRegularSourceLayerOption.Name);
        Assert.Equal("Hidden bounds layer is still valid.", vm.BoundLayerOptionSummary);
        Assert.Equal("", vm.DxfRegularSourceHint);
    }
}
