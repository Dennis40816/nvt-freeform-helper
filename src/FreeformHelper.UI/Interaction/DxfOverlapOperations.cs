// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NLog;

namespace FreeformHelper.UI.Interaction;

internal delegate Task DxfOverlapProgressOperation(
    string operationName,
    Action<bool> setBusy,
    Action<double> setProgress,
    Func<Action<double>, Task> operationAsync,
    Action<Exception> onError,
    Action onStart);

internal sealed record DxfOverlapOperations(
    Action<IReadOnlyList<int>> SelectPads,
    Action ClearSelection,
    Action<string> SetStatus,
    Action<string, Exception> SetStatusError,
    DxfOverlapProgressOperation RunProgressAsync,
    Logger Logger);
