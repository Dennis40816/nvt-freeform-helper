// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    public bool AreAllCadLayersSelected => DxfWorkspace.AreAllCadLayersSelected;
    public bool AreNoCadLayersSelected => DxfWorkspace.AreNoCadLayersSelected;
    public bool AreSomeCadLayersSelected => DxfWorkspace.AreSomeCadLayersSelected;
    public bool IsCadLayerBulkToggleChecked
    {
        get => DxfWorkspace.IsCadLayerBulkToggleChecked;
        set => DxfWorkspace.ApplyCadLayerBulkToggle(value);
    }
    public string CadLayerBulkToggleText => DxfWorkspace.CadLayerBulkToggleText;
    public string CadLayerBulkToggleToolTip => DxfWorkspace.CadLayerBulkToggleToolTip;

    /// <summary>
    /// Marks the project as having unsaved changes, triggering UI indications
    /// and prompting the user to save before closing.
    /// </summary>
    private void MarkUnsaved()
    {
        if (_isLoadingSettings)
        {
            return;
        }

        _projectSession.RecordEdit();
    }

    private bool CanProceedWithPendingEdits()
    {
        return EnsureNoPendingEdits?.Invoke() ?? true;
    }

    private DxfLayerOperations CreateDxfLayerOperations() => new(
        CadDocument,
        _settingsSuppression,
        ReadRegularSource: () => (RegularSourceMode, XChannels, YChannels, CascadeNum),
        CanProceedWithPendingEdits,
        IsUndoSnapshotSuppressed: () => _undoSuppression.IsActive || _isLoadingSettings,
        MarkUnsaved,
        DeselectInvisiblePads,
        ClearCadPads: () => CadPads = new ObservableCollection<CadPad>(),
        ClearPadMatchResult: () => ClearPadMatchResult(clearRegularAssignments: true),
        ResetWorkflowFromMatch: () => ResetWorkflowFromStep(WorkflowStepId.Step1Match, showStatus: false),
        RebuildGridWithoutFit: () => _ = TriggerGridRebuildAsync(requestFit: false),
        SetStatusError,
        PushDrawingUndo,
        _logger);

    private void DeselectInvisiblePads()
    {
        var references = DxfWorkspace.VisibleReferencePads;
        var selected = InteractionState.SelectedCadIds;
        var visible = selected.Where(id => _cadDisplayIndexByCadId.ContainsKey(id) || references?.ContainsKey(id) == true).ToArray();
        if (visible.Length != selected.Count)
        {
            _selectionCoordinator.ApplyProgrammaticSelection(visible, SelectedRegularPadIndices, CanvasHost);
        }
    }

    /// <inheritdoc cref="DxfWorkspaceViewModel.RecalcBoundsOnLayerFilter"/>
    public bool RecalcBoundsOnLayerFilter
    {
        get => DxfWorkspace.RecalcBoundsOnLayerFilter;
        set => DxfWorkspace.RecalcBoundsOnLayerFilter = value;
    }

    /// <summary>Selects all available layers, making them visible/active.</summary>
    public void SelectAllLayers() => DxfWorkspace.SelectAllLayers();

    /// <summary>Deselects all available layers, making them invisible/inactive.</summary>
    public void DeselectAllLayers() => DxfWorkspace.DeselectAllLayers();

    public void ApplyLayerSelection(LayerToggle toggle, bool soloSelect) =>
        DxfWorkspace.ApplyLayerSelection(toggle, soloSelect);

    internal void UseAsReferenceLayer(LayerToggle row)
    {
        if (!CanProceedWithPendingEdits()) return;

        SelectedRegularSourceLayerOption = RegularSourceLayerOptions.First(option => option.Name == row.Name);
        RegularSourceMode = RegularSourceMode.FromDxfLayer;
    }

    internal void ConfirmLayerRename(LayerToggle row)
    {
        if (!row.CanConfirmRename || !CanProceedWithPendingEdits()) return;

        row.IsRenaming = false;
        if (row.Name != row.ProposedName)
        {
            _cadEditWorkflow.RenameLayer(row.Name, row.ProposedName);
        }
    }

    private void PublishLayerRename(string from, string to)
    {
        if (SelectedBoundLayerOption?.Name == from) _pendingLayerSelection.BoundLayerName = to;
        if (SelectedRegularSourceLayerOption?.Name == from) _pendingLayerSelection.RegularSourceLayerName = to;
        if (DxfEditTargetLayerName == from) DxfEditTargetLayerName = to;
        if (DxfEditRotationLayerName == from) DxfEditRotationLayerName = to;
        DxfWorkspace.ApplyCadLayerUiSnapshot(
            BuildCadLayerUiSnapshot(_cad!, _projectUiSnapshotMapper.BuildLayerSelections()), rebuildBounds: false);
    }

    // Compatibility adapter for the protected settings sync callback; the child owns the state.
    private PendingLayerSelectionState _pendingLayerSelection => DxfWorkspace.PendingLayerSelection;
}
