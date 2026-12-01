// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.Interaction;

internal delegate bool NotchValidationTraceOperation(
    int regularPadId,
    out NotchValidationTraceInput trace,
    out string failureMessage);

internal sealed record NotchValidationOperations(
    Func<int?> ReadSelectedRegularPadId,
    NotchValidationTraceOperation TryBuildTrace,
    Action<string> SetStatus);

internal delegate bool NotchValidationFocusOperation(
    IReadOnlyCollection<int> cadIds,
    IReadOnlyCollection<int> regularIds,
    string notVisibleStatus,
    Func<int, int, string> successStatusBuilder);
