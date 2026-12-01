// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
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
        set => DxfWorkspace.ApplyCadLayerBulkToggle(value, CreateDxfLayerOperations());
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

        HasUnsavedChanges = true;
    }

    private bool CanProceedWithPendingEdits()
    {
        return EnsureNoPendingEdits?.Invoke() ?? true;
    }

    private DxfLayerOperations CreateDxfLayerOperations() => new(
        CanProceedWithPendingEdits,
        _settingsSuppression.EnterLayerToggleChange,
        () => _settingsSuppression.IsLayerToggleChangeActive,
        () => _undoSuppression.IsActive || _isLoadingSettings,
        MarkUnsaved,
        FilterCadPadsByLayer,
        () => ApplyRegularSourceLayerAutoHidePolicy(),
        PushUndo);

    private Dictionary<string, bool> CaptureLayerSelectionSnapshot() => DxfWorkspace.CaptureLayerSelectionSnapshot();

    private void NotifyCadLayerAggregateStateChanged() => DxfWorkspace.NotifyCadLayerAggregateStateChanged();

    /// <summary>Selects all available layers, making them visible/active.</summary>
    public void SelectAllLayers() => DxfWorkspace.SelectAllLayers(CreateDxfLayerOperations());

    /// <summary>Deselects all available layers, making them invisible/inactive.</summary>
    public void DeselectAllLayers() => DxfWorkspace.DeselectAllLayers(CreateDxfLayerOperations());

    private void OnLayerToggleChanging(object? sender, PropertyChangingEventArgs e) =>
        DxfWorkspace.OnLayerToggleChanging(e, CreateDxfLayerOperations());

    private void OnLayerToggleChanged(object? sender, PropertyChangedEventArgs e) =>
        DxfWorkspace.OnLayerToggleChanged(e, CreateDxfLayerOperations());

    public void ApplyLayerSelection(LayerToggle toggle, bool soloSelect) =>
        DxfWorkspace.ApplyLayerSelection(toggle, soloSelect, CreateDxfLayerOperations());

    // Compatibility adapter for the protected settings sync callback; the child owns the state.
    private PendingLayerSelectionState _pendingLayerSelection => DxfWorkspace.PendingLayerSelection;

    private void PreserveDxfDependentLayerSelections() => DxfWorkspace.PreserveDxfDependentLayerSelections(
        SelectedBoundLayerOption?.Name, SelectedRegularSourceLayerOption?.Name);

    private void RestoreLayerSelectionAfterCadLayerEdit(Dictionary<string, bool> previousSelection, string ensureVisibleLayerName) =>
        DxfWorkspace.RestoreLayerSelectionAfterCadLayerEdit(previousSelection, ensureVisibleLayerName, CreateDxfLayerOperations());
}
