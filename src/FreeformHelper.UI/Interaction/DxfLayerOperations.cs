// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.Interaction;

internal sealed record DxfLayerOperations(
    Func<bool> CanProceedWithPendingEdits,
    Func<IDisposable> EnterLayerToggleChange,
    Func<bool> IsLayerToggleChangeActive,
    Func<bool> IsUndoSnapshotSuppressed,
    Action MarkUnsaved,
    Action FilterCadPadsByLayer,
    Func<bool> ApplyRegularSourceLayerAutoHidePolicy,
    Action<Action, string> PushUndo);
