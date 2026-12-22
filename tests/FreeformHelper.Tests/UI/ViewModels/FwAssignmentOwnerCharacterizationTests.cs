// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.ViewModelPropertyTestHarness;

namespace FreeformHelper.Tests;

/// <summary>Pins the FW assignment setter transitions, the load and save path, and the hint list publication through the root entries.</summary>
[Collection("HeadlessUiSerial")]
[Trait("Category", "Characterization")]
public sealed class FwAssignmentOwnerCharacterizationTests
{
    private const string Start = nameof(FreeformHelperViewModel.CadOutputFwDiffIndexStart);
    private const string Mode = nameof(FreeformHelperViewModel.CadOutputFwDiffAutoMode);
    private const string ModeOption = nameof(FreeformHelperViewModel.SelectedCadOutputFwDiffAutoModeOption);
    private const string Anchor = nameof(FreeformHelperViewModel.CadOutputFwDiffIndexAnchorCadId);
    private const string Overlay = nameof(FreeformHelperViewModel.ShowDiffIndexOverlay);
    private const string Summary = nameof(FreeformHelperViewModel.CadOutputFwDiffAssignmentSummary);
    private const string OverrideHints = nameof(FreeformHelperViewModel.CadOutputFwDiffIndexOverrideCadIds);
    private const string AnchorHints = nameof(FreeformHelperViewModel.CadOutputFwDiffIndexAnchorCadIdsForCanvas);

    [AvaloniaFact]
    public void AnchorAboveTheLimit_ClampsThenRejectsTheInvisibleCadInsideTheOuterNotification()
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        var trace = Trace(vm, Anchor);

        vm.CadOutputFwDiffIndexAnchorCadId = 3_000_000_000m;

        Assert.Equal<(string, object)>(
        [
            ("changing:" + Anchor, -1m), ("changing:" + Anchor, 3_000_000_000m), ("changing:" + Anchor, 2_000_000_000m),
            ("changed:" + Anchor, -1m), ("changed:" + Anchor, -1m), ("changed:" + Anchor, -1m),
        ], trace);
        Assert.Equal("CAD Output FW Diff anchor ignored: CAD 2000000000 is not visible.", vm.StatusText);
        Assert.True(vm.HasUnsavedChanges);
        vm.Undo();
        Assert.Equal(-1m, vm.CadOutputFwDiffIndexAnchorCadId);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public void AnchorBelowTheLimit_ClampsToTheSentinelAndClearsTheStoredAnchors()
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        var project = FreeformHelperViewModelPrivateAccess.ProjectFile(vm);
        project.CadOutputFwDiffIndexAnchorCadPadByIc[1] = 42;
        project.CadOutputFwDiffIndexAnchorCadPadId = 7;
        var trace = Trace(vm, Anchor);

        vm.CadOutputFwDiffIndexAnchorCadId = -9m;

