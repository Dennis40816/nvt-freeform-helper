// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.NotchGenerationCharacterizationTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchGenerationAcceptanceCharacterizationTests
{
    private static readonly bool[] _busyChanges = [true, false];
    private static readonly int[] _regularDiffs = [0, 1];
    private static readonly int[] _projectedRegularDiffs = [1, 7];
    private static readonly string[] _step5Notifications =
    [
        "changing:NotchExportProgress", "changed:ShouldShowNotchExportProgress", "changed:NotchExportProgress",
        "changing:NotchExportProgressText", "changed:NotchExportProgressText", "callback",
    ];
    private static readonly string[] _exportNotifications =
    [
        "changing:NotchExportProgress", "changed:ShouldShowNotchExportProgress", "changed:NotchExportProgress",
        "changing:NotchExportSummary", "changed:NotchExportSummary", "changing:StatusText", "changed:StatusText",
        "changing:NotchExportProgressText", "changed:NotchExportProgressText",
    ];

    [AvaloniaTheory]
    [InlineData("epoch")]
    [InlineData("projection")]
    [InlineData("source")]
    public async Task EachRevisionRejectsCompletedGenerationWithoutPublishingAsync(string revision)
    {
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await CreateReadyAsync(files);
        await GenerateAsync(vm);
        AnalyzeFirstGeneratedRegular(vm);
        var accepted = vm.NotchCacheForTests.LastGeneratedTable;
        var validation = vm.NotchValidationItems;
        var (batch, completion) = HoldResolvedBatch(vm);
        var misses = vm.GetNotchExportGenerationCacheMetrics().MissCount;
        using var dispatch = new NotchGenerationTestContext();
        var pending = GenerateAsync(vm, reportProgress: true);
        try
        {
            Assert.False(pending.IsCompleted);
            Assert.Equal(misses, vm.GetNotchExportGenerationCacheMetrics().MissCount);
            InvalidateRevision(vm, revision);
            var notifications = new List<string>();
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is nameof(vm.NotchExportProgress) or nameof(vm.NotchExportProgressText)
                    or nameof(vm.NotchExportSummary) or nameof(vm.StatusText)) notifications.Add(args.PropertyName);
            };
            completion.TrySetResult(batch);
            await pending.WaitAsync(TestContext.Current.CancellationToken);

            Assert.Same(accepted, vm.NotchCacheForTests.LastGeneratedTable);
            Assert.Same(validation, vm.NotchValidationItems);
            Assert.Empty(notifications);
            Assert.Equal(0, vm.GetNotchExportGenerationCacheMetrics().EntryRowCount);
            Assert.False(vm.IsNotchExporting);
        }
        finally
        {
            completion.TrySetResult(batch);
            await pending.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaFact]
    public async Task NestedGenerationKeepsBusyUntilTheOuterExportCompletesAsync()
    {
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await CreateReadyAsync(files);
        var busy = new List<bool>();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(vm.IsNotchExporting)) busy.Add(vm.IsNotchExporting);
        };
        using var dialog = new SavePathGate();
        vm.PickSaveNotchPathAsync = dialog.PickAsync;
        var pending = await dialog.StartAndWaitForEntryAsync(() => vm.ExportNotchCommand.ExecuteAsync(null));
        try
        {
            await GenerateAsync(vm, reportProgress: true);

            Assert.False(pending.IsCompleted);
            Assert.True(vm.IsNotchExporting);
            Assert.True(Assert.Single(busy));
            dialog.Release();
            await pending.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(vm.IsNotchExporting);
            Assert.Equal(_busyChanges, busy);
        }
        finally
        {
            dialog.Release();
            await pending.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GenerationSelectsOriginalOrFwDiffProjectionWithoutMutatingTheGridAsync(bool project)
    {
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await CreateReadyAsync(files);
        var cad = Assert.IsType<CadPadSet>(FreeformHelperViewModelPrivateAccess.BuildFilteredCadPadSet(vm));
        var grid = Assert.IsType<RegularGrid>(FreeformHelperViewModelPrivateAccess.Grid(vm));
        var snapshot = FreeformHelperViewModelPrivateAccess.BuildWorkflowDataSnapshot(vm) with
        {
            CadOutputFwDiffIndexByCadId = new Dictionary<int, int> { [Assert.Single(cad.Pads).Id] = 7 },
        };

        var generation = (Task<NotchTableGenerationResult?>)FreeformHelperViewModelPrivateAccess.GenerateCurrentNotchTable(
            vm, cad, grid, "Projection", null, snapshot, false, project, null);
        var outcome = await generation.WaitAsync(TestContext.Current.CancellationToken);

        var table = Assert.IsType<NotchTable>(vm.NotchCacheForTests.LastGeneratedTable);
        Assert.NotNull(outcome);
        // Current canonical rows already carry the FW diff; final projection also remaps the representative grid pad.
        Assert.Equal(7, Assert.Single(table.Rows).DiffIndex);
        Assert.Same(project ? outcome.CadOutputFwDiffTable : outcome.RawTable, table);
        Assert.Same(project ? outcome.CadOutputFwDiffGrid : grid, outcome.EffectiveGrid);
        Assert.NotSame(outcome.RawGrid, outcome.CadOutputFwDiffGrid);
        Assert.Equal(project ? _projectedRegularDiffs : _regularDiffs,
            outcome.EffectiveGrid.Pads.Select(pad => pad.DiffIndex).Order());
        Assert.Equal(_regularDiffs, grid.Pads.Select(pad => pad.DiffIndex).Order());
        Assert.Same(grid, FreeformHelperViewModelPrivateAccess.Grid(vm));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProgressPreservesStep5CallbackAndExportStatusNotificationOrderAsync(bool export)
    {
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await CreateReadyAsync(files);
        var notifications = new List<string>();
        using var dispatch = new NotchGenerationTestContext();
        await GenerateForProgressAsync(vm, export, _ => notifications.Add("callback"));
        notifications.Clear();
        vm.PropertyChanging += (sender, args) =>
        {
            Assert.Same(vm, sender);
            if (IsProgressNotification(args.PropertyName)) notifications.Add("changing:" + args.PropertyName);
        };
        vm.PropertyChanged += (sender, args) =>
        {
            Assert.Same(vm, sender);
            if (IsProgressNotification(args.PropertyName)) notifications.Add("changed:" + args.PropertyName);
        };

        dispatch.Deliver(new NotchGenerationProgress(8, 4, 3, null, null, "Project rows", 2, 3));

        Assert.Equal(export ? _exportNotifications : _step5Notifications, notifications);
    }

    private static bool IsProgressNotification(string? name) => name is
        nameof(FreeformHelperViewModel.NotchExportProgress) or nameof(FreeformHelperViewModel.ShouldShowNotchExportProgress)
        or nameof(FreeformHelperViewModel.NotchExportProgressText) or nameof(FreeformHelperViewModel.NotchExportSummary)
        or nameof(FreeformHelperViewModel.StatusText);

    private static async Task GenerateForProgressAsync(FreeformHelperViewModel vm, bool export, Action<string> report)
    {
        if (export)
        {
            vm.PickSaveNotchPathAsync = static (_, _) => Task.FromResult<string?>(null);
            await vm.ExportNotchCommand.ExecuteAsync(null);
            return;
        }

        await GenerateAsync(vm, reportProgress: true, reporter: report);
    }

    // Reuse the real cache's in-flight lease, completing it explicitly instead of blocking a worker or polling.
    private static (NotchTableGenerator.CadAllocationResolvedBatch Batch,
        TaskCompletionSource<NotchTableGenerator.CadAllocationResolvedBatch> Completion) HoldResolvedBatch(FreeformHelperViewModel vm)
    {
        var cache = GenerationCache(vm);
        var identity = cache.GetSnapshot();
        var settings = FreeformHelperViewModelPrivateAccess.ProjectFile(vm).Settings;
        var lease = cache.AcquireCadAllocationResolvedBatch(cache.CaptureGenerationEpoch(), identity.CadSignature,
            identity.GridSignature, identity.Step3Revision, identity.SettingsFingerprint, settings,
            () => throw new InvalidOperationException("The prepared generation must have a cached batch."));
        var batch = Assert.IsType<NotchTableGenerator.CadAllocationResolvedBatch>(lease.CachedBatch, exactMatch: false);
        var completion = new TaskCompletionSource<NotchTableGenerator.CadAllocationResolvedBatch>(TaskCreationOptions.RunContinuationsAsynchronously);
        cache.Clear();
        _ = cache.AcquireCadAllocationResolvedBatch(cache.CaptureGenerationEpoch(), identity.CadSignature,
            identity.GridSignature, identity.Step3Revision, identity.SettingsFingerprint, settings,
            () => completion.Task.WaitAsync(TestContext.Current.CancellationToken));
        return (batch, completion);
    }

    // Isolate the three existing currency sources without a source replacement changing all three together.
    private static void InvalidateRevision(FreeformHelperViewModel vm, string revision)
    {
        switch (revision)
        {
            case "epoch": GenerationCache(vm).Clear(); break;
            case "projection": FinalProjection(vm).Next(); break;
            case "source": vm.NotifySimulationWorkspaceSourceChanged(); break;
            default: throw new ArgumentOutOfRangeException(nameof(revision));
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_notchExportGenerationCacheService")]
    private static extern ref NotchExportGenerationCacheService GenerationCache(FreeformHelperViewModel vm);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_notchFinalProjection")]
    private static extern ref AsyncGeneration FinalProjection(FreeformHelperViewModel vm);
}
