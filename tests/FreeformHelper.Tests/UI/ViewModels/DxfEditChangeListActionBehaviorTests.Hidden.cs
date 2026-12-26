// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;
using static FreeformHelper.Tests.SuppressedWorkspaceBehaviorTests;

namespace FreeformHelper.Tests;

public sealed partial class DxfEditChangeListActionBehaviorTests
{
    /// <summary>The complete selection starts from an invalid reference count and is restored in one edit.</summary>
    [AvaloniaFact]
    public async Task RestoreSelectedHiddenRows_DoesNotValidateAnIntermediateCountAsync()
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("cells", 0, 0, 20, 20), ("cells", 20, 0, 40, 20), ("cells", 40, 0, 60, 20));
        int[] hidden = vm.CadPads.Take(2).Select(static pad => pad.Id).ToArray();
        await SelectCadPadsAsync(vm, hidden);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        vm.UseAsReferenceLayer(vm.LayerToggles.Single(static row => row.Name == "cells"));
        await WaitForGridRebuildAsync(vm);
        int remaining = Assert.Single(vm.DxfWorkspace.ReferencePads.Keys);
        DxfEditChangeListViewModel changes = await OpenChangesAsync(vm, DxfEditChangeKind.Hidden);
        changes.AreAllVisibleRowsSelected = true;

        changes.ApplySelectedEntriesCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Empty(changes.Rows);
        Assert.Equal(3, vm.DxfWorkspace.ReferencePads.Count);
        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(remaining, Assert.Single(vm.DxfWorkspace.ReferencePads.Keys));
        Assert.Equal(2, vm.DeletedCadPadCount);
    }

    /// <summary>Undo restores the hidden output as well as its merge and the independent manual hide.</summary>
    [AvaloniaFact]
    public async Task RestoreSelectedHiddenRows_UndoRestoresHiddenMergeAndManualHideTogetherAsync()
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("signal", 0, 0, 10, 20), ("signal", 8, 0, 20, 20), ("signal", 20, 0, 40, 20));
        int[] original = vm.CadPads.Select(static pad => pad.Id).Order().ToArray();
        await SelectCadPadsAsync(vm, vm.CadPads.Where(static pad => pad.Bounds.MinX < 20).Select(static pad => pad.Id).ToArray());
        vm.CombineSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        int output = Assert.Single(vm.CadPads, pad => !original.Contains(pad.Id)).Id;
        await SelectCadPadsAsync(vm, vm.CadPads.Select(static pad => pad.Id).ToArray());
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        DxfEditChangeListViewModel changes = await OpenChangesAsync(vm, DxfEditChangeKind.Hidden);
        changes.AreAllVisibleRowsSelected = true;

        changes.ApplySelectedEntriesCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Empty(changes.Rows);
        Assert.Equal(original, vm.CadPads.Select(static pad => pad.Id).Order());
        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        changes.RefreshCommand.Execute(null);
        Assert.Empty(vm.CadPads);
        Assert.Equal(1, vm.CombinedCadPadCount);
        Assert.Equal(original.Append(output).Order(), changes.Rows.Select(static row => row.CadPadId).Order());
    }

    /// <summary>Both sources of extra reference pads preserve a ready grid and the original edit.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RestoringDuplicateOrClearingMerge_RejectsExtraReferencePadAsync(bool duplicate)
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("cells", 0, 0, 20, 20), ("cells", duplicate ? 0 : 8, 0, 20, 20), ("cells", 20, 0, 40, 20));
        if (!duplicate)
        {
            await SelectCadPadsAsync(vm, vm.CadPads.Where(static pad => pad.Bounds.MinX < 20).Select(static pad => pad.Id).ToArray());
            vm.CombineSelectedCadPadsCommand.Execute(null);
        }

        vm.UseAsReferenceLayer(vm.LayerToggles.Single(static row => row.Name == "cells"));
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(2, vm.RegularPads.Count);
        int[] before = vm.DxfWorkspace.ReferencePads.Keys.Order().ToArray();
        DxfEditChangeKind kind = duplicate ? DxfEditChangeKind.Duplicate : DxfEditChangeKind.Combined;
        DxfEditChangeListEntry entry = Assert.Single(vm.DxfEdit.BuildDxfEditChangeEntries(), row => row.Kind == kind);
        vm.HasUnsavedChanges = false;

        vm.DxfEdit.ApplyDxfEditChangeEntries([entry]);
        await WaitForGridRebuildAsync(vm);

        Assert.Contains("needs 2 pads and would have 3", vm.StatusText, StringComparison.Ordinal);
        Assert.False(vm.HasUnsavedChanges);
        Assert.Equal(before, vm.DxfWorkspace.ReferencePads.Keys.Order());
        Assert.Equal(2, vm.RegularPads.Count);
        Assert.Equal(entry.ActionLabel, Assert.Single(vm.DxfEdit.BuildDxfEditChangeEntries(), row => row.Kind == kind).ActionLabel);
    }

    [AvaloniaFact]
    public async Task RestoreHiddenRow_RestoresOnlyThatPadAndUndoHidesItAgainAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        var originals = vm.CadPads.OrderBy(static pad => pad.Id).ToArray();
        Assert.Equal(2, originals.Length);
        await SelectCadPadsAsync(vm, [originals[0].Id]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await SelectCadPadsAsync(vm, [originals[1].Id]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        var changes = await OpenChangesAsync(vm, DxfEditChangeKind.Hidden);
        var target = Assert.Single(changes.Rows, row => row.CadPadId == originals[0].Id);
        changes.SelectEntryCommand.Execute(target);
        Assert.False(changes.FocusSelectedEntryCommand.CanExecute(null));

        changes.ApplySelectedEntryCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);

        var restored = Assert.Single(vm.CadPads);
        Assert.Equal(originals[0].Id, restored.Id);
        Assert.Equal(originals[0].Layer, restored.Layer);
        Assert.Equal(originals[0].Polygon.Vertices.ToArray(), restored.Polygon.Vertices.ToArray());
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.Equal(originals[1].Id, Assert.Single(changes.Rows).CadPadId);

        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        changes.RefreshCommand.Execute(null);

        Assert.Empty(vm.CadPads);
        Assert.Equal(2, vm.DeletedCadPadCount);
        Assert.Equal(originals.Select(static pad => pad.Id), changes.Rows.Select(static row => row.CadPadId));
    }

    [AvaloniaFact]
    public async Task ClearGroup_FromHiddenSourceRow_PreservesOtherGroupAndManualHideAndCanUndoAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new WorkspaceFixture();
        var path = CreateTempDxfFile(
            ("signal", 0, 0, 10, 20), ("signal", 8, 0, 18, 20),
            ("signal", 40, 0, 50, 20), ("signal", 48, 0, 58, 20), ("signal", 80, 0, 90, 20));
        try
        {
            var vm = fixture.CreateViewModel();
            vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(path);
            await vm.OpenDxfCommand.ExecuteAsync(null);
            var ids = vm.CadPads.OrderBy(static pad => pad.Bounds.MinX).Select(static pad => pad.Id).ToArray();
            Assert.Equal(5, ids.Length);
            await SelectCadPadsAsync(vm, [ids[0], ids[1]]);
            vm.CombineSelectedCadPadsCommand.Execute(null);
            await SelectCadPadsAsync(vm, [ids[2], ids[3]]);
            vm.CombineSelectedCadPadsCommand.Execute(null);
            await SelectCadPadsAsync(vm, [ids[4]]);
            vm.DeleteSelectedCadPadsCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);
            var combinedIds = vm.CadPads.Select(static pad => pad.Id).Order().ToArray();
            Assert.Equal(2, combinedIds.Length);
            var remainingOutputId = Assert.Single(vm.CadPads, static pad => pad.Bounds.MinX > 30).Id;
            var changes = await OpenChangesAsync(vm, DxfEditChangeKind.Hidden);
            var source = Assert.Single(changes.Rows, row => row.CadPadId == ids[0]);
            Assert.Equal("Hidden by merge", source.StatusText);
            Assert.Equal("Clear group", source.ActionLabel);
            Assert.False(source.CanFocus);
            changes.SelectEntryCommand.Execute(source);

            changes.ApplySelectedEntryCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);

            Assert.Equal(1, vm.CombinedCadPadCount);
            Assert.Equal(3, vm.DeletedCadPadCount);
            Assert.Equal(new[] { ids[0], ids[1], remainingOutputId }.Order(),
                vm.CadPads.Select(static pad => pad.Id).Order());
            Assert.Equal(ids.Skip(2).Order(), changes.Rows.Select(static row => row.CadPadId).Order());
            changes.SetCombinedKindCommand.Execute(null);
            var remaining = Assert.Single(changes.Rows);
            Assert.Equal(remainingOutputId, remaining.CadPadId);
            Assert.True(remaining.CanApply);

            vm.UndoCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);
            changes.RefreshCommand.Execute(null);
            changes.SetHiddenKindCommand.Execute(null);

            Assert.Equal(combinedIds, vm.CadPads.Select(static pad => pad.Id).Order().ToArray());
            Assert.Equal(2, vm.CombinedCadPadCount);
            Assert.Equal(5, vm.DeletedCadPadCount);
            Assert.Equal(ids.Order(), changes.Rows.Select(static row => row.CadPadId).Order());
        }
        finally
        {
            File.Delete(path);
        }
    }
}
