// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.ViewModels;
using NLog;

namespace FreeformHelper.UI.Interaction;

/// <summary>Connects DXF layer visibility and bounds to the shared document, suppression scopes and session effects.</summary>
internal sealed record DxfLayerOperations(
    CadDocumentSession Document,
    SettingsSuppressionScopes Suppression,
    Func<(RegularSourceMode Mode, decimal X, decimal Y, decimal Cascade)> ReadRegularSource,
    Func<bool> CanProceedWithPendingEdits,
    Func<bool> IsUndoSnapshotSuppressed,
    Action MarkUnsaved,
    Action DeselectInvisiblePads,
    Action ClearCadPads,
    Action ClearPadMatchResult,
    Action ResetWorkflowFromMatch,
    Action RebuildGridWithoutFit,
    Action<string, Exception> SetStatusError,
    Action<Action, string> PushUndo,
    Logger Logger);
