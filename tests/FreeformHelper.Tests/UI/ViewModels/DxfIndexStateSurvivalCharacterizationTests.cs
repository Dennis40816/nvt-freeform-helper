// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfIndexStateSurvivalCharacterizationTests
{
    [AvaloniaTheory]
    [InlineData("set", 38)]
    [InlineData("clear", null)]
    [InlineData("offset", 39)]
    public async Task UndoSavedOutputIndexEdit_MarksUnsavedAndRefreshesDependentsAsync(string edit, int? savedIndex)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var id = vm.CadPads[0].Id;
        vm.SetCadOutputFwDiffIndexOverride(id, 37);
        switch (edit)
        {
            case "set":
                vm.SetCadOutputFwDiffIndexOverride(id, 38);
                break;
            case "clear":
                vm.ClearCadOutputFwDiffIndexOverride(id);
                break;
            case "offset":
                vm.ApplyCanvasSelection([id], []);
                vm.Step4Index.ShiftDelta = 2m;
                vm.OffsetSelectedCadOutputFwDiffIndicesCommand.Execute(null);
                break;
        }

        Assert.Equal(savedIndex, vm.GetCadOutputFwDiffIndexOverride(id));
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        Assert.False(vm.HasUnsavedChanges);
        vm.NotchExportSummary = "Previous export completed.";
        var revision = vm.SimulationWorkspaceSourceRevision;

        vm.UndoCommand.Execute(null);

        Assert.Equal(37, vm.GetCadOutputFwDiffIndexOverride(id));
        Assert.True(vm.TryGetCadOutputFwDiffIndex(id, out var restored));
        Assert.Equal(37, restored);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.SimulationWorkspaceSourceRevision > revision);
        Assert.Equal("Notch export: not run.", vm.NotchExportSummary);
    }

    [AvaloniaFact]
    public async Task OpeningAnotherDxfClearsPadAssignmentsAndLoadingTheSavedProjectRestoresThemAsync()
    {
        using var files = new LoadingModeTestScope();
        using var next = new DxfEditingBehaviorTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var overrideId = vm.CadPads[0].Id;
        var anchorId = vm.CadPads[1].Id;
        vm.SetCadOutputFwDiffIndexOverride(overrideId, 37);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(anchorId);
        AssertIndexChoices(vm, overrideId, anchorId);
        Assert.True(await vm.SaveProjectAsync());

        await next.OpenAsync(vm, ("first", 1, 1, 9, 9), ("second", 21, 1, 29, 9));

        Assert.Contains(vm.CadPads, static pad => pad.Layer == "first");
        Assert.Contains(vm.CadPads, pad => pad.Id == overrideId);
        Assert.Null(vm.GetCadOutputFwDiffIndexOverride(overrideId));
        Assert.Empty(vm.CadOutputFwDiffIndexOverrideCadIds);
        Assert.False(vm.IsCadOutputFwDiffIndexAnchorCadPad(anchorId));
        Assert.Empty(vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas);
        Assert.Equal(-1m, vm.CadOutputFwDiffIndexAnchorCadId);

        await vm.LoadProjectCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        AssertIndexChoices(vm, overrideId, anchorId);
    }

    [AvaloniaFact]
    public async Task ImportDropsPadUndoAndPreservesInterleavedSettingsInOrderAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var showCad = vm.ShowCad;
        var overlay = vm.ShowDiffIndexOverlay;
        var id = vm.CadPads[0].Id;
        vm.ShowCad = !showCad;
        vm.SetCadOutputFwDiffIndexOverride(id, 37);
        vm.ShowDiffIndexOverlay = !overlay;
        vm.ClearCadOutputFwDiffIndexOverride(id);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(id);

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);

        Assert.True(vm.UndoCommand.CanExecute(null));
        vm.UndoCommand.Execute(null);
        Assert.Equal(overlay, vm.ShowDiffIndexOverlay);
        Assert.Equal(!showCad, vm.ShowCad);
        vm.UndoCommand.Execute(null);
        Assert.Equal(showCad, vm.ShowCad);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public async Task LayerChangeAndHideUndo_KeepOverrideAndAnchorThroughProjectRoundTripAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var overrideId = Assert.Single(vm.CadPads, static pad => pad.Layer == "alpha").Id;
        var anchorId = Assert.Single(vm.CadPads, static pad => pad.Layer == "beta").Id;
        vm.SetCadOutputFwDiffIndexOverride(overrideId, 37);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(anchorId);
        AssertIndexChoices(vm, overrideId, anchorId);

        var anchorLayer = Assert.Single(vm.LayerToggles, static layer => layer.Name == "beta");
        anchorLayer.IsSelected = false;
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(37, vm.GetCadOutputFwDiffIndexOverride(overrideId));
        Assert.Empty(vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas);
        Assert.Equal((decimal)anchorId, vm.CadOutputFwDiffIndexAnchorCadId);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        AssertSavedChoices(files, overrideId, anchorId);
        anchorLayer.IsSelected = true;
        await WaitForGridRebuildAsync(vm);
        AssertIndexChoices(vm, overrideId, anchorId);

        await SelectCadPadsAsync(vm, [overrideId]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.DoesNotContain(vm.CadPads, pad => pad.Id == overrideId);
        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(0, vm.DeletedCadPadCount);
        AssertIndexChoices(vm, overrideId, anchorId);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        AssertSavedChoices(files, overrideId, anchorId);

        var loaded = files.CreateViewModel();
        await loaded.LoadProjectCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(loaded);

        AssertIndexChoices(loaded, overrideId, anchorId);
        Assert.Equal(0, loaded.DeletedCadPadCount);
        Assert.Equal(2, loaded.CadPads.Count);
        Assert.False(loaded.CanUndo);
    }

    private static void AssertIndexChoices(FreeformHelperViewModel vm, int overrideId, int anchorId)
    {
        Assert.Equal(37, vm.GetCadOutputFwDiffIndexOverride(overrideId));
        Assert.True(vm.TryGetCadOutputFwDiffIndex(overrideId, out var assigned));
        Assert.Equal(37, assigned);
        Assert.Equal(overrideId, Assert.Single(vm.CadOutputFwDiffIndexOverrideCadIds));
        Assert.True(vm.IsCadOutputFwDiffIndexAnchorCadPad(anchorId));
        Assert.Equal(anchorId, Assert.Single(vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas));
        Assert.Equal((decimal)anchorId, vm.CadOutputFwDiffIndexAnchorCadId);
    }

    private static void AssertSavedChoices(LoadingModeTestScope files, int overrideId, int anchorId)
    {
        var project = JsonProjectStore.Load(files.PathFor("project.json"));
        var manual = Assert.Single(project.CadOutputFwDiffIndexOverrides);
        Assert.Equal(overrideId, manual.Key);
        Assert.Equal(37, manual.Value);
        var anchor = Assert.Single(project.CadOutputFwDiffIndexAnchorCadPadByIc);
        Assert.Equal(0, anchor.Key);
        Assert.Equal(anchorId, anchor.Value);
    }
}
