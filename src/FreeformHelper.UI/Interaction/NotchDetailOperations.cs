// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Presentation;
using FreeformHelper.UI.ViewModels;
using NLog;

namespace FreeformHelper.UI.Interaction;

internal sealed record NotchDetailOperations(
    Func<bool> HasDialogHandler,
    Func<bool> ReadHasDocuments,
    Func<int?> ReadSelectedCadId,
    Func<int, CadPad?> FindCad,
    Func<CadPad, (NotchDetailViewModel Detail, IReadOnlyDictionary<int, int> CadOutputFwDiffByCadId)> BuildDetail,
    Func<CadPad, IReadOnlyDictionary<int, int>, Func<NotchDetailExplanation>> CaptureExplanation,
    Func<NotchDetailViewModel, Task> OpenDialogAsync,
    Func<string, Func<Task>, Action<Exception>, Task> RunUiOperationAsync,
    Action<string> SetStatus,
    Logger Logger);
