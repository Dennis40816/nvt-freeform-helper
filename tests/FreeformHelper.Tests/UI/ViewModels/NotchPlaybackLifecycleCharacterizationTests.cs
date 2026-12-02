// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FreeformHelper.Application.Services;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using Nvt.Core.TestSupport;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchPlaybackLifecycleCharacterizationTests
{
    [AvaloniaTheory]
    [InlineData("stop")]
    [InlineData("hide")]
    [InlineData("clear")]
    public async Task QueuedTick_RechecksEnabledAndVisibilityWithoutRevivingPreviewAsync(string action)
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var vm = CreatePreview(clock);
        var work = new RecordingBackgroundWorkRunner();
        vm.BackgroundWork.Runner = work;
        vm.NotchPreviewAutoPlayEnabled = true;
        var loop = work.LastStartedAsync(FreeformHelperViewModel.NotchPreviewAutoPlayWorkName);
        try
        {
            await HeadlessUiPump.FlushQueueAsync();
            QueueTick(vm, clock);
            switch (action)
            {
                case "stop": vm.NotchPreviewAutoPlayEnabled = false; break;
                case "hide": vm.ShowNotchCanvasPreview = false; break;
                case "clear": vm.NotchCanvasPreviewItems = []; break;
                default: throw new ArgumentOutOfRangeException(nameof(action));
            }

            await loop.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            AdvanceOffUiThread(clock, TimeSpan.FromSeconds(1));
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal(2m, vm.NotchPreviewVisualizationStep);
            Assert.Equal(1, work.StartedCount(FreeformHelperViewModel.NotchPreviewAutoPlayWorkName));
            if (action == "clear") Assert.Empty(vm.NotchCanvasPreviewItems);
            if (action != "stop") Assert.False(vm.IsNotchCanvasPreviewVisible);
        }
        finally
        {
            vm.NotchPreviewAutoPlayEnabled = false;
            await loop.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaFact]
    public async Task IntervalRestart_QueuedOldTickStillAdvancesAndOldCleanupKeepsNewLoopAsync()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var vm = CreatePreview(clock);
        var work = new RecordingBackgroundWorkRunner();
        vm.BackgroundWork.Runner = work;
        vm.NotchPreviewAutoPlayEnabled = true;
        var oldLoop = work.LastStartedAsync(FreeformHelperViewModel.NotchPreviewAutoPlayWorkName);
        try
        {
            await HeadlessUiPump.FlushQueueAsync();
            QueueTick(vm, clock);
            vm.NotchPreviewAutoPlayIntervalMs = 300m;
            Assert.Equal(2, work.StartedCount(FreeformHelperViewModel.NotchPreviewAutoPlayWorkName));
            Assert.False(oldLoop.IsCompleted);
            Assert.Equal(2m, vm.NotchPreviewVisualizationStep);
            ClearUndo(vm);

            await oldLoop.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            // The callback deliberately checks only enabled/visible, so the old queued tick survives restart.
            Assert.Equal(3m, vm.NotchPreviewVisualizationStep);
            Assert.False(vm.CanUndo);
            // A visibility sync must still see the new CTS after the old loop's finally block.
            vm.NotchCanvasPreviewItems = new ObservableCollection<NotchCanvasPreviewItem>(vm.NotchCanvasPreviewItems);
            Assert.Equal(2, work.StartedCount(FreeformHelperViewModel.NotchPreviewAutoPlayWorkName));
            AdvanceOffUiThread(clock, TimeSpan.FromMilliseconds(299));
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal(3m, vm.NotchPreviewVisualizationStep);
            AdvanceOffUiThread(clock, TimeSpan.FromMilliseconds(1));
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal(1m, vm.NotchPreviewVisualizationStep);
            Assert.False(vm.CanUndo);
        }
        finally
        {
            vm.NotchPreviewAutoPlayEnabled = false;
            await oldLoop.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await work.LastStartedAsync(FreeformHelperViewModel.NotchPreviewAutoPlayWorkName)
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaTheory]
    [InlineData("project")]
    [InlineData("grid")]
    [InlineData("cad")]
    public async Task SourceReplacement_StopsPlaybackAndOldDelayCannotRevivePreviewAsync(string replacement)
    {
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await files.CreateLoadedAsync();
        vm.NotchPreviewAutoPlayEnabled = false;
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        vm.NotchPreviewTimingForTests.TimeProvider = clock;
        vm.EnableToFull = true;
        vm.ShowNotchCanvasPreview = true;
        vm.RecalcBoundsOnLayerFilter = false;
        await dxf.OpenAsync(vm, ("signal", 0, 0, 8, 10), ("signal", 12, 0, 20, 10));
        await vm.MatchCommand.ExecuteAsync(null);
        var path = await NotchGenerationCharacterizationTests.SaveAsync(vm, files);
        vm.ApplyCanvasSelection([vm.CadPads[0].Id], []);
        Assert.True(vm.IsNotchCanvasPreviewVisible);
        var work = new RecordingBackgroundWorkRunner();
        vm.BackgroundWork.Runner = work;
        vm.NotchPreviewAutoPlayEnabled = true;
        var loop = work.LastStartedAsync(FreeformHelperViewModel.NotchPreviewAutoPlayWorkName);
        try
        {
            switch (replacement)
            {
                case "project": Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded); break;
                case "grid": Assert.Single(vm.CascadeIcSettings).XChannels = 3; break;
                case "cad": await dxf.OpenAsync(vm, ("replacement", 0, 0, 20, 10)); break;
                default: throw new ArgumentOutOfRangeException(nameof(replacement));
            }
            await vm.WaitForGridRebuildIdleAsync();
            await loop.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            var stage = vm.NotchPreviewVisualizationStep;
            var preview = vm.NotchCanvasPreviewItems;
            Assert.Empty(preview);
            Assert.False(vm.IsNotchCanvasPreviewVisible);

            AdvanceOffUiThread(clock, TimeSpan.FromSeconds(1));
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Same(preview, vm.NotchCanvasPreviewItems);
            Assert.Empty(vm.NotchCanvasPreviewItems);
            Assert.Equal(stage, vm.NotchPreviewVisualizationStep);
            Assert.Equal(1, work.StartedCount(FreeformHelperViewModel.NotchPreviewAutoPlayWorkName));
        }
        finally
        {
            vm.NotchPreviewAutoPlayEnabled = false;
            await loop.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaFact]
    public void StageCommands_WrapWithoutAddingUndoEntriesOrConsumingExistingHistory()
    {
        var vm = CreatePreview(new ManualTimeProvider(DateTimeOffset.UnixEpoch));
        ClearUndo(vm);
        var previousWidth = vm.CadLineWidth;
        vm.CadLineWidth = previousWidth + 0.25m;
        Assert.True(vm.CanUndo);

        Assert.True(vm.PreviousNotchPreviewStageCommand.CanExecute(null));
        vm.PreviousNotchPreviewStageCommand.Execute(null);
        Assert.Equal(3m, vm.NotchPreviewVisualizationStep);
        Assert.True(vm.NextNotchPreviewStageCommand.CanExecute(null));
        vm.NextNotchPreviewStageCommand.Execute(null);
        Assert.Equal(1m, vm.NotchPreviewVisualizationStep);
        vm.Undo();

        Assert.Equal(previousWidth, vm.CadLineWidth);
        Assert.Equal(1m, vm.NotchPreviewVisualizationStep);
        Assert.False(vm.CanUndo);
    }

    private static void QueueTick(FreeformHelperViewModel vm, ManualTimeProvider clock)
    {
        Assert.Equal(2m, vm.NotchPreviewVisualizationStep);
        AdvanceOffUiThread(clock, TimeSpan.FromMilliseconds(200));
        // The tick is queued before the advance returns, and the UI thread has not pumped since.
        Assert.True(
            HeadlessUiPump.RunningDispatcher.HasJobsWithPriority(DispatcherPriority.Default),
            "The elapsed playback interval did not queue a UI tick.");
        Assert.Equal(2m, vm.NotchPreviewVisualizationStep);
    }

    /// <summary>
    /// Advances the manual clock on a pool thread, which has no synchronization context. The delay continuations then run inline
    /// inside the advance, so the queued tick exists when this returns and the UI thread has not pumped it yet.
    /// </summary>
    private static void AdvanceOffUiThread(ManualTimeProvider clock, TimeSpan delta)
    {
        Exception? failure = null;
        var advance = new Thread(() =>
        {
            try
            {
                clock.Advance(delta);
            }
            catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
            {
                failure = ex;
            }
        });
        advance.Start();
        advance.Join();
        if (failure is not null)
        {
            throw new InvalidOperationException("The manual clock advance failed.", failure);
        }
    }

    private static void ClearUndo(FreeformHelperViewModel vm)
    {
        while (FreeformHelperViewModelPrivateAccess.UndoService(vm).TryPop(out _)) { }
        Assert.False(vm.CanUndo);
    }

    private static FreeformHelperViewModel CreatePreview(ManualTimeProvider clock)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var polygon = TestGeometryFactory.CreateRect(0, 0, 10, 10);
        var vm = new FreeformHelperViewModel
        {
            NotchPreviewAutoPlayEnabled = false,
            NotchPreviewAutoPlayIntervalMs = 200m,
            EnableToFull = true,
            ShowNotchCanvasPreview = true,
            NotchPreviewVisualizationStep = 1m,
            NotchCanvasPreviewItems = new ObservableCollection<NotchCanvasPreviewItem>
            {
                new(101, 1, 1, true, [polygon], [polygon], [polygon], [polygon]),
            },
        };
        vm.NotchPreviewTimingForTests.TimeProvider = clock;
        return vm;
    }
}
