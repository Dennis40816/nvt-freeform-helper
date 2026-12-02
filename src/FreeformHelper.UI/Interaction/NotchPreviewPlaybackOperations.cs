// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.Interaction;

internal sealed record NotchPreviewPlaybackOperations(
    Func<bool> ReadAutoPlayEnabled,
    Func<bool> ReadPreviewVisible,
    Func<decimal> ReadStage,
    Func<decimal> ReadIntervalMs,
    Func<IDisposable> SuppressUndo,
    Action<int> SetStage,
    Action<string, Func<Task>> RunBackground,
    Action<Exception> ReportFailure);
