// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class MatchingWorkflowStateCharacterizationTests
{
    [AvaloniaFact]
    public void ProgressChangesPublishOldThenNewValuesAndIgnoreEqualAssignments()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = new FreeformHelperViewModel();
        var changes = new List<(string Name, bool Busy, double Progress)>();
        vm.PropertyChanging += (_, args) => Observe("Changing", args.PropertyName);
        vm.PropertyChanged += (_, args) => Observe("Changed", args.PropertyName);

        vm.IsMatchingPads = true;
        vm.MatchProgress = 0.25;
        vm.IsMatchingPads = true;
        vm.MatchProgress = 0.25;

        (string Name, bool Busy, double Progress)[] expected =
        [
            ("Changing:IsMatchingPads", false, 0),
            ("Changed:IsMatchingPads", true, 0),
            ("Changing:MatchProgress", true, 0),
            ("Changed:MatchProgress", true, 0.25),
        ];
        Assert.Equal(expected, changes);

        void Observe(string phase, string? name)
        {
            if (name is nameof(vm.IsMatchingPads) or nameof(vm.MatchProgress))
            {
                changes.Add(($"{phase}:{name}", vm.IsMatchingPads, vm.MatchProgress));
            }
        }
    }

    [AvaloniaFact]
    public void StatisticsPublishDerivedPropertiesBeforeResultAndIgnoreEqualRecords()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = new FreeformHelperViewModel();
        var previous = vm.FreeformAutoDetectResult;
        var replacement = new FreeformAutoDetectResult("Freeform stats: one XWay.", [new("XWay", 1, 1)]);
        var changes = new List<(object? Sender, string Name, FreeformAutoDetectResult Published)>();
        vm.PropertyChanging += (sender, args) => Observe(sender, "Changing", args.PropertyName);
        vm.PropertyChanged += (sender, args) => Observe(sender, "Changed", args.PropertyName);

        vm.FreeformAutoDetectResult = replacement;
        vm.FreeformAutoDetectResult = new FreeformAutoDetectResult(replacement.Summary, replacement.Rows);

        string[] expected =
        [
            "Changing:FreeformAutoDetectResult",
            "Changed:FreeformAutoDetectSummary",
            "Changed:FreeformAutoDetectRows",
            "Changed:HasFreeformAutoDetectRows",
            "Changed:FreeformAutoDetectResult",
        ];
        Assert.Equal(expected, changes.Select(static change => change.Name));
        Assert.All(changes, change => Assert.Same(vm, change.Sender));
        Assert.Same(previous, changes[0].Published);
        Assert.All(changes.Skip(1), change => Assert.Same(replacement, change.Published));
        Assert.Same(replacement, vm.FreeformAutoDetectResult);
        Assert.Same(replacement.Rows, vm.FreeformAutoDetectRows);
        Assert.True(vm.HasFreeformAutoDetectRows);

        void Observe(object? sender, string phase, string? name)
        {
            if (name is nameof(vm.FreeformAutoDetectResult) or nameof(vm.FreeformAutoDetectSummary)
                or nameof(vm.FreeformAutoDetectRows) or nameof(vm.HasFreeformAutoDetectRows))
            {
                changes.Add((sender, $"{phase}:{name}", vm.FreeformAutoDetectResult));
            }
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QueuedProgressReportsSurviveCompletionAndFailureWithoutRestartingBusyScope(bool fail)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = new FreeformHelperViewModel();
        var failures = new List<Exception>();
        var changes = new List<(bool Busy, double Progress)>();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(vm.MatchProgress)) changes.Add((vm.IsMatchingPads, vm.MatchProgress));
        };

        await vm.RunUiProgressOperationAsync("Match characterization", busy => vm.IsMatchingPads = busy,
            progress => vm.MatchProgress = progress, report =>
            {
                report(0.2);
                report(0.205);
                report(0.5);
                return fail ? Task.FromException(new InvalidOperationException("Expected failure.")) : Task.CompletedTask;
            }, failures.Add, showModalSpinner: false);

        Assert.False(vm.IsMatchingPads);
        Assert.Equal(1.0, vm.MatchProgress);
        Assert.Equal(fail ? 1 : 0, failures.Count);
        await HeadlessUiPump.FlushQueueAsync();

        (bool Busy, double Progress)[] expected = [(true, 1.0), (false, 0.2), (false, 0.5)];
        Assert.Equal(expected, changes);
        Assert.False(vm.IsMatchingPads);
        Assert.Equal(0.5, vm.MatchProgress);
    }
}
