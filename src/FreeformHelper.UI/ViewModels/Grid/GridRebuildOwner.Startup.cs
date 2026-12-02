// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.ViewModels.Grid;

internal sealed partial class GridRebuildOwner
{
    // UI-thread-only flags shared by startup requests and grid publication.
    private bool _fitAfterNextBuild;
    private bool _initialGridBuiltMarked;
    private bool _initialBuildRequested;

    internal void RequestFitAfterNextRebuild() => _fitAfterNextBuild = true;

    internal void EnsureInitialGrid(Func<bool, Task> requestRebuildAsync)
    {
        if (_ports.State.HasCad() || _ports.State.RegularPadCount() > 0 || _initialBuildRequested)
        {
            return;
        }

        _initialBuildRequested = true;
        _ = RequestInitialGridBuildAsync(requestRebuildAsync);
    }

    private async Task RequestInitialGridBuildAsync(Func<bool, Task> requestRebuildAsync)
    {
        try
        {
            // Yield once so explicit test/setup assignments (CAD/grid) can settle first.
            await Task.Yield();
            if (_ports.State.HasCad() || _ports.State.Grid() is not null ||
                _ports.State.VisibleCad().Count > 0 || _ports.State.RegularPadCount() > 0)
            {
                return;
            }

            await requestRebuildAsync(true);
        }
        finally
        {
            _initialBuildRequested = false;
        }
    }

    internal void EnsureInitialFit(bool hasCanvasHost)
    {
        var action = InitialCanvasFitPolicy.Decide(
            hasCanvasHost, _ports.State.VisibleCad().Count > 0, _ports.State.RegularPadCount() > 0);
        if (action == InitialFitAction.None)
        {
            return;
        }

        if (action == InitialFitAction.FitNow)
        {
            _ports.Effects.FitCanvas();
        }
        else
        {
            _fitAfterNextBuild = true;
        }
    }
}
