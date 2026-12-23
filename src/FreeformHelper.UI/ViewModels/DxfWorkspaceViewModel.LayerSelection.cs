// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
    /// <summary>Gets whether every available layer is selected. The reference layer always stays off, so it does not count.</summary>
    public bool AreAllCadLayersSelected => LayerToggles.Any(static toggle => toggle.IsSelected) &&
        LayerToggles.All(toggle => toggle.IsSelected || IsReferenceLayer(toggle.Name));

    /// <summary>Gets whether every available layer is unselected.</summary>
    public bool AreNoCadLayersSelected => LayerToggles.Count > 0 && LayerToggles.All(static toggle => !toggle.IsSelected);

    /// <summary>Gets whether layer visibility is mixed.</summary>
    public bool AreSomeCadLayersSelected => LayerToggles.Count > 0 && !AreAllCadLayersSelected && !AreNoCadLayersSelected;

    /// <summary>Gets the bulk visibility checkbox state.</summary>
    public bool IsCadLayerBulkToggleChecked => AreAllCadLayersSelected;

    internal void ApplyCadLayerBulkToggle(bool value)
    {
        if (value == AreAllCadLayersSelected)
        {
            return;
        }

        if (value)
        {
            SelectAllLayers();
        }
        else
        {
            DeselectAllLayers();
        }

        NotifyCadLayerAggregateStateChanged();
    }

    /// <summary>Gets the bulk visibility label.</summary>
    public string CadLayerBulkToggleText => LayerToggles.Count == 0
        ? "No layers"
        : AreAllCadLayersSelected
            ? "All on"
            : AreSomeCadLayersSelected ? "Partly on" : "All off";

    /// <summary>Gets the bulk visibility tooltip.</summary>
    public string CadLayerBulkToggleToolTip => LayerToggles.Count == 0
        ? "Load a DXF before changing layer visibility."
        : AreAllCadLayersSelected
            ? "All layers are visible. Click to hide every layer."
            : "Layer visibility is not fully on. Click to show every layer.";

    internal Dictionary<string, bool> CaptureLayerSelectionSnapshot()
    {
        return LayerToggles.ToDictionary(
            toggle => toggle.Name,
            toggle => toggle.IsSelected,
            StringComparer.Ordinal);
    }

    internal void NotifyCadLayerAggregateStateChanged()
    {
        DxfEdit.RefreshLayerCategoryRows();
        OnPropertyChanged(nameof(AreAllCadLayersSelected));
        OnPropertyChanged(nameof(AreNoCadLayersSelected));
        OnPropertyChanged(nameof(AreSomeCadLayersSelected));
        OnPropertyChanged(nameof(IsCadLayerBulkToggleChecked));
        OnPropertyChanged(nameof(CadLayerBulkToggleText));
        OnPropertyChanged(nameof(CadLayerBulkToggleToolTip));
    }

    private void RestoreLayerSelectionSnapshot(Dictionary<string, bool> snapshot)
    {
        if (snapshot is null || snapshot.Count == 0)
        {
            return;
        }

        using (_layerOperations.Suppression.EnterLayerToggleChange())
        {
            foreach (var toggle in LayerToggles)
            {
                if (snapshot.TryGetValue(toggle.Name, out var isSelected))
                {
                    toggle.IsSelected = isSelected;
                }
            }
        }

        _layerOperations.MarkUnsaved();
        FilterCadPadsByLayer();
        NotifyCadLayerAggregateStateChanged();
    }

    private void QueueLayerSelectionUndoSnapshot()
    {
        if (_layerOperations.Suppression.IsLayerToggleChangeActive || _layerOperations.IsUndoSnapshotSuppressed() || LayerToggles.Count == 0)
        {
            return;
        }

        PendingLayerSelection.UndoSnapshot ??= CaptureLayerSelectionSnapshot();
    }

    /// <summary>
    /// Selects all available layers, making them visible/active.
    /// </summary>
    internal void SelectAllLayers()
    {
        if (!_layerOperations.CanProceedWithPendingEdits())
        {
            return;
        }

        ApplyToggleSelection(LayerToggles, static _ => true, "Select all DXF layers");
        NotifyCadLayerAggregateStateChanged();
    }

    /// <summary>
    /// Deselects all available layers, making them invisible/inactive.
    /// </summary>
    internal void DeselectAllLayers()
    {
        if (!_layerOperations.CanProceedWithPendingEdits())
        {
            return;
        }

        ApplyToggleSelection(LayerToggles, static _ => false, "Deselect all DXF layers");
        NotifyCadLayerAggregateStateChanged();
    }

    private void OnLayerToggleChanging(object? sender, PropertyChangingEventArgs e)
    {
        if (e.PropertyName != nameof(LayerToggle.IsSelected))
        {
            return;
        }

        QueueLayerSelectionUndoSnapshot();
    }

    /// <summary>
    /// Event handler for when a <see cref="LayerToggle"/>'s properties change.
    /// Specifically responds to changes in <see cref="LayerToggle.IsSelected"/>.
    /// </summary>
    private void OnLayerToggleChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_layerOperations.Suppression.IsLayerToggleChangeActive)
        {
            return;
        }

        if (e.PropertyName == nameof(LayerToggle.IsSelected))
        {
            if (ApplyRegularSourceLayerAutoHidePolicy())
            {
                PendingLayerSelection.UndoSnapshot = null;
                return;
            }

            _layerOperations.MarkUnsaved();
            FilterCadPadsByLayer();
            if (PendingLayerSelection.UndoSnapshot is { Count: > 0 } undoSnapshot)
            {
                _layerOperations.PushUndo(() => RestoreLayerSelectionSnapshot(undoSnapshot), "DXF layer selection");
            }

            PendingLayerSelection.UndoSnapshot = null;
        }

        NotifyCadLayerAggregateStateChanged();
    }

    internal void ApplyLayerSelection(LayerToggle toggle, bool soloSelect)
    {
        if (toggle is null)
        {
            return;
        }

        if (!_layerOperations.CanProceedWithPendingEdits())
        {
            return;
        }

        ApplyToggleSelection(
            soloSelect ? (IEnumerable<LayerToggle>)LayerToggles : [toggle],
            current => soloSelect ? ReferenceEquals(current, toggle) : !current.IsSelected,
            "DXF layer quick select");
        NotifyCadLayerAggregateStateChanged();
    }

    /// <summary>
    /// Sets each toggle to its target as one undoable edit and returns whether any toggle changed.
    /// Each command decides for itself what to notify afterwards.
    /// </summary>
    private bool ApplyToggleSelection(IEnumerable<LayerToggle> toggles, Func<LayerToggle, bool> target, string undoLabel)
    {
        var undoSnapshot = CaptureLayerSelectionSnapshot();
        var changed = false;
        using (_layerOperations.Suppression.EnterLayerToggleChange())
        {
            foreach (var toggle in toggles)
            {
                var isSelected = target(toggle);
                if (toggle.IsSelected == isSelected || IsReferenceLayer(toggle.Name))
                {
                    continue;
                }

                toggle.IsSelected = isSelected;
                changed = true;
            }
        }

        if (changed)
        {
            _layerOperations.MarkUnsaved();
            FilterCadPadsByLayer();
            _layerOperations.PushUndo(() => RestoreLayerSelectionSnapshot(undoSnapshot), undoLabel);
        }

        return changed;
    }

    internal PendingLayerSelectionState PendingLayerSelection { get; } = new();

    internal void PreserveDxfDependentLayerSelections()
    {
        PendingLayerSelection.BoundLayerName = SelectedBoundLayerOption?.Name;
        PendingLayerSelection.RegularSourceLayerName = SelectedRegularSourceLayerOption?.Name;
    }

    internal void RestoreLayerSelectionAfterCadLayerEdit(
        Dictionary<string, bool> previousSelection, string ensureVisibleLayerName)
    {
        if (LayerToggles.Count == 0)
        {
            return;
        }

        using (_layerOperations.Suppression.EnterLayerToggleChange())
        {
            foreach (var toggle in LayerToggles)
            {
                var isSelected = previousSelection.TryGetValue(toggle.Name, out var previous)
                    ? previous
                    : toggle.IsSelected;
                if (string.Equals(toggle.Name, ensureVisibleLayerName, StringComparison.OrdinalIgnoreCase))
                {
                    isSelected = true;
                }

                toggle.IsSelected = isSelected;
            }
        }

        // The moved pads keep their old layer in the visible pad list until it is filtered again, so filter on every move.
        FilterCadPadsByLayer();

        NotifyCadLayerAggregateStateChanged();
    }
}
