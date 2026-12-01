// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;

namespace FreeformHelper.UI.Interaction;

internal sealed record DxfCadLoadOperations(
    Action<CadPadSet> ReplaceDocumentAndResetMask,
    Action ClearRuntimeEdits,
    Action<CadPadExactDuplicateSanitizationResult> SetAutoHiddenDuplicates,
    Action<CadPadSet> ResetBaseline,
    Action SyncHidden,
    Action SyncCombined,
    Action SyncDuplicates,
    Func<Func<DxfLayerCatalog>, Task> PublishLayersAsync);
