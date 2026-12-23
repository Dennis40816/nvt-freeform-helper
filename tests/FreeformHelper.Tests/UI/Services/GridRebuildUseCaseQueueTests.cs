// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>
/// Pins how <see cref="GridRebuildUseCase"/> merges the requests that arrive while a rebuild runs.
/// </summary>
public sealed class GridRebuildUseCaseQueueTests
{
    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 0)]
    public async Task RequestAsync_WhileARebuildRuns_RunsOneMoreRebuildAndKeepsAnyFitRequest(
        bool first, bool second, int expectedFits)
    {
        var gate = new TaskCompletionSource();
        var fits = 0;
        var rebuilds = 0;
        var useCase = new GridRebuildUseCase(() => fits++, () => ++rebuilds == 1 ? gate.Task : Task.CompletedTask);
        var running = useCase.RequestAsync(requestFit: false);

        var queuedFirst = useCase.RequestAsync(first);
        var queuedSecond = useCase.RequestAsync(second);
        gate.SetResult();
        await Task.WhenAll(running, queuedFirst, queuedSecond);

        Assert.Equal(2, rebuilds);
        Assert.Equal(expectedFits, fits);
    }

    [Fact]
    public async Task RequestAsync_WhenTheRunningRebuildThrows_KeepsTheQueuedFitRequestForTheNextRun()
    {
        var gate = new TaskCompletionSource();
        var fits = 0;
        var rebuilds = 0;
        var useCase = new GridRebuildUseCase(() => fits++, () => ++rebuilds == 1 ? gate.Task : Task.CompletedTask);
        _ = useCase.RequestAsync(requestFit: false);
        var failed = Assert.ThrowsAsync<InvalidOperationException>(() => useCase.RequestAsync(requestFit: true));

        gate.SetException(new InvalidOperationException("rebuild failed"));
        await failed;
        Assert.Equal(0, fits);

        await useCase.RequestAsync(requestFit: false);

        Assert.Equal(2, rebuilds);
        Assert.Equal(1, fits);
    }
}
