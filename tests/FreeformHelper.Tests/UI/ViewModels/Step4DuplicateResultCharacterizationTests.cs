// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class Step4DuplicateResultCharacterizationTests
{
    private static readonly string[] _summaryChangeOrder =
    [
        "changing:DuplicateDiffSummary", "changed:DuplicateDiffSummary",
        "changed:Step4DuplicateDiffGroups", "changed:HasStep4DuplicateDiffGroups",
    ];
    private static readonly string[] _groupsChangeOrder =
        ["changed:Step4DuplicateDiffGroups", "changed:HasStep4DuplicateDiffGroups"];

    [Fact]
    public void InitialSummaryReportsNoDuplicates()
    {
        var state = new Step4IndexState(() => { });

        Assert.Equal("Duplicate CAD Output FW Diff: none.", state.DuplicateDiffSummary);
    }

    [AvaloniaFact]
    public async Task RefreshPublishesSummaryBeforeGroupsAndSkipsUnchangedSummaryNotificationsAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        await vm.MatchCommand.ExecuteAsync(null);
        Assert.Empty(vm.Step4DuplicateDiffGroups);
        Assert.False(vm.HasStep4DuplicateDiffGroups);
        Assert.Equal("Duplicate CAD Output FW Diff: none.", vm.Step4Index.DuplicateDiffSummary);
        var notifications = new List<string>();
        var states = new List<(string Summary, int GroupCount, bool HasGroups)>();
        void Record(string? name)
        {
            notifications.Add($"changed:{name}");
            states.Add((vm.Step4Index.DuplicateDiffSummary, vm.Step4DuplicateDiffGroups.Count, vm.HasStep4DuplicateDiffGroups));
        }

        var summariesWhileChanging = new List<string>();
        vm.Step4Index.PropertyChanging += (_, change) =>
        {
            notifications.Add($"changing:{change.PropertyName}");
            summariesWhileChanging.Add(vm.Step4Index.DuplicateDiffSummary);
        };
        vm.Step4Index.PropertyChanged += (_, change) => Record(change.PropertyName);
        vm.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(vm.Step4DuplicateDiffGroups) or nameof(vm.HasStep4DuplicateDiffGroups))
            {
                Record(change.PropertyName);
            }
        };

        DxfCharacterizationWorkspace.ShowExternalDuplicateGroup(vm, static _ => true);

        Assert.Equal(_summaryChangeOrder, notifications);
        Assert.Equal("Duplicate CAD Output FW Diff: none.", Assert.Single(summariesWhileChanging));
        Assert.All(states, state => Assert.Equal(("Duplicate Output FW Diff · 2 CAD in 1 group", 1, true), state));
        var firstGroup = Assert.Single(vm.Step4DuplicateDiffGroups);
        notifications.Clear();
        states.Clear();

        DxfCharacterizationWorkspace.ShowExternalDuplicateGroup(vm, static _ => true);

        Assert.Equal(_groupsChangeOrder, notifications);
        Assert.NotSame(firstGroup, Assert.Single(vm.Step4DuplicateDiffGroups));
        Assert.All(states, state => Assert.Equal(("Duplicate Output FW Diff · 2 CAD in 1 group", 1, true), state));
    }

    [AvaloniaFact]
    public async Task ClearStep4KeepsDuplicateGroupsAndSummaryAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        await vm.MatchCommand.ExecuteAsync(null);
        DxfCharacterizationWorkspace.ShowExternalDuplicateGroup(vm, static _ => true);
        var group = Assert.Single(vm.Step4DuplicateDiffGroups);

        vm.IndexMappingProgress = 0.5d;

        vm.ClearStep4ResultCommand.Execute(null);

        Assert.Equal(0d, vm.IndexMappingProgress);
        Assert.Same(group, Assert.Single(vm.Step4DuplicateDiffGroups));
        Assert.True(vm.HasStep4DuplicateDiffGroups);
        Assert.Equal("Duplicate Output FW Diff · 2 CAD in 1 group", vm.Step4Index.DuplicateDiffSummary);
    }

    [AvaloniaFact]
    public async Task HidingAllCadClearsDuplicateGroupsAndSummaryAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        await vm.MatchCommand.ExecuteAsync(null);
        DxfCharacterizationWorkspace.ShowExternalDuplicateGroup(vm, static _ => true);
        Assert.Single(vm.Step4DuplicateDiffGroups);

        Assert.Single(vm.LayerToggles, static layer => layer.Name == "alpha").IsSelected = false;
        Assert.Single(vm.LayerToggles, static layer => layer.Name == "beta").IsSelected = false;
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Empty(vm.CadPads);
        Assert.Empty(vm.Step4DuplicateDiffGroups);
        Assert.False(vm.HasStep4DuplicateDiffGroups);
        Assert.Equal("Duplicate CAD Output FW Diff: none.", vm.Step4Index.DuplicateDiffSummary);
    }

    [AvaloniaTheory]
    [InlineData("project.json")]
    [InlineData("with-cad.json")]
    public async Task ProjectLoadReplacesPreviousDuplicateGroupsAndSummaryAsync(string fileName)
    {
        using var files = new LoadingModeTestScope();
        await files.SaveAsync();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        await vm.MatchCommand.ExecuteAsync(null);
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("with-cad.json"));
        Assert.True(await vm.SaveProjectAsync());
        DxfCharacterizationWorkspace.ShowExternalDuplicateGroup(vm, static _ => true);
        Assert.Single(vm.Step4DuplicateDiffGroups);
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = false };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;

        var loaded = await vm.LoadProjectFromPathAsync(files.PathFor(fileName));
        await vm.WaitForGridRebuildIdleAsync();
        await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName)
            .WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(loaded.IsLoaded);
        Assert.Empty(vm.Step4DuplicateDiffGroups);
        Assert.False(vm.HasStep4DuplicateDiffGroups);
        Assert.Equal("Duplicate CAD Output FW Diff: none.", vm.Step4Index.DuplicateDiffSummary);
    }
}
