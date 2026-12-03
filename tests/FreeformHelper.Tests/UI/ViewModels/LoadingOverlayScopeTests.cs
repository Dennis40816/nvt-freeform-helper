// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Nvt.Core.TestSupport;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LoadingOverlayScopeTests : FreeformHelperViewModelTestBase
{
    [Fact]
    public async Task CadLoadCanvasOverlayScope_TogglesVisibilityAndRestoresAfterExit()
    {
        var vm = new FreeformHelperViewModel();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var loading = vm.RunWithCadLoadCanvasOverlayAsync(() =>
        {
            entered.SetResult();
            return release.Task.WaitAsync(TestContext.Current.CancellationToken);
        });
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.True(vm.IsCadLoadCanvasOverlayVisible);
        }
        finally
        {
            release.TrySetResult();
            await loading.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        Assert.False(vm.IsCadLoadCanvasOverlayVisible);
    }

    [AvaloniaFact]
    public void YieldCadLoadCanvasOverlayFrame_OffTheUiThread_DoesNotWaitForTheDispatcher()
    {
        // The application exists but the UI thread is blocked below, as it is for a plain test that runs
        // right after an Avalonia test. Waiting for the dispatcher from another thread would never end.
        var yielded = Task.Run(static async () =>
        {
            // Without a visible application the method would return early for a different reason.
            Assert.NotNull(global::Avalonia.Application.Current);
            await FreeformHelperViewModel.YieldCadLoadCanvasOverlayFrameAsync();
        });

        TaskBlock.UntilComplete(yielded.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [AvaloniaFact]
    public async Task YieldCadLoadCanvasOverlayFrame_OnTheUiThread_RunsQueuedRenderWorkFirst()
    {
        var rendered = false;
        HeadlessUiPump.RunningDispatcher.Post(() => rendered = true, DispatcherPriority.Render);

        await FreeformHelperViewModel.YieldCadLoadCanvasOverlayFrameAsync();

        // On the UI thread the method must still give render-priority work a turn before continuing.
        Assert.True(rendered);
    }

    [Fact]
    public async Task CadLoadCanvasOverlayScope_NestedScopesKeepOverlayVisibleUntilOuterExit()
    {
        var vm = new FreeformHelperViewModel();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var loading = vm.RunWithCadLoadCanvasOverlayAsync(async () =>
        {
            await vm.RunWithCadLoadCanvasOverlayAsync(() => Task.CompletedTask);
            entered.SetResult();
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
        });
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.True(vm.IsCadLoadCanvasOverlayVisible);
        }
        finally
        {
            release.TrySetResult();
            await loading.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        Assert.False(vm.IsCadLoadCanvasOverlayVisible);
    }

    [Fact]
    public async Task ModalLoadingSpinnerScope_TogglesVisibilityAndRestoresAfterExit()
    {
        var vm = new FreeformHelperViewModel();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var loading = vm.RunWithModalLoadingSpinnerAsync(() =>
        {
            entered.SetResult();
            return release.Task.WaitAsync(TestContext.Current.CancellationToken);
        });
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.True(vm.IsModalLoadingSpinnerVisible);
        }
        finally
        {
            release.TrySetResult();
            await loading.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        Assert.False(vm.IsModalLoadingSpinnerVisible);
    }

    [Fact]
    public async Task ModalLoadingSpinnerScope_NestedScopesKeepSpinnerVisibleUntilOuterExit()
    {
        var vm = new FreeformHelperViewModel();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var loading = vm.RunWithModalLoadingSpinnerAsync(async () =>
        {
            await vm.RunWithModalLoadingSpinnerAsync(() => Task.CompletedTask);
            entered.SetResult();
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
        });
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.True(vm.IsModalLoadingSpinnerVisible);
        }
        finally
        {
            release.TrySetResult();
            await loading.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        Assert.False(vm.IsModalLoadingSpinnerVisible);
    }
}
