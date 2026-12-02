// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using Nvt.Core.Avalonia.Threading;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchWorkspaceViewModel
{
    internal const string NotchPreviewAutoPlayWorkName = "notch-preview-auto-play";

    internal NotchPreviewTiming PreviewTiming { get; } = new();

    private CancellationTokenSource? _notchPreviewAutoPlayCts;

    internal void RestartNotchPreviewAutoPlayLoop()
    {
        StopNotchPreviewAutoPlayLoop();
        StartNotchPreviewAutoPlayLoop();
    }

    internal void StartNotchPreviewAutoPlayLoop()
    {
        if (!_playbackOperations.ReadAutoPlayEnabled() || !_playbackOperations.ReadPreviewVisible() || _notchPreviewAutoPlayCts is not null)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _notchPreviewAutoPlayCts = cts;
        _playbackOperations.RunBackground(NotchPreviewAutoPlayWorkName, () => RunNotchPreviewAutoPlayLoopAsync(cts, cts.Token));
    }

    internal void AdvanceNotchPreviewStageOnce()
    {
        if (!_playbackOperations.ReadAutoPlayEnabled() || !_playbackOperations.ReadPreviewVisible())
        {
            return;
        }

        var next = NotchPreviewTiming.NextAutoPlayStage((int)Math.Round((double)_playbackOperations.ReadStage()));
        using (_playbackOperations.SuppressUndo())
        {
            _playbackOperations.SetStage(next);
        }
    }

    internal void ShiftNotchPreviewStage(int delta)
    {
        if (delta == 0)
        {
            return;
        }

        var next = NotchPreviewTiming.ShiftStage((int)Math.Round((double)_playbackOperations.ReadStage()), delta);

        using (_playbackOperations.SuppressUndo())
        {
            _playbackOperations.SetStage(next);
        }
    }

    internal void StopNotchPreviewAutoPlayLoop()
    {
        var cts = Interlocked.Exchange(ref _notchPreviewAutoPlayCts, null);
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        finally
        {
            cts.Dispose();
        }
    }

    private async Task RunNotchPreviewAutoPlayLoopAsync(CancellationTokenSource cts, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var delayMs = NotchPreviewTiming.ClampAutoPlayIntervalMs(_playbackOperations.ReadIntervalMs());
                await PreviewTiming.DelayAsync(TimeSpan.FromMilliseconds(delayMs), cancellationToken).ConfigureAwait(false);
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                if (!UiThread.TryGetRunningDispatcher(out var dispatcher))
                {
                    break;
                }

                await dispatcher!.InvokeAsync(() =>
                {
                    if (!_playbackOperations.ReadAutoPlayEnabled() || !_playbackOperations.ReadPreviewVisible())
                    {
                        return;
                    }

                    AdvanceNotchPreviewStageOnce();
                });
            }
        }
        catch (OperationCanceledException)
        {
            // Loop canceled.
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            _playbackOperations.ReportFailure(ex);
        }
        finally
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref _notchPreviewAutoPlayCts, null, cts), cts))
            {
                cts.Dispose();
            }
        }
    }
}
