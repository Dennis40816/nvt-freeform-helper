// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfWorkspaceStateCharacterizationTests
{
    [Fact]
    public void ReplaceOverlapResult_PublishesOldThenNewStateInBindingOrder()
    {
        var vm = new FreeformHelperViewModel();
        var previous = vm.DxfWorkspace.DxfOverlapResult;
        var result = new DxfOverlapResult("DXF warnings: seeded.", ["seeded issue"], [17, 29], [17, 29]);
        var events = new List<string>();
        vm.PropertyChanging += (_, args) =>
        {
            events.Add("changing:" + args.PropertyName);
            Assert.Same(previous, vm.DxfWorkspace.DxfOverlapResult);
        };
        vm.PropertyChanged += (_, args) =>
        {
            events.Add("changed:" + args.PropertyName);
            Assert.Same(result, vm.DxfWorkspace.DxfOverlapResult);
            Assert.Same(result.Issues, vm.DxfWorkspace.DxfOverlapIssues);
            Assert.Same(result.HighlightedCadIds, vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
            Assert.False(vm.HasUnsavedChanges);
        };

        vm.DxfWorkspace.DxfOverlapResult = result;

        Assert.Equal([
            "changing:DxfOverlapResult",
            "changed:DxfOverlapSummary",
            "changed:DxfOverlapIssues",
            "changed:DxfOverlapIssueCount",
            "changed:HasDxfOverlapIssues",
            "changed:DxfOverlapHighlightedCadIds",
            "changed:DxfOverlapResult",
            "changed:DxfCheckHeaderText",
        ], events);
    }

    [Fact]
    public void EqualResultAndSummaryOnlyReplacement_PreserveCollectionsAndSelectiveNotifications()
    {
        var vm = new FreeformHelperViewModel
        {
            DxfWorkspace =
            {
                DxfOverlapResult = new DxfOverlapResult("seeded", ["issue"], [17], [17]),
            },
        };
        var previous = vm.DxfWorkspace.DxfOverlapResult;
        var changes = new List<string?>();
        vm.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        vm.DxfWorkspace.DxfOverlapResult = previous with { };
        Assert.Empty(changes);
        vm.DxfWorkspace.DxfOverlapResult = previous with { Summary = "changed summary" };

        Assert.Equal(["DxfOverlapSummary", "DxfOverlapResult", "DxfCheckHeaderText"], changes);
        Assert.Same(previous.Issues, vm.DxfWorkspace.DxfOverlapIssues);
        Assert.Same(previous.HighlightedCadIds, vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Same(previous.LastCadIds, vm.DxfWorkspace.DxfOverlapResult.LastCadIds);
        Assert.Equal(1, vm.DxfWorkspace.DxfOverlapIssueCount);
        Assert.True(vm.DxfWorkspace.HasDxfOverlapIssues);
        Assert.False(vm.HasUnsavedChanges);
    }

    [Fact]
    public void BusyAndProgress_PublishSynchronousChangesWithoutDirtyingTheProject()
    {
        var vm = new FreeformHelperViewModel
        {
            DxfWorkspace = { IsCheckingDxfOverlap = true, DxfOverlapProgress = 0.75 },
        };
        var events = new List<(string Event, bool Busy, double Progress)>();
        vm.PropertyChanging += (_, args) => Record("changing:" + args.PropertyName);
        vm.PropertyChanged += (_, args) => Record("changed:" + args.PropertyName);

        vm.DxfWorkspace.IsCheckingDxfOverlap = false;
        vm.DxfWorkspace.DxfOverlapProgress = 0.25;
        vm.DxfWorkspace.IsCheckingDxfOverlap = false;
        vm.DxfWorkspace.DxfOverlapProgress = 0.25;

        Assert.Equal([
            ("changing:IsCheckingDxfOverlap", true, 0.75),
            ("changed:IsCheckingDxfOverlap", false, 0.75),
            ("changed:DxfCheckHeaderText", false, 0.75),
            ("changing:DxfOverlapProgress", false, 0.75),
            ("changed:DxfOverlapProgress", false, 0.25),
        ], events);
        Assert.False(vm.HasUnsavedChanges);

        void Record(string name) => events.Add((name, vm.DxfWorkspace.IsCheckingDxfOverlap, vm.DxfWorkspace.DxfOverlapProgress));
    }

    [Fact]
    public void ChildState_IsTheOnlyStateThatTheRootExposesAndForwards()
    {
        var vm = new FreeformHelperViewModel();
        var changes = new List<string?>();
        vm.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        var result = new DxfOverlapResult("seeded", ["issue"], [17], [17]);

        vm.DxfWorkspace.DxfOverlapResult = result;
        vm.DxfWorkspace.IsCheckingDxfOverlap = true;
        vm.DxfWorkspace.DxfOverlapProgress = 0.75;

        Assert.Same(result, vm.DxfWorkspace.DxfOverlapResult);
        Assert.True(vm.DxfWorkspace.IsCheckingDxfOverlap);
        Assert.Equal(0.75, vm.DxfWorkspace.DxfOverlapProgress);
        Assert.All(new[]
        {
            nameof(DxfWorkspaceViewModel.DxfOverlapResult),
            nameof(DxfWorkspaceViewModel.DxfOverlapSummary),
            nameof(DxfWorkspaceViewModel.DxfOverlapIssues),
            nameof(DxfWorkspaceViewModel.DxfOverlapIssueCount),
            nameof(DxfWorkspaceViewModel.HasDxfOverlapIssues),
            nameof(DxfWorkspaceViewModel.IsCheckingDxfOverlap),
            nameof(DxfWorkspaceViewModel.DxfOverlapProgress),
            nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds),
        }, name => Assert.Null(typeof(FreeformHelperViewModel).GetProperty(name)));
        Assert.Contains("DxfOverlapResult", changes);
        Assert.Contains("IsCheckingDxfOverlap", changes);
        Assert.Contains("DxfOverlapProgress", changes);
    }

    [Fact]
    public void ClearHighlights_PreservesTheResultAndOtherWorkspaceState()
    {
        var first = new FreeformHelperViewModel
        {
            DxfWorkspace =
            {
                DxfOverlapResult = new DxfOverlapResult("seeded", ["issue"], [17, 29], [17, 29]),
                IsCheckingDxfOverlap = true,
                DxfOverlapProgress = 0.75,
            },
            HasUnsavedChanges = true,
        };
        var second = new FreeformHelperViewModel
        {
            DxfWorkspace =
            {
                DxfOverlapResult = new DxfOverlapResult("other", ["other issue"], [41], [41]),
                DxfOverlapProgress = 0.5,
            },
        };
        var previous = first.DxfWorkspace.DxfOverlapResult;

        first.ClearDxfOverlapHighlightsCommand.Execute(null);

        Assert.Empty(first.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Same(previous.Issues, first.DxfWorkspace.DxfOverlapIssues);
        Assert.Same(previous.LastCadIds, first.DxfWorkspace.DxfOverlapResult.LastCadIds);
        Assert.Equal("seeded", first.DxfWorkspace.DxfOverlapSummary);
        Assert.True(first.DxfWorkspace.IsCheckingDxfOverlap);
        Assert.Equal(0.75, first.DxfWorkspace.DxfOverlapProgress);
        Assert.True(first.HasUnsavedChanges);
        Assert.Equal([41], second.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Equal("other", second.DxfWorkspace.DxfOverlapSummary);
        Assert.Equal(0.5, second.DxfWorkspace.DxfOverlapProgress);
        Assert.False(second.HasUnsavedChanges);
    }
}
