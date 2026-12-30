// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class CurrentNotchGenerationBehaviorTests
{
    [AvaloniaFact]
    public async Task PreviewSaveAndRebuildKeepSizedMatricesAndCopyOnlyTheWorkerInputsAsync()
    {
        using var files = new CurrentNotchGenerationTestScope();
        FreeformHelperViewModel vm = await files.CreateAsync();
        using var destination = new LoadingModeTestScope();
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(destination.PathFor("project.json"));
        vm.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(destination.PathFor("notch.csv"));
        vm.ConfirmEmbedDxfAsync = () => Task.FromResult(false);
        GridSettings grid = vm.ProjectSession.Document.Settings.Grid;
        int resizes = grid.SizingWork.MatrixResizes;
        int copies = grid.SizingWork.RowsCopied;
        int previews = 0;
        vm.OpenNotchExportSelectionAsync = _ =>
        {
            previews++;
            return Task.FromResult<NotchTable?>(null);
        };

        await vm.ExportNotchCommand.ExecuteAsync(null);
        Assert.Equal(1, previews);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        GridSettings worker = FreeformHelperViewModelPrivateAccess.CreateGridRebuildBuildRequestSnapshot(vm).Settings;

        Assert.Equal(resizes, grid.SizingWork.MatrixResizes);
        Assert.Equal(copies, grid.SizingWork.RowsCopied);
        Assert.Equal(0, worker.SizingWork.MatrixResizes);
        Assert.Equal(2 * (grid.XChannels + grid.YChannels), worker.SizingWork.RowsCopied);
        Assert.NotSame(grid.RowWidthOverrides[0], worker.RowWidthOverrides[0]);
        Assert.NotSame(grid.ColumnHeightOverrides[0], worker.ColumnHeightOverrides[0]);
        Assert.NotSame(grid.RowWidthOverrideFlags[0], worker.RowWidthOverrideFlags[0]);
        Assert.NotSame(grid.ColumnHeightOverrideFlags[0], worker.ColumnHeightOverrideFlags[0]);

        grid.RowWidthOverrides[0][0] = 7;
        grid.RowWidthOverrideFlags[0][0] = true;
        grid.XChannels++;
        ManualSizingService.EnsureSizingLists(grid);
        Assert.Equal(resizes + 4, grid.SizingWork.MatrixResizes);
        Assert.Equal(7d, grid.RowWidthOverrides[0][0]);
        Assert.True(grid.RowWidthOverrideFlags[0][0]);
        Assert.Equal(0d, grid.RowWidthOverrides[0][^1]);
        Assert.False(grid.RowWidthOverrideFlags[0][^1]);
        Assert.Equal(grid.YChannels, grid.ColumnHeightOverrides[^1].Count);
        Assert.All(grid.ColumnHeightOverrides[^1], static height => Assert.Equal(0d, height));
        Assert.All(grid.ColumnHeightOverrideFlags[^1], static flag => Assert.False(flag));
    }

    [AvaloniaFact]
    public async Task SizedGridRebuildAllocatesLessThanTwoCopiesOfTheMatricesAsync()
    {
        using var files = new CurrentNotchGenerationTestScope();
        FreeformHelperViewModel vm = await files.CreateAsync();
        GridSettings grid = vm.ProjectSession.Document.Settings.Grid;
        grid.XChannels = 192;
        grid.YChannels = 128;
        ManualSizingService.EnsureSizingLists(grid);
        _ = FreeformHelperViewModelPrivateAccess.CreateGridRebuildBuildRequestSnapshot(vm);

        long before = GC.GetAllocatedBytesForCurrentThread();
        GridSettings worker = FreeformHelperViewModelPrivateAccess.CreateGridRebuildBuildRequestSnapshot(vm).Settings;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        long matrixBytes = 2L * grid.XChannels * grid.YChannels * (sizeof(double) + sizeof(bool));
        Assert.Equal(2 * (grid.XChannels + grid.YChannels), worker.SizingWork.RowsCopied);
        Assert.True(allocated < 2 * matrixBytes, $"Snapshot allocated {allocated} bytes for {matrixBytes} bytes of sizing data.");
    }

    [AvaloniaFact]
    public async Task Simulation_CurrentRepeatedRequest_ReusesGeneratedRowsAndKeepsPayload()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new CurrentNotchGenerationTestScope();
        var vm = await files.CreateAsync();

        var first = await vm.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(first);
        Assert.Single(first.Table.Rows);
        var afterFirst = vm.GetNotchExportGenerationCacheMetrics();

        var second = await vm.CreateSimulationWorkspaceSessionAsync(silent: true);

        Assert.NotNull(second);
        Assert.Equal(first.SourceRevision, second.SourceRevision);
        Assert.Equal(first.Table.Rows.Count, second.Table.Rows.Count);
        foreach (var (expected, actual) in first.Table.Rows.Zip(second.Table.Rows))
        {
            Assert.Equal(NotchAlgorithmVersion.V22, actual.Version);
            Assert.Equal(expected.IcIndex, actual.IcIndex);
            Assert.Equal(expected.DiffIndex, actual.DiffIndex);
            Assert.Equal(expected.RegularPadIndex, actual.RegularPadIndex);
            Assert.Equal(expected.CadPadId, actual.CadPadId);
            Assert.Equal(expected.Values, actual.Values);
        }

        var afterSecond = vm.GetNotchExportGenerationCacheMetrics();
        Assert.True(afterSecond.HasEntry);
        Assert.Equal(afterFirst.HitCount + 1, afterSecond.HitCount);
        Assert.Equal(afterFirst.MissCount, afterSecond.MissCount);
        Assert.Equal(afterFirst.StoreCount, afterSecond.StoreCount);
        Assert.Equal("Simulation ready. Rows=1.", vm.LastSimulationWorkspaceAttemptMessage);
    }

    [AvaloniaFact]
    public async Task Simulation_CurrentWithoutFreeforms_ReportsEmptyScanAndCachesReusableEmptyBatch()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new CurrentNotchGenerationTestScope();
        var vm = await files.CreateAsync();
        vm.ClearStep2ResultCommand.Execute(null);
        Assert.All(vm.RegularPads, pad => Assert.Equal(FreeformType.None, pad.Freeform));
        var before = vm.GetNotchExportGenerationCacheMetrics();
        var messages = new ConcurrentQueue<string>();
        var first = await vm.CreateSimulationWorkspaceSessionAsync(silent: false, progressTextReporter: messages.Enqueue);
        var second = await vm.CreateSimulationWorkspaceSessionAsync(silent: true);

        Assert.Null(first);
        Assert.Null(second);
        Assert.NotEmpty(messages);
        Assert.Equal("Simulation: no notch rows generated under current settings.", vm.LastSimulationWorkspaceAttemptMessage);
        Assert.False(vm.IsNotchExporting);
        var after = vm.GetNotchExportGenerationCacheMetrics();
        Assert.True(after.HasEntry);
        Assert.Equal(before.MissCount + 1, after.MissCount);
        Assert.Equal(before.HitCount + 1, after.HitCount);
        Assert.Equal(before.StoreCount + 1, after.StoreCount);
    }

    [AvaloniaFact]
    public async Task Simulation_CurrentThresholdLoweredAfterEmptyResult_GeneratesCanonicalRows()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new CurrentNotchGenerationTestScope();
        var vm = await files.CreateAsync();
        vm.NotchThresholdPercent = 100m;

        var rejected = await vm.CreateSimulationWorkspaceSessionAsync(silent: true);

        Assert.Null(rejected);
        Assert.Equal("Simulation: no notch rows generated under current settings.", vm.LastSimulationWorkspaceAttemptMessage);
        var afterRejected = vm.GetNotchExportGenerationCacheMetrics();
        Assert.True(afterRejected.HasEntry);
        vm.NotchThresholdPercent = 0m;

        var admitted = await vm.CreateSimulationWorkspaceSessionAsync(silent: true);

        Assert.NotNull(admitted);
        Assert.Single(admitted.Table.Rows);
        var cad = Assert.Single(vm.CadPads);
        Assert.All(admitted.Table.Rows, row =>
        {
            Assert.Equal(NotchAlgorithmVersion.V22, row.Version);
            Assert.Equal(cad.Id, row.CadPadId);
            Assert.Equal(7, row.Values.Length);
            Assert.Equal(200, row.Values[1]);
        });
        var afterAdmitted = vm.GetNotchExportGenerationCacheMetrics();
        Assert.True(afterAdmitted.HasEntry);
        Assert.Equal(afterRejected.MissCount, afterAdmitted.MissCount);
        Assert.Equal(afterRejected.StoreCount, afterAdmitted.StoreCount);
        Assert.Equal(afterRejected.HitCount + 1, afterAdmitted.HitCount);
        Assert.Equal("Simulation ready. Rows=1.", vm.LastSimulationWorkspaceAttemptMessage);
    }

    [AvaloniaFact]
    public async Task Export_CurrentWithoutFreeforms_ReportsZeroCandidatesAndStopsBeforeDialogs()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new CurrentNotchGenerationTestScope();
        var vm = await files.CreateAsync();
        vm.ClearStep2ResultCommand.Execute(null);
        var summaries = new ConcurrentQueue<string>();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(FreeformHelperViewModel.NotchExportSummary))
            {
                var message = vm.NotchExportSummary;
                summaries.Enqueue(message);

            }
        };
        var reviewCalls = 0;
        var saveCalls = 0;
        vm.OpenNotchExportSelectionAsync = _ =>
        {
            reviewCalls++;
            return Task.FromResult<NotchTable?>(null);
        };
        vm.PickSaveNotchPathAsync = (_, _) =>
        {
            saveCalls++;
            return Task.FromResult<string?>(null);
        };

        await vm.ExportNotchCommand.ExecuteAsync(null);

        Assert.Contains("C v2.2 export stopped at stage 2: no rows generated.", summaries);
        Assert.Equal(0, reviewCalls);
        Assert.Equal(0, saveCalls);
        Assert.False(vm.IsNotchExporting);
        Assert.True(vm.GetNotchExportGenerationCacheMetrics().HasEntry);
    }
}
