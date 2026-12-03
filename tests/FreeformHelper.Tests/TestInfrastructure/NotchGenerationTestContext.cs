// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Avalonia.Threading;
using FreeformHelper.Application.Services;
using Xunit;

namespace FreeformHelper.Tests.TestInfrastructure;

// Hold Progress<T> posts at the public synchronization-context boundary while real generation runs.
// All other posts retain the headless context and capture this wrapper in their continuations.
internal sealed class NotchGenerationTestContext : SynchronizationContext, IDisposable
{
    private readonly SynchronizationContext _inner;
    private readonly Dispatcher _dispatcher = Assert.IsAssignableFrom<Dispatcher>(Dispatcher.FromThread(Thread.CurrentThread));
    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _callbacks = new();

    public NotchGenerationTestContext()
    {
        _inner = Assert.IsAssignableFrom<SynchronizationContext>(Current);
        SetSynchronizationContext(this);
    }

    public override void Post(SendOrPostCallback d, object? state)
    {
        if (state is NotchGenerationProgress)
        {
            _callbacks.Enqueue((d, state));
            return;
        }

        _dispatcher.Post(() => RunContinuation(d, state));
    }

    private void RunContinuation(SendOrPostCallback callback, object? state)
    {
        var previous = Current;
        SetSynchronizationContext(this);
        try
        {
            callback(state);
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }

    public void Deliver(NotchGenerationProgress progress)
    {
        Assert.True(_callbacks.TryPeek(out var callback), "Real generation did not post any progress.");
        callback.Callback(progress);
    }

    public void Drain()
    {
        while (_callbacks.TryDequeue(out var callback))
        {
            callback.Callback(callback.State);
        }
    }

    public void Dispose() => SetSynchronizationContext(_inner);
}
