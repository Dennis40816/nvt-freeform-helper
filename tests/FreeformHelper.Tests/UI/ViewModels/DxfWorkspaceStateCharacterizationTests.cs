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
        var previous = vm.DxfOverlapResult;
        var result = new DxfOverlapResult("DXF warnings: seeded.", ["seeded issue"], [17, 29], [17, 29]);
        var events = new List<string>();
        vm.PropertyChanging += (_, args) =>
        {
            events.Add("changing:" + args.PropertyName);
            Assert.Same(previous, vm.DxfOverlapResult);
        };
        vm.PropertyChanged += (_, args) =>
        {
            events.Add("changed:" + args.PropertyName);
            Assert.Same(result, vm.DxfOverlapResult);
            Assert.Same(result.Issues, vm.DxfOverlapIssues);
            Assert.Same(result.HighlightedCadIds, vm.DxfOverlapHighlightedCadIds);
            Assert.False(vm.HasUnsavedChanges);
        };

        vm.DxfOverlapResult = result;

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
            DxfOverlapResult = new DxfOverlapResult("seeded", ["issue"], [17], [17]),
        };
        var previous = vm.DxfOverlapResult;
        var changes = new List<string?>();
        vm.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        vm.DxfOverlapResult = previous with { };
        Assert.Empty(changes);
        vm.DxfOverlapResult = previous with { Summary = "changed summary" };

        Assert.Equal(["DxfOverlapSummary", "DxfOverlapResult", "DxfCheckHeaderText"], changes);
        Assert.Same(previous.Issues, vm.DxfOverlapIssues);
        Assert.Same(previous.HighlightedCadIds, vm.DxfOverlapHighlightedCadIds);
        Assert.Same(previous.LastCadIds, vm.DxfOverlapResult.LastCadIds);
        Assert.Equal(1, vm.DxfOverlapIssueCount);
        Assert.True(vm.HasDxfOverlapIssues);
        Assert.False(vm.HasUnsavedChanges);
    }

    [Fact]
    public void BusyAndProgress_PublishSynchronousChangesWithoutDirtyingTheProject()
    {
        var vm = new FreeformHelperViewModel { IsCheckingDxfOverlap = true, DxfOverlapProgress = 0.75 };
        var events = new List<(string Event, bool Busy, double Progress)>();
        vm.PropertyChanging += (_, args) => Record("changing:" + args.PropertyName);
        vm.PropertyChanged += (_, args) => Record("changed:" + args.PropertyName);

        vm.IsCheckingDxfOverlap = false;
        vm.DxfOverlapProgress = 0.25;
        vm.IsCheckingDxfOverlap = false;
        vm.DxfOverlapProgress = 0.25;

        Assert.Equal([
            ("changing:IsCheckingDxfOverlap", true, 0.75),
            ("changed:IsCheckingDxfOverlap", false, 0.75),
            ("changed:DxfCheckHeaderText", false, 0.75),
            ("changing:DxfOverlapProgress", false, 0.75),
            ("changed:DxfOverlapProgress", false, 0.25),
        ], events);
        Assert.False(vm.HasUnsavedChanges);

        void Record(string name) => events.Add((name, vm.IsCheckingDxfOverlap, vm.DxfOverlapProgress));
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

        Assert.Same(result, vm.DxfOverlapResult);
        Assert.True(vm.IsCheckingDxfOverlap);
        Assert.Equal(0.75, vm.DxfOverlapProgress);
        Assert.Contains("DxfOverlapResult", changes);
        Assert.Contains("IsCheckingDxfOverlap", changes);
        Assert.Contains("DxfOverlapProgress", changes);
    }

    [Fact]
    public void ClearHighlights_PreservesTheResultAndOtherWorkspaceState()
    {
        var first = new FreeformHelperViewModel
        {
            DxfOverlapResult = new DxfOverlapResult("seeded", ["issue"], [17, 29], [17, 29]),
            IsCheckingDxfOverlap = true,
            DxfOverlapProgress = 0.75,
            HasUnsavedChanges = true,
        };
        var second = new FreeformHelperViewModel
        {
            DxfOverlapResult = new DxfOverlapResult("other", ["other issue"], [41], [41]),
            DxfOverlapProgress = 0.5,
        };
        var previous = first.DxfOverlapResult;

        first.ClearDxfOverlapHighlightsCommand.Execute(null);

        Assert.Empty(first.DxfOverlapHighlightedCadIds);
        Assert.Same(previous.Issues, first.DxfOverlapIssues);
        Assert.Same(previous.LastCadIds, first.DxfOverlapResult.LastCadIds);
        Assert.Equal("seeded", first.DxfOverlapSummary);
        Assert.True(first.IsCheckingDxfOverlap);
        Assert.Equal(0.75, first.DxfOverlapProgress);
        Assert.True(first.HasUnsavedChanges);
        Assert.Equal([41], second.DxfOverlapHighlightedCadIds);
        Assert.Equal("other", second.DxfOverlapSummary);
        Assert.Equal(0.5, second.DxfOverlapProgress);
        Assert.False(second.HasUnsavedChanges);
    }
}
