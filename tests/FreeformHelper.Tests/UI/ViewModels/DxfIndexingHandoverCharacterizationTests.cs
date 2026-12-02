// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Workspaces;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Pins Step4 notification and report completion behavior before indexing changes owners.</summary>
[Collection("HeadlessUiSerial")]
public sealed class DxfIndexingHandoverCharacterizationTests
{
    private static readonly (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] _reportPads =
        [("signal", 0, 0, 40, 20)];
    private static readonly string[] _clearNotifications =
    [
        "changing:MappingDiagnosticsResult",
        "changed:DxfRegularMappingSummary",
        "changed:DxfRegularMappingIssues",
        "changed:HasDxfRegularMappingIssues",
        "changed:MappingDiagnosticsResult",
        "changing:IndexMappingProgress",
        "changed:IndexMappingProgress",
    ];
    private static readonly (string Name, bool Busy, double Progress)[] _completionNotifications =
    [
        ("changing:IndexMappingProgress", true, 0.5),
        ("changed:IndexMappingProgress", true, 1),
        ("changing:IsAnalyzingIndexMapping", true, 1),
        ("changed:IsAnalyzingIndexMapping", false, 1),
    ];

    /// <summary>Root observers see the old value before replacement and the new value once, without clamping.</summary>
    [AvaloniaTheory]
    [InlineData(0.25)]
    [InlineData(-1.0)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void ProgressPreservesSenderValuesAndEqualAssignmentSilence(double progress)
    {
        var vm = new FreeformHelperViewModel();
        var changes = new List<(string Name, bool Busy, double Progress)>();
        vm.PropertyChanging += (sender, args) => Observe(sender, "changing", args.PropertyName);
        vm.PropertyChanged += (sender, args) => Observe(sender, "changed", args.PropertyName);

        vm.IsAnalyzingIndexMapping = true;
        vm.IndexMappingProgress = progress;
        vm.IsAnalyzingIndexMapping = true;
        vm.IndexMappingProgress = progress;

        Assert.Equal(
        [
            ("changing:IsAnalyzingIndexMapping", false, 0.0),
            ("changed:IsAnalyzingIndexMapping", true, 0.0),
            ("changing:IndexMappingProgress", true, 0.0),
            ("changed:IndexMappingProgress", true, progress),
        ], changes);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);

        void Observe(object? sender, string phase, string? name)
        {
            Assert.Same(vm, sender);
            changes.Add(($"{phase}:{name}", vm.IsAnalyzingIndexMapping, vm.IndexMappingProgress));
        }
    }

    /// <summary>The dispatch port clears diagnostics before progress and keeps an active busy scope.</summary>
    [AvaloniaFact]
    public void ClearPublishesDiagnosticsBeforeProgressWithoutClearingBusy()
    {
        var vm = new FreeformHelperViewModel
        {
            MappingDiagnosticsResult = new MappingDiagnosticsResult("seeded", new ObservableCollection<string> { "issue" }, true),
            IsAnalyzingIndexMapping = true,
            IndexMappingProgress = 0.75,
        };
        var previous = vm.MappingDiagnosticsResult;
        var changes = new List<(string Name, MappingDiagnosticsResult Diagnostics, bool Busy, double Progress)>();
        vm.PropertyChanging += (sender, args) => Observe(sender, "changing", args.PropertyName);
        vm.PropertyChanged += (sender, args) => Observe(sender, "changed", args.PropertyName);

        ((IDxfWorkspace)vm).ClearStep4Result();

        Assert.Equal(_clearNotifications, changes.Select(change => change.Name));
        Assert.Same(previous, changes[0].Diagnostics);
        Assert.All(changes.Skip(1), change => Assert.Same(vm.MappingDiagnosticsResult, change.Diagnostics));
        Assert.All(changes, change => Assert.True(change.Busy));
        Assert.All(changes.SkipLast(1), change => Assert.Equal(0.75, change.Progress));
        Assert.Equal(0, changes[^1].Progress);
        Assert.Equal(MappingDiagnosticsResult.CreateNotRun().Summary, vm.DxfRegularMappingSummary);
        Assert.Empty(vm.DxfRegularMappingIssues);
        Assert.False(vm.HasDxfRegularMappingIssues);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);

        void Observe(object? sender, string phase, string? name)
        {
            Assert.Same(vm, sender);
            changes.Add(($"{phase}:{name}", vm.MappingDiagnosticsResult, vm.IsAnalyzingIndexMapping, vm.IndexMappingProgress));
        }
    }

    /// <summary>Accepted diagnostics precede the dialog, and explicit dialog completion finishes progress before busy.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReportCompletionKeepsAcceptedDiagnosticsAndFinishesProgressBeforeBusyAsync(bool fail)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files, false, _reportPads);
        var opened = new TaskCompletionSource<IndexMappingReportViewModel>(TaskCreationOptions.RunContinuationsAsynchronously);
        var close = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        MappingDiagnosticsResult? acceptedAtOpen = null;
        vm.OpenIndexMappingReportAsync = report =>
        {
            acceptedAtOpen = vm.MappingDiagnosticsResult;
            opened.SetResult(report);
            return close.Task.WaitAsync(TestContext.Current.CancellationToken);
        };
        var analysis = vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        try
        {
            await Task.WhenAny(opened.Task, analysis).WaitAsync(TestContext.Current.CancellationToken);
            Assert.True(opened.Task.IsCompletedSuccessfully, vm.StatusText);
            var report = await opened.Task.WaitAsync(TestContext.Current.CancellationToken);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.NotNull(acceptedAtOpen);
            Assert.Equal(report.Summary, acceptedAtOpen.Summary);
            Assert.Same(acceptedAtOpen, vm.MappingDiagnosticsResult);
            Assert.Equal(vm.DxfRegularMappingSummary, report.Summary);
            Assert.True(vm.IsAnalyzingIndexMapping);
            Assert.False(analysis.IsCompleted);
            var accepted = vm.MappingDiagnosticsResult;
            var maps = vm.CadIndexMaps;
            var dirty = vm.HasUnsavedChanges;
            var undo = vm.CanUndo;
            vm.IndexMappingProgress = 0.5;
            var changes = new List<(string Name, bool Busy, double Progress)>();
            vm.PropertyChanging += (sender, args) => Observe(sender, "changing", args.PropertyName);
            vm.PropertyChanged += (sender, args) => Observe(sender, "changed", args.PropertyName);

            if (fail) close.SetException(new InvalidOperationException("Report completion failed."));
            else close.SetResult();
            await analysis.WaitAsync(TestContext.Current.CancellationToken);

            Assert.Equal(_completionNotifications, changes);
            Assert.Same(accepted, vm.MappingDiagnosticsResult);
            Assert.Same(maps, vm.CadIndexMaps);
            Assert.Equal(dirty, vm.HasUnsavedChanges);
            Assert.Equal(undo, vm.CanUndo);
            if (fail) Assert.Contains("Mapping analyze failed", vm.StatusText, StringComparison.Ordinal);

            void Observe(object? sender, string phase, string? name)
            {
                if (name is not (nameof(vm.IsAnalyzingIndexMapping) or nameof(vm.IndexMappingProgress))) return;
                Assert.Same(vm, sender);
                changes.Add(($"{phase}:{name}", vm.IsAnalyzingIndexMapping, vm.IndexMappingProgress));
            }
        }
        finally
        {
            close.TrySetResult();
            await analysis.WaitAsync(TestContext.Current.CancellationToken);
        }
    }
}
