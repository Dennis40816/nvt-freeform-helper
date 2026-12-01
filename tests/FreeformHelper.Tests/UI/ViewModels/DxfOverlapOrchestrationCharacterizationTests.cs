// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Avalonia.Headless.XUnit;
using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using NLog;
using NLog.Config;
using NLog.Targets;
using Xunit;
using static FreeformHelper.Tests.LoadingModeTestScope;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfOverlapOrchestrationCharacterizationTests
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Check_PublishesCollectionsThenSummaryStatusAndLogs(bool overlaps)
    {
        var path = FreeformHelperViewModelTests.CreateTempDxfFile(
            ("signal", 0, 0, 10, 20), ("ground", overlaps ? 5 : 30, 5, overlaps ? 15 : 40, 25));
        try
        {
            var vm = new FreeformHelperViewModel { PickOpenDxfPathAsync = () => Task.FromResult<string?>(path) };
            await vm.OpenDxfCommand.ExecuteAsync(null);
            await vm.WaitForGridRebuildIdleAsync();
            using var trace = new OverlapTrace(vm);

            await vm.CheckDxfQualityCommand.ExecuteAsync(null);

            var summary = vm.DxfWorkspace.DxfOverlapSummary;
            var expected = new List<string>
            {
                "summary:DXF check: running...", "result:0", "status:DXF check: running...",
                "log:DXF overlap check started (visible pads=2).",
                "issues", "highlights", overlaps ? "result:1" : "result:0",
                "summary:" + summary, overlaps ? "result:1" : "result:0", "status:" + summary,
            };
            if (overlaps)
            {
                expected.Add("log:DXF quality warnings: " + summary["DXF warnings: ".Length..^1]);
                expected.AddRange(vm.DxfWorkspace.DxfOverlapIssues.Select(issue => "log:DXF issue: " + issue));
            }
            else expected.Add("log:DXF check: no overlaps detected (pads=2).");
            expected.Add("finished");
            Assert.Equal(expected, trace.Events);
            Assert.False(vm.DxfWorkspace.IsCheckingDxfOverlap);
            Assert.Equal(1.0, vm.DxfWorkspace.DxfOverlapProgress);
        }
        finally { File.Delete(path); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Check_FailureAndCancellationClearSeededResultAndFinishProgress(bool cancelled)
    {
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await files.CreateLoadedAsync();
        vm.DxfWorkspace.DxfOverlapResult = new DxfOverlapResult("seeded", ["old issue"], [17], [17]);
        vm.DxfWorkspace.DxfOverlapProgress = 0.75;
        using var trace = new OverlapTrace(vm);
        Exception error = cancelled ? new OperationCanceledException("cancelled") : new InvalidOperationException("failed");
        using var failure = OnNextChangeThrowingExpectedException(vm, nameof(vm.DxfWorkspace.DxfOverlapProgress), error);

        await vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.True(failure.WasInvoked);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapIssues);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapResult.LastCadIds);
        Assert.Equal([
            "summary:DXF check failed.", "issues", "highlights", "result:0",
            "status:DXF overlap check failed: " + error.Message,
            "log:DXF overlap check failed.", "finished",
        ], trace.Events);
        Assert.False(vm.DxfWorkspace.IsCheckingDxfOverlap);
        Assert.Equal(1.0, vm.DxfWorkspace.DxfOverlapProgress);
    }

    [AvaloniaFact]
    public async Task Check_FailureAfterResultPublicationClearsPartialResultBeforeErrorAndFinishLog()
    {
        var path = FreeformHelperViewModelTests.CreateTempDxfFile(
            ("signal", 0, 0, 10, 20), ("ground", 5, 5, 15, 25));
        try
        {
            var vm = new FreeformHelperViewModel { PickOpenDxfPathAsync = () => Task.FromResult<string?>(path) };
            await vm.OpenDxfCommand.ExecuteAsync(null);
            await vm.WaitForGridRebuildIdleAsync();
            using var trace = new OverlapTrace(vm);
            using var failure = OnNextChangeThrowingExpectedException(
                vm, nameof(vm.DxfWorkspace.DxfOverlapHighlightedCadIds), new InvalidOperationException("published"));

            await vm.CheckDxfQualityCommand.ExecuteAsync(null);

            Assert.True(failure.WasInvoked);
            Assert.Empty(vm.DxfWorkspace.DxfOverlapIssues);
            Assert.Empty(vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
            Assert.Empty(vm.DxfWorkspace.DxfOverlapResult.LastCadIds);
            Assert.Equal([
                "summary:DXF check: running...", "result:0", "status:DXF check: running...",
                "log:DXF overlap check started (visible pads=2).", "issues", "highlights",
                "summary:DXF check failed.", "issues", "highlights", "result:0",
                "status:DXF overlap check failed: published", "log:DXF overlap check failed.", "finished",
            ], trace.Events);
            Assert.False(vm.DxfWorkspace.IsCheckingDxfOverlap);
            Assert.Equal(1.0, vm.DxfWorkspace.DxfOverlapProgress);
        }
        finally { File.Delete(path); }
    }

    [AvaloniaFact]
    public async Task Check_WithoutDocumentClearsSeededResultBeforeStatusAndSkipLog()
    {
        var vm = new FreeformHelperViewModel
        {
            DxfWorkspace =
            {
                DxfOverlapResult = new DxfOverlapResult("seeded", ["old issue"], [17], [17]),
                DxfOverlapProgress = 0.75,
            },
        };
        using var trace = new OverlapTrace(vm);

        await vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.Equal([
            "summary:DXF check: no DXF loaded.", "issues", "highlights", "result:0",
            "status:DXF check: no DXF loaded.", "log:DXF overlap check skipped: no DXF loaded.",
        ], trace.Events);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapResult.LastCadIds);
        Assert.Equal(0.75, vm.DxfWorkspace.DxfOverlapProgress);
    }

    [AvaloniaFact]
    public void ClearThenSelect_PreservesLastIdsAndRestoresHighlightsBeforeStatusAndLog()
    {
        var canvas = new SelectionLayerCanvasProbe();
        canvas.SetSelection([17, 29], [3]);
        var vm = new FreeformHelperViewModel
        {
            CanvasHost = canvas,
            DxfWorkspace =
            {
                DxfOverlapResult = new DxfOverlapResult("seeded", ["issue"], [17, 29], [17, 29]),
            },
        };
        var lastIds = vm.DxfWorkspace.DxfOverlapResult.LastCadIds;
        using var trace = new OverlapTrace(vm);

        vm.ClearDxfOverlapHighlightsCommand.Execute(null);

        Assert.Empty(vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Empty(canvas.SelectedCadIds);
        Assert.Empty(canvas.SelectedRegularIds);
        Assert.Same(lastIds, vm.DxfWorkspace.DxfOverlapResult.LastCadIds);
        Assert.Equal([17, 29], vm.DxfWorkspace.DxfOverlapResult.LastCadIds);
        vm.SelectDxfOverlapPadsCommand.Execute(null);
        Assert.Equal([17, 29], vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Equal([17, 29], canvas.SelectedCadIds);
        Assert.Empty(canvas.SelectedRegularIds);
        Assert.Equal([
            "highlights", "result:1", "status:DXF check: highlight cleared.",
            "log:DXF overlap highlight + selection cleared.",
            "highlights", "result:1", "status:DXF check: highlight + select (2 pads).",
            "log:DXF overlap highlight + select applied (count=2).",
        ], trace.Events);
    }

    [AvaloniaFact]
    public async Task Report_AttachDetachAndPendingHandlerPreserveCommandAvailability()
    {
        var vm = new FreeformHelperViewModel
        {
            DxfWorkspace =
            {
                DxfOverlapResult = new DxfOverlapResult("seeded", ["issue"], [17], [17]),
            },
        };
        var commands = Commands(vm);
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reports = new List<DxfOverlapReportViewModel>();
        vm.OpenDxfOverlapReportAsync = report =>
        {
            reports.Add(report);
            return release.Task.WaitAsync(TestContext.Current.CancellationToken);
        };
        using var trace = new OverlapTrace(vm);
        var pending = vm.ShowDxfOverlapDetailsCommand.ExecuteAsync(null);
        try
        {
            Assert.False(commands[3].CanExecute(null));
            Assert.All(commands[..3], command => Assert.True(command.CanExecute(null)));
            Assert.Equal("seeded", Assert.Single(reports).Summary);
            Assert.Equal(["issue"], reports[0].Issues);
            Assert.Equal(["log:DXF overlap details opened (issues=1)."], trace.Events);
            vm.OpenDxfOverlapReportAsync = null;
        }
        finally { release.TrySetResult(); await pending; }

        await vm.ShowDxfOverlapDetailsCommand.ExecuteAsync(null);
        Assert.Single(reports);
        Assert.Equal([
            "log:DXF overlap details opened (issues=1).",
            "status:DXF overlap details: view handler not wired.",
            "log:DXF overlap details requested but view handler is not wired.",
        ], trace.Events);
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));
        Assert.Equal(commands, Commands(vm));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Report_HandlerFailureOrCancellationPropagatesAndReenablesCommand(bool cancelled)
    {
        var vm = new FreeformHelperViewModel { StatusText = "seeded status" };
        Exception failure = cancelled ? new OperationCanceledException("cancelled") : new InvalidOperationException("failed");
        vm.OpenDxfOverlapReportAsync = _ => Task.FromException(failure);

        var thrown = await Assert.ThrowsAnyAsync<Exception>(() => vm.ShowDxfOverlapDetailsCommand.ExecuteAsync(null));

        Assert.Same(failure, thrown);
        Assert.Equal("seeded status", vm.StatusText);
        Assert.True(vm.ShowDxfOverlapDetailsCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task Commands_ProjectLoadDisablesAllFourUntilPickerCancellation()
    {
        var release = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new FreeformHelperViewModel { PickLoadProjectPathAsync = () => release.Task.WaitAsync(TestContext.Current.CancellationToken) };
        var commands = Commands(vm);
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));
        var pending = vm.LoadProjectCommand.ExecuteAsync(null);
        try { Assert.All(commands, command => Assert.False(command.CanExecute(null))); }
        finally { release.TrySetResult(null); await pending; }
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));
        Assert.Equal(commands, Commands(vm));
    }

    private static IRelayCommand[] Commands(FreeformHelperViewModel vm) =>
        [vm.CheckDxfQualityCommand, vm.SelectDxfOverlapPadsCommand,
            vm.ClearDxfOverlapHighlightsCommand, vm.ShowDxfOverlapDetailsCommand];

    private sealed class OverlapTrace : Target, IDisposable
    {
        private readonly FreeformHelperViewModel _vm;
        private readonly LoggingConfiguration? _previous = LogManager.Configuration;
        private readonly ConcurrentQueue<string> _events = new();

        public OverlapTrace(FreeformHelperViewModel vm)
        {
            _vm = vm;
            vm.PropertyChanged += OnChanged;
            var configuration = new LoggingConfiguration();
            configuration.AddRuleForAllLevels(this);
            LogManager.Configuration = configuration;
        }

        public string[] Events => _events.ToArray();

        private void OnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            var entry = args.PropertyName switch
            {
                nameof(_vm.DxfWorkspace.DxfOverlapSummary) => "summary:" + _vm.DxfWorkspace.DxfOverlapSummary,
                nameof(_vm.DxfWorkspace.DxfOverlapIssues) => "issues",
                nameof(_vm.DxfWorkspace.DxfOverlapHighlightedCadIds) => "highlights",
                nameof(_vm.DxfWorkspace.DxfOverlapResult) => "result:" + _vm.DxfWorkspace.DxfOverlapIssueCount,
                nameof(_vm.StatusText) => "status:" + _vm.StatusText,
                _ => null,
            };
            if (entry is not null) _events.Enqueue(entry);
        }

        protected override void Write(LogEventInfo logEvent)
        {
            var message = logEvent.FormattedMessage;
            if (message.StartsWith("DXF overlap check finished in ", StringComparison.Ordinal)) _events.Enqueue("finished");
            else if (message.StartsWith("DXF", StringComparison.Ordinal)) _events.Enqueue("log:" + message);
        }

        void IDisposable.Dispose()
        {
            _vm.PropertyChanged -= OnChanged;
            LogManager.Configuration = _previous;
            Dispose();
        }
    }
}