        Assert.Equal<(string, object)>(
        [
            ("changing:" + Anchor, -1m), ("changing:" + Anchor, -9m), ("changed:" + Anchor, -1m), ("changed:" + Anchor, -1m),
        ], trace);
        Assert.Empty(project.CadOutputFwDiffIndexAnchorCadPadByIc);
        Assert.Null(project.CadOutputFwDiffIndexAnchorCadPadId);
        Assert.Equal("CAD Output FW Diff anchor cleared for all ICs.", vm.StatusText);
    }

    [AvaloniaFact]
    public void ModeAndOptionEntries_KeepTheirOwnNotificationOrder()
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        var names = new List<string>();
        vm.PropertyChanging += (_, args) => Record("changing:", args.PropertyName);
        vm.PropertyChanged += (_, args) => Record("changed:", args.PropertyName);

        vm.CadOutputFwDiffAutoMode = CadOutputFwDiffAutoMode.StrictUnique;

        Assert.Equal(["changing:" + Mode, "changed:" + ModeOption, "changed:" + Mode], names);
        names.Clear();
        vm.SelectedCadOutputFwDiffAutoModeOption =
            vm.CadOutputFwDiffAutoModeOptions.Single(static option => option.Value == CadOutputFwDiffAutoMode.BestMatchDirect);

        Assert.Equal(["changing:" + Mode, "changed:" + Mode, "changed:" + ModeOption], names);
        vm.Undo();
        Assert.Equal(CadOutputFwDiffAutoMode.StrictUnique, vm.CadOutputFwDiffAutoMode);
        vm.Undo();
        Assert.Equal(CadOutputFwDiffAutoMode.BestMatchDirect, vm.CadOutputFwDiffAutoMode);
        Assert.False(vm.CanUndo);

        void Record(string phase, string? name)
        {
            if (name is Mode or ModeOption) names.Add(phase + name);
        }
    }

    [AvaloniaTheory]
    [InlineData(Start, "CAD Output FW Diff start")]
    [InlineData(Mode, "CAD Output FW Diff auto mode")]
    [InlineData(Anchor, "CAD Output FW Diff anchor")]
    [InlineData(Overlay, "Toggle CAD Output FW Diff overlay")]
    public void Undo_NamesTheSettingAndKeepsLaterEditsOfTheOthers(string name, string description)
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        var start = Read(vm, name);
        Write(vm, name, name switch
        {
            Mode => CadOutputFwDiffAutoMode.StrictUnique,
            Overlay => false,
            _ => 3m,
        });
        var other = name == Overlay ? Start : Overlay;
        object later = name == Overlay ? 9m : false;
        using (FreeformHelperViewModelPrivateAccess.SettingsSuppression(vm).EnterSettingsLoading()) Write(vm, other, later);

        vm.Undo();

        Assert.Equal(start, Read(vm, name));
        Assert.Equal(later, Read(vm, other));
        Assert.Equal("Undo: " + description, vm.StatusText);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public void EditsWhileSettingsLoad_KeepTheRawValuesWithoutUndoDirtyOrAnchorCommit()
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        var project = FreeformHelperViewModelPrivateAccess.ProjectFile(vm);
        project.CadOutputFwDiffIndexAnchorCadPadByIc[1] = 42;
        vm.HasUnsavedChanges = false;
        var status = vm.StatusText;

        using (FreeformHelperViewModelPrivateAccess.SettingsSuppression(vm).EnterSettingsLoading())
        {
            vm.CadOutputFwDiffIndexStart = -5m;
            vm.CadOutputFwDiffAutoMode = CadOutputFwDiffAutoMode.StrictUnique;
            vm.CadOutputFwDiffIndexAnchorCadId = -9m;
            vm.ShowDiffIndexOverlay = false;
        }

        Assert.Equal((-5m, CadOutputFwDiffAutoMode.StrictUnique, -9m, false),
            (vm.CadOutputFwDiffIndexStart, vm.CadOutputFwDiffAutoMode, vm.CadOutputFwDiffIndexAnchorCadId, vm.ShowDiffIndexOverlay));
        Assert.Equal(42, Assert.Single(project.CadOutputFwDiffIndexAnchorCadPadByIc).Value);
        Assert.Equal(status, vm.StatusText);
        Assert.False(vm.CanUndo);
        Assert.False(vm.HasUnsavedChanges);
    }

    [AvaloniaTheory]
    [InlineData(true, 42)]
    [InlineData(false, 7)]
    public async Task Load_ReplacesStartThenModeThenAnchorAndSaveRoundsTheStart(bool hasPerIcAnchor, int expectedAnchor)
    {
        using var scope = new ProjectLoadCharacterizationScope();
        await SaveStoredProjectAsync(scope, hasPerIcAnchor);
        var vm = scope.CreateViewModel();
        var trace = Trace(vm, Start, Mode, Anchor);

        var result = await vm.LoadProjectFromPathAsync(scope.PathFor("stored.json"));

        Assert.True(result.IsLoaded, result.Message);
        Assert.Equal<(string, object)>(
        [
            ("changing:" + Start, 0m), ("changed:" + Start, 3m),
            ("changing:" + Mode, CadOutputFwDiffAutoMode.BestMatchDirect), ("changed:" + Mode, CadOutputFwDiffAutoMode.StrictUnique),
            ("changing:" + Anchor, -1m), ("changed:" + Anchor, (decimal)expectedAnchor),
        ], trace);
        Assert.False(vm.CanUndo);
        Assert.False(vm.HasUnsavedChanges);
        vm.CadOutputFwDiffIndexStart = 4.6m;
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(scope.PathFor("saved.json"));

        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);

        var saved = JsonProjectStore.Load(scope.PathFor("saved.json"));
        Assert.Equal((5, CadOutputFwDiffAutoMode.StrictUnique),
            (saved.Settings.IndexMapping.CadOutputFwDiffStartIndex, saved.Settings.IndexMapping.CadOutputFwDiffAutoMode));
        Assert.Equal(7, saved.CadOutputFwDiffIndexAnchorCadPadId);
        Assert.Equal(hasPerIcAnchor ? [42] : [], saved.CadOutputFwDiffIndexAnchorCadPadByIc.Values);
        Assert.Equal(4.6m, vm.CadOutputFwDiffIndexStart);
    }

    [AvaloniaFact]
    public async Task Rebuild_PublishesNewHintListsInOrderAndAnEmptyInputResetsThem()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await DxfIndexingBoundaryTestWorkspace.OpenAsync(files);
        var overridden = vm.CadPads.Single(static pad => pad.Layer == "left-a").Id;
        var anchor = vm.CadPads.Single(static pad => pad.Layer == "right-b").Id;
        vm.SetCadOutputFwDiffIndexOverride(overridden, 37);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(anchor);
        var pads = vm.CadPads.ToArray();
        var (oldOverrides, oldAnchors, oldSummary) =
            (vm.CadOutputFwDiffIndexOverrideCadIds, vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas, vm.CadOutputFwDiffAssignmentSummary);
        var trace = Trace(vm, OverrideHints, AnchorHints, Summary);

        FreeformHelperViewModelPrivateAccess.UpdateCadOutputFwDiffIndexing(vm, pads);

        // Equal content still publishes new lists. The unchanged summary text stays silent.
        var (overrides, anchors) = (vm.CadOutputFwDiffIndexOverrideCadIds, vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas);
        AssertTrace(trace, (OverrideHints, oldOverrides, overrides), (AnchorHints, oldAnchors, anchors));
        Assert.NotSame(oldOverrides, overrides);
        Assert.NotSame(oldAnchors, anchors);
        Assert.Equal(overridden, Assert.Single(overrides));
        Assert.Equal(anchor, Assert.Single(anchors));
        trace.Clear();

        FreeformHelperViewModelPrivateAccess.UpdateCadOutputFwDiffIndexing(vm, []);

        AssertTrace(trace, (OverrideHints, overrides, vm.CadOutputFwDiffIndexOverrideCadIds),
            (AnchorHints, anchors, vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas),
            (Summary, oldSummary, "CAD Output FW Diff assignment: no CAD output pads."));
        Assert.Empty(vm.CadOutputFwDiffIndexOverrideCadIds);
        Assert.Empty(vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas);
    }

    [AvaloniaFact]
    public async Task UndoAnchor_CommitsThePreviousSelectionAgainAndTheSentinelClearsEveryIc()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await DxfIndexingBoundaryTestWorkspace.OpenAsync(files);
        var left = vm.CadPads.Single(static pad => pad.Layer == "left-b").Id;
        var right = vm.CadPads.Single(static pad => pad.Layer == "right-b").Id;
        vm.SetCadOutputFwDiffIndexAnchorCadPad(right);
        vm.SetCadOutputFwDiffIndexAnchorCadPad(left);

        vm.Undo();

        // Characterization: the undo restores the selected anchor only, so the anchor of the other IC stays.
        Assert.Equal((decimal)right, vm.CadOutputFwDiffIndexAnchorCadId);
        Assert.Equal([left, right], vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas);
        Assert.Equal("Undo: CAD Output FW Diff anchor", vm.StatusText);
        vm.Undo();
        Assert.Equal(-1m, vm.CadOutputFwDiffIndexAnchorCadId);
        Assert.Empty(vm.CadOutputFwDiffIndexAnchorCadIdsForCanvas);
        Assert.Empty(FreeformHelperViewModelPrivateAccess.ProjectFile(vm).CadOutputFwDiffIndexAnchorCadPadByIc);
    }

    [AvaloniaFact]
    public void SettingWrittenWhileAnotherSettingIsChanging_IsKept()
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        var overlay = !vm.ShowDiffIndexOverlay;
        vm.PropertyChanging += (_, args) =>
        {
            if (args.PropertyName == Start) vm.ShowDiffIndexOverlay = overlay;
        };

        vm.CadOutputFwDiffIndexStart = 9m;

        Assert.Equal(9m, vm.CadOutputFwDiffIndexStart);
        Assert.Equal(overlay, vm.ShowDiffIndexOverlay);
    }

    private static List<(string Event, object Value)> Trace(FreeformHelperViewModel vm, params string[] names)
    {
        var trace = new List<(string, object)>();
        vm.PropertyChanging += (sender, args) => Record("changing:", sender, args.PropertyName);
        vm.PropertyChanged += (sender, args) => Record("changed:", sender, args.PropertyName);
        return trace;

        void Record(string phase, object? sender, string? name)
        {
            if (name is null || !names.Contains(name, StringComparer.Ordinal)) return;
            Assert.Same(vm, sender);
            trace.Add((phase + name, Read(vm, name)));
        }
    }

    // The lists compare by reference: a list with the same content is a different published value.
    private static void AssertTrace(List<(string Event, object Value)> trace, params (string Name, object Before, object After)[] changes)
    {
        Assert.Equal(changes.SelectMany(static change => new[] { "changing:" + change.Name, "changed:" + change.Name }),
            trace.Select(static entry => entry.Event));
        var values = changes.SelectMany(static change => new[] { change.Before, change.After }).ToArray();
        for (var index = 0; index < values.Length; index++)
        {
            if (values[index] is string text) Assert.Equal(text, trace[index].Value);
            else Assert.Same(values[index], trace[index].Value);
        }
    }

    private static Task SaveStoredProjectAsync(ProjectLoadCharacterizationScope scope, bool hasPerIcAnchor)
    {
        var project = new ProjectFile
        {
            CadOutputFwDiffIndexAnchorCadPadId = 7,
            Settings = new ProjectSettings
            {
                View = new ViewSettings { AutoReplayStep2AfterProjectLoad = false },
                IndexMapping = new IndexMappingSettings
                {
                    CadOutputFwDiffStartIndex = 3,
                    CadOutputFwDiffAutoMode = CadOutputFwDiffAutoMode.StrictUnique,
                },
            },
        };
        if (hasPerIcAnchor) project.CadOutputFwDiffIndexAnchorCadPadByIc[1] = 42;
        return new JsonProjectStore().SaveAsync(scope.PathFor("stored.json"), project, TestContext.Current.CancellationToken);
    }
}
