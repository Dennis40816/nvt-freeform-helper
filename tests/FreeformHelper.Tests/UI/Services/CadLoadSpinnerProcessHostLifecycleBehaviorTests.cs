// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CadLoadSpinnerProcessHostLifecycleBehaviorTests
{
    private static TimeSpan SafetyNetTimeout => TimeSpan.FromSeconds(30);

    [AvaloniaFact]
    public async Task Hide_WhileTheProcessStarts_HidesTheSpinnerAfterThePendingShowAsync()
    {
        var process = new PendingSpinner();
        using var host = process.CreateHost();

        host.Show(new Window());
        var showSync = host.LatestStateSyncTask;
        try
        {
            await process.Started.WaitAsync(SafetyNetTimeout, TestContext.Current.CancellationToken);
            host.Hide();
        }
        finally
        {
            process.CompleteWarmup();
        }

        await showSync.WaitAsync(SafetyNetTimeout, TestContext.Current.CancellationToken);
        await host.LatestStateSyncTask.WaitAsync(SafetyNetTimeout, TestContext.Current.CancellationToken);

        Assert.Equal(
            new[] { CadLoadSpinnerIpcProtocol.ShowCommand, CadLoadSpinnerIpcProtocol.HideCommand },
            process.Commands.ToArray());
        var state = host.GetVisibilityStateSnapshot();
        Assert.Equal("Hidden", state.Requested);
        Assert.Equal("Hidden", state.Effective);
    }

    [AvaloniaFact]
    public async Task Dispose_WhileTheProcessStarts_ShutsDownWithoutSendingThePendingShowAsync()
    {
        var process = new PendingSpinner();
        using var host = process.CreateHost();

        host.Show(new Window());
        var showSync = host.LatestStateSyncTask;
        try
        {
            await process.Started.WaitAsync(SafetyNetTimeout, TestContext.Current.CancellationToken);
            host.Dispose();
            Assert.False(process.IsRunning);
            Assert.Equal(1, process.Kills);
        }
        finally
        {
            process.CompleteWarmup();
        }

        await showSync.WaitAsync(SafetyNetTimeout, TestContext.Current.CancellationToken);

        Assert.Empty(process.Commands);
        Assert.False(process.IsRunning);
        Assert.Equal(1, process.Kills);
        var state = host.GetVisibilityStateSnapshot();
        Assert.Equal("Hidden", state.Requested);
        Assert.Equal("Hidden", state.Effective);
    }

    [AvaloniaFact]
    public void Dispose_WhenThePipeWouldRejectShutdown_RemainsDisposedAndDoesNotSend()
    {
        var commands = new List<string>();
        using var host = new CadLoadSpinnerProcessHost(request =>
        {
            commands.Add(request.Command);
            return false;
        });
        var owner = new Window();

        host.Dispose();
        host.Hide();
        host.Dispose();

        Assert.Empty(commands);
        Assert.Throws<ObjectDisposedException>(() => host.Show(owner));
        Assert.Throws<ObjectDisposedException>(host.Warmup);
        var state = host.GetVisibilityStateSnapshot();
        Assert.Equal("Hidden", state.Requested);
        Assert.Equal("Hidden", state.Effective);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dispose_WhenIdle_CleansUpBeforeReturningWithoutSending(bool exited)
    {
        var running = !exited;
        var cleanups = new List<bool>();
        var commands = new List<string>();
        using var host = new CadLoadSpinnerProcessHost(request =>
        {
            commands.Add(request.Command);
            return true;
        }, () => Task.CompletedTask, () => !running, cleanupProcess: forceKill =>
        {
            cleanups.Add(forceKill);
            running = false;
        });

        host.Dispose();

        Assert.False(running);
        Assert.True(Assert.Single(cleanups));
        Assert.Empty(commands);
        Assert.True(host.LatestStateSyncTask.IsCompletedSuccessfully);

        host.Dispose();
        Assert.Single(cleanups);
    }

    private sealed class PendingSpinner
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _running;
        private int _kills;

        public Task Started => _started.Task;
        public bool IsRunning => Volatile.Read(ref _running) != 0;
        public int Kills => Volatile.Read(ref _kills);
        public ConcurrentQueue<string> Commands { get; } = new();

        public CadLoadSpinnerProcessHost CreateHost()
        {
            return new CadLoadSpinnerProcessHost(Send, StartAsync, () => !IsRunning, cleanupProcess: Cleanup);
        }

        private void Cleanup(bool forceKill)
        {
            if (forceKill && Interlocked.Exchange(ref _running, 0) != 0)
            {
                Interlocked.Increment(ref _kills);
            }
        }

        public void CompleteWarmup()
        {
            _ready.TrySetResult();
        }

        private Task StartAsync()
        {
            Volatile.Write(ref _running, 1);
            _started.TrySetResult();
            return _ready.Task.WaitAsync(CancellationToken.None);
        }

        private bool Send(CadLoadSpinnerRequest request)
        {
            Commands.Enqueue(request.Command);
            return true;
        }
    }
}
