// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.UseCases.ProjectLoad;
using FreeformHelper.UI.ViewModels;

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

internal sealed record DxfProjectCadOperations(
    Func<DxfImportOptions, DxfProjectCad?> TryLoad,
    Action ClearVisibleIndexMap,
    Func<DxfCombinedGroupReplayResult> KeepEditsWithoutCad,
    Action ApplyImportSnapshot,
    Func<PersistedDxfEditProjectState, string?, DxfCombinedGroupReplayResult> ReplayEdits);

/// <summary>CAD found for a project. <c>CatalogPath</c> is null when the layer catalog comes from the embedded DXF.</summary>
internal sealed record DxfProjectCad(
    string? CatalogPath,
    string? FallbackWarning,
    Func<Task> ApplyAsync,
    Func<string> BuildStatus,
    Action LogOutcome);

/// <summary>Prepared layer-control values published together after a CAD load or layer edit.</summary>
public sealed record CadLayerUiSnapshot(
    IReadOnlyList<CadLayerToggleState> ToggleStates,
    bool HasCadLayers,
    IReadOnlyList<BoundLayerOption> BoundLayerOptions,
    string? SelectedBoundLayerName,
    string BoundLayerOptionSummary,
    IReadOnlyList<RegularSourceLayerOption> RegularSourceLayerOptions,
    string? SelectedRegularSourceLayerName,
    IReadOnlyList<string> DxfEditLayerOptions,
    string SelectedDxfEditTargetLayerName,
    string SelectedDxfEditRotationLayerName);

/// <summary>A layer visibility value prepared by the snapshot builder.</summary>
public readonly record struct CadLayerToggleState(string Name, bool IsSelected, string OriginalName);
