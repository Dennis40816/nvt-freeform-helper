using System.Globalization;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.UseCases.ProjectLoad;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private Task ApplyCadLoadOutcomeAsync(CadLoadOutcome outcome, CadEditNotificationSnapshot? previous)
    {
        InstallCadLoadOutcome(outcome, previous);
        return PublishLoadedLayersAsync(null);
    }

    private void InstallCadLoadOutcome(CadLoadOutcome outcome, CadEditNotificationSnapshot? previous)
    {
        previous ??= CaptureCadEditNotifications();
        DxfWorkspace.InstallCad(outcome.Cad, outcome.DuplicateSanitization,
            new DxfCadLoadOperations(
                ReplaceDocumentAndResetMask: cad =>
                {
                    _cad = cad;
                    RegularMask.Workflow.ResetSelection(clearProjectEmbeddedMask: !_isLoadingSettings);
                },
                ClearRuntimeEdits: () => _cadEditWorkflow.ClearRuntime(resetBaseline: false, previous),
                SetAutoHiddenDuplicates: _cadEditWorkflow.SetAutoHiddenDuplicates,
                ResetBaseline: cad => _cadEditWorkflow.ResetBaseline(cad, previous),
                SyncHidden: () => SyncHiddenCadIdsToProject(previous),
                SyncCombined: () => SyncCombinedCadState(previous),
                SyncDuplicates: () => SyncDuplicateCadState(previous)));
        _projectFile.DxfSourceSha256 = outcome.SourceSha256;
        CadDocument.ImportOptions = outcome.ImportOptions;
        CadDocument.LoadedDxf = (outcome.Content, Path.GetFileName(outcome.SourcePath) ?? _projectFile.EmbeddedDxfName);
    }

    private async Task PublishLoadedLayersAsync(UiViewSnapshot? snapshot)
    {
        CadPadSet cad = CadDocument.Cad!;
        CadLayerUiSnapshot layers = await Task.Run(() => BuildCadLayerUiSnapshot(cad, snapshot?.LayerSelections));
        DxfWorkspace.ApplyCadLayerUiSnapshot(layers, rebuildBounds: false);
    }

    private const int MaxBoundLayerDropdownLayers = 256;

    private CadLayerUiSnapshot BuildCadLayerUiSnapshot(CadPadSet cad, IReadOnlyList<LayerSelectionSnapshot>? layerSelections)
    {
        return CadLayerUiSnapshotBuilder.Build(new CadLayerUiSnapshotRequest(
            Cad: cad,
            Catalog: DxfWorkspace.CatalogSource.Catalog,
            LayerSelections: layerSelections,
            PendingBoundLayerName: _pendingLayerSelection.BoundLayerName,
            SelectedBoundLayerName: SelectedBoundLayerOption?.Name,
            PendingRegularSourceLayerName: _pendingLayerSelection.RegularSourceLayerName,
            SelectedRegularSourceLayerName: SelectedRegularSourceLayerOption?.Name,
            SelectedDxfEditTargetLayerName: DxfEditTargetLayerName,
            SelectedDxfEditRotationLayerName: DxfEditRotationLayerName,
            MaxBoundLayerDropdownLayers: MaxBoundLayerDropdownLayers), _projectFile.DxfLayerRenames);
    }

    /// <summary>
    /// Updates the list of layer toggles in the UI based on the layers found in the imported CAD data.
    /// </summary>
    /// <param name="cad">The <see cref="CadPadSet"/> containing the layers.</param>
    /// <param name="selection">Layer choices captured before the edit.</param>
    internal void UpdateLayerToggles(CadPadSet cad, CadLayerEditSelection? selection = null)
    {
        // Layer edits filter once, after restoring the final selection.
        DxfWorkspace.PreserveDxfDependentLayerSelections(selection);
        DxfWorkspace.PublishCadLayerOptions(BuildCadLayerUiSnapshot(cad, layerSelections: null));
    }

    private void PublishReplayedLayers(CadPadSet cad)
    {
        DxfWorkspace.PreserveDxfDependentLayerSelections();
        DxfWorkspace.ApplyCadLayerUiSnapshot(BuildCadLayerUiSnapshot(cad, _projectFile.UiSnapshot.View.LayerSelections), rebuildBounds: false);
    }

    private static string BuildCadLoadStatus(CadLoadOutcome outcome, CadLoadContext context, string? projectPath)
    {
        var sourceLabel = outcome.Source == CadLoadSource.Path ? "path" : "embedded";
        var padCount = outcome.Cad.Pads.Count;
        var activePadCount = padCount - outcome.DuplicateSanitization.ExcludedPadIds.Count;
        var duplicateNote = outcome.DuplicateSanitization.HasExcludedDuplicates
            ? $" Auto-hidden same-layer duplicates: {outcome.DuplicateSanitization.ExcludedPadIds.Count}."
            : string.Empty;
        if (context == CadLoadContext.OpenDxf)
        {
            return $"DXF imported ({sourceLabel}). CAD pads: {activePadCount}/{padCount}.{duplicateNote}";
        }

        if (string.IsNullOrWhiteSpace(projectPath))
        {
            return $"Project loaded. DXF ({sourceLabel}), CAD pads: {activePadCount}/{padCount}.{duplicateNote}";
        }

        return $"Project loaded: {projectPath}. DXF ({sourceLabel}), CAD pads: {activePadCount}/{padCount}.{duplicateNote}";
    }

    private static void LogCadLoadOutcome(CadLoadOutcome outcome, CadLoadContext context)
    {
        if (outcome.DuplicateSanitization.HasExcludedDuplicates)
        {
            _logger.Warn(
                CultureInfo.InvariantCulture,
                "CAD load auto-hidden same-layer exact duplicate pads. groups={0}, duplicateIds={1}.",
                outcome.DuplicateSanitization.DuplicateSameLayerGroupCount,
                string.Join(", ", outcome.DuplicateSanitization.ExcludedPadIds));
        }

        if (outcome.Source == CadLoadSource.Path)
        {
            var label = context == CadLoadContext.OpenDxf ? "DXF imported" : "DXF reloaded";
            _logger.Info(CultureInfo.InvariantCulture, "{0}: {1} (pads={2})", label, outcome.SourcePath, outcome.Cad.Pads.Count);
            return;
        }

        _logger.Info(CultureInfo.InvariantCulture, "DXF loaded from embedded data (pads={0})", outcome.Cad.Pads.Count);
    }

    private enum CadLoadContext
    {
        OpenDxf,
        LoadProject,
    }

    private void OnDrawingReplaced()
    {
        CadDocument.LoadedDxf = default;
        DxfEdit.CloseChangeList();
        UndoCoordinator.DiscardDrawingEdits();
    }

    private void ClearDxfLayerCatalog()
    {
        DxfWorkspace.ClearLayerCatalog();
    }

    /// <summary>
    /// Handles the asynchronous operation of opening a DXF file.
    /// Prompts the user for a file, imports the CAD pads, updates the UI, and rebuilds the grid.
    /// </summary>
    private Task OpenDxfAsync() => DxfWorkspace.OpenDxfAsync(
        () => PickOpenDxfPathAsync, CanProceedWithPendingEdits, SetStatus, _projectPersistenceCoordinator, ImportDxfFromPathAsync);

    // Saved edits point at pad numbers, so a missing DXF keeps the options that produced those numbers.
    private DxfImportOptions? MissingDxfImportOptions => _cad is null && _projectFile.LastDxfPath is { Length: > 0 }
        ? new DxfImportOptions
        {
            OnlyClosedPolylines = _projectFile.UiSnapshot.Import.OnlyClosedPolylines,
            IncludeBlockPolylines = _projectFile.UiSnapshot.Import.IncludeBlockPolylines,
        }
        : null;

    private async Task<DxfCombinedGroupReplayResult?> AcceptOpenedDxfAsync(string path, CadLoadOutcome outcome)
    {
        if (_cad is null && _projectFile.LastDxfPath is { Length: > 0 } missingPath)
        {
            if (string.Equals(path, missingPath, StringComparison.OrdinalIgnoreCase))
            {
                using (_settingsSuppression.EnterSettingsLoading())
                {
                    return await InstallProjectCadAsync(_projectFile, outcome);
                }
            }

            _pendingLayerSelection.BoundLayerName = null;
            _pendingLayerSelection.RegularSourceLayerName = null;
        }

        OnDrawingReplaced();
        _projectFile.EmbeddedDxf = null;
        _projectFile.EmbeddedDxfName = null;
        _projectFile.DxfLayerRenames = [];
        _projectFile.DxfRegularMappingOverrides.Clear();
        _projectFile.CadOutputFwDiffIndexOverrides.Clear();
        FwAssignmentSettings.ClearStoredAnchors();
        FwAssignmentSettings.ResetAnchorSelection();
        CadEditNotificationSnapshot previous = CaptureCadEditNotifications();
        _cadEditWorkflow.ResetHiddenPads(previous);
        await ApplyCadLoadOutcomeAsync(outcome, previous);
        _projectFile.LastDxfPath = path;
        _projectSession.LastSavedPath = null;
        MarkUnsaved();
        return null;
    }

    // Same order as a project load. A rebuild outside settings loading would clear the saved Freeform marks.
    private async Task RebuildRecoveredProjectAsync(DxfCombinedGroupReplayResult replay)
    {
        using var settingsLoading = _settingsSuppression.EnterSettingsLoading();
        await TriggerGridRebuildAsync(requestFit: true);
        foreach (var step in CreateProjectReplayPorts().BuildPlan())
        {
            await step.ExecuteAsync();
        }

        replay.ReportWarnings(SetStatus, message => _logger.Warn(message));
    }

    private async Task ImportDxfFromPathAsync(string path, Func<DxfImportOptions> buildDxfOptions)
    {
        DxfCombinedGroupReplayResult? replay = null;
        if (string.Equals(path, _projectFile.LastDxfPath, StringComparison.OrdinalIgnoreCase) && MissingDxfImportOptions is { } saved)
        {
            buildDxfOptions = () => saved;
        }

        await _cadLoadWorkflowService.OpenDxfAsync(new OpenDxfWorkflowRequest
        {
            Path = path,
            BuildDxfOptions = buildDxfOptions,
            SetStatus = SetStatus,
            SetLayerCatalog = DxfWorkspace.CatalogSource.SetFromPath,
            ApplyCadLoadOutcomeAsync = async outcome => replay = await AcceptOpenedDxfAsync(path, outcome),
            BuildStatus = outcome => BuildCadLoadStatus(outcome, CadLoadContext.OpenDxf, null),
            LogCadLoadOutcome = outcome => LogCadLoadOutcome(outcome, CadLoadContext.OpenDxf),
            TriggerGridRebuildAsync = () => replay is null ? TriggerGridRebuildAsync(requestFit: true) : RebuildRecoveredProjectAsync(replay),
            RunWithCadLoadCanvasOverlayAsync = RunWithCadLoadCanvasOverlayAsync,
            GetCadPadCountForLog = () => _cad?.Pads.Count ?? 0,
            RunUiOperationAsync = (operationName, operationAsync, onError) =>
                RunUiOperationAsync(operationName, operationAsync, onError),
            OnError = ex =>
            {
                SetStatusError("DXF import failed", ex);
                _logger.Error(ex, "DXF import failed.");
            },
        });
    }
}
