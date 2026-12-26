using System.Globalization;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private Task ApplyCadLoadOutcomeAsync(CadLoadOutcome outcome, UiViewSnapshot? snapshot) =>
        ApplyCadLoadOutcomeCoreAsync(outcome, snapshot, CaptureCadEditNotifications());

    private async Task ApplyCadLoadOutcomeCoreAsync(CadLoadOutcome outcome, UiViewSnapshot? snapshot, CadEditNotificationSnapshot? previous)
    {
        previous ??= CaptureCadEditNotifications();
        await DxfWorkspace.ApplyCadLoadAsync(outcome.Cad, outcome.DuplicateSanitization, CadDocument,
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
                SyncDuplicates: () => SyncDuplicateCadState(previous),
                PublishLayersAsync: async getCatalog =>
                {
                    var layers = await Task.Run(() => BuildCadLayerUiSnapshot(
                        outcome.Cad, snapshot?.LayerSelections, getCatalog(),
                        snapshot is null ? null : _projectFile.DxfCadLayerOverrides.Values
                            .Concat(_projectFile.DxfCombinedCadGroups
                                .SelectMany(static group => group.OutputPads)
                                .Select(static pad => pad.Layer))
                            .ToArray()));
                    DxfWorkspace.ApplyCadLayerUiSnapshot(layers);
                }));
        CadDocument.ImportOptions = outcome.ImportOptions;
    }

    private const int MaxBoundLayerDropdownLayers = 256;

    private CadLayerUiSnapshot BuildCadLayerUiSnapshot(
        CadPadSet cad, IReadOnlyList<LayerSelectionSnapshot>? layerSelections, DxfLayerCatalog? catalog = null,
        IReadOnlyCollection<string>? replayLayerNames = null)
    {
        return CadLayerUiSnapshotBuilder.Build(new CadLayerUiSnapshotRequest(
            Cad: cad,
            Catalog: catalog ?? DxfWorkspace.CatalogSource.Catalog,
            LayerSelections: layerSelections,
            PendingBoundLayerName: _pendingLayerSelection.BoundLayerName,
            SelectedBoundLayerName: SelectedBoundLayerOption?.Name,
            PendingRegularSourceLayerName: _pendingLayerSelection.RegularSourceLayerName,
            SelectedRegularSourceLayerName: SelectedRegularSourceLayerOption?.Name,
            SelectedDxfEditTargetLayerName: DxfEditTargetLayerName,
            SelectedDxfEditRotationLayerName: DxfEditRotationLayerName,
            MaxBoundLayerDropdownLayers: MaxBoundLayerDropdownLayers), _projectFile.DxfLayerRenames, replayLayerNames);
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
        DxfWorkspace.ApplyCadLayerUiSnapshot(BuildCadLayerUiSnapshot(cad, _projectFile.UiSnapshot.View.LayerSelections));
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

    private async Task ImportDxfFromPathAsync(string path, Func<DxfImportOptions> buildDxfOptions)
    {
        CadEditNotificationSnapshot? previous = null;
        await _cadLoadWorkflowService.OpenDxfAsync(new OpenDxfWorkflowRequest
        {
            Path = path,
            BuildDxfOptions = buildDxfOptions,
            SetStatus = SetStatus,
            LoadLayerCatalogFromPathAsync = selectedPath =>
            {
                DxfWorkspace.CatalogSource.SetFromPath(selectedPath, _dxfImportService.ImportedCatalog);
                return Task.CompletedTask;
            },
            ResetHiddenCadPads = () =>
            {
                OnDrawingReplaced();
                _projectFile.EmbeddedDxf = null;
                _projectFile.EmbeddedDxfName = null;
                _projectFile.DxfLayerRenames = [];
                _projectFile.CadOutputFwDiffIndexOverrides.Clear();
                FwAssignmentSettings.ClearStoredAnchors();
                FwAssignmentSettings.ResetAnchorSelection();
                previous = CaptureCadEditNotifications();
                _cadEditWorkflow.ResetHiddenPads(previous);
            },
            ApplyCadLoadOutcomeAsync = outcome => ApplyCadLoadOutcomeCoreAsync(outcome, null, previous),
            SetProjectLastDxfPath = selectedPath => _projectFile.LastDxfPath = selectedPath,
            ClearLastSavedPath = () => _projectSession.LastSavedPath = null,
            MarkUnsaved = MarkUnsaved,
            BuildStatus = outcome => BuildCadLoadStatus(outcome, CadLoadContext.OpenDxf, null),
            LogCadLoadOutcome = outcome => LogCadLoadOutcome(outcome, CadLoadContext.OpenDxf),
            TriggerGridRebuildAsync = () => TriggerGridRebuildAsync(requestFit: true),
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
