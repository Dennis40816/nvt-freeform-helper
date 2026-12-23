namespace FreeformHelper.UI.Services;

/// <summary>
/// Single entry point for grid rebuild requests.
/// Manages pending rebuilds and fit-to-content requests.
/// </summary>
public sealed class GridRebuildUseCase
{
    private readonly Action _requestFit;
    private readonly Func<Task> _rebuildAsync;
    private readonly Lock _sync = new();
    private bool _isRebuildInProgress;
    // The queued rebuild: null when none is queued, otherwise whether it also asks for a fit.
    private bool? _queuedRequestFit;
    private Task _activeRunTask = Task.CompletedTask;

    public GridRebuildUseCase(Action requestFit, Func<Task> rebuildAsync)
    {
        _requestFit = requestFit ?? throw new ArgumentNullException(nameof(requestFit));
        _rebuildAsync = rebuildAsync ?? throw new ArgumentNullException(nameof(rebuildAsync));
    }

    public Task RequestAsync(bool requestFit)
    {
        lock (_sync)
        {
            _queuedRequestFit = requestFit || _queuedRequestFit == true;

            if (!_isRebuildInProgress)
            {
                _isRebuildInProgress = true;
                var runTask = RunQueuedRequestsAsync();

                // A run that already ended (it failed before its first await) has reset the flag, so it is not the active run.
                _activeRunTask = _isRebuildInProgress ? runTask : Task.CompletedTask;
                return runTask;
            }

            return _activeRunTask;
        }
    }

    internal Task WaitForIdleAsync()
    {
        lock (_sync)
        {
            // WaitAsync with no token and no timeout returns the same task, so callers see the same completion and exception.
            return _activeRunTask.WaitAsync(CancellationToken.None);
        }
    }

    private async Task RunQueuedRequestsAsync()
    {
        var drained = false;
        try
        {
            while (true)
            {
                bool? queued;
                lock (_sync)
                {
                    queued = _queuedRequestFit;
                    if (queued is null)
                    {
                        _isRebuildInProgress = false;
                        _activeRunTask = Task.CompletedTask;
                        drained = true;
                        return;
                    }

                    _queuedRequestFit = null;
                }

                if (queued.Value)
                {
                    _requestFit();
                }

                await _rebuildAsync();
            }
        }
        finally
        {
            if (!drained)
            {
                // The fit action or the rebuild threw. Free the use case so that the next request starts a new run
                // instead of getting this faulted task back. A request that arrived during the failed run stays pending.
                lock (_sync)
                {
                    _isRebuildInProgress = false;
                    _activeRunTask = Task.CompletedTask;
                }
            }
        }
    }
}
