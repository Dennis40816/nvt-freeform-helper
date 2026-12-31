// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using FreeformHelper.UI.CadEditing;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
    /// <summary>Gets whether every available layer is selected.</summary>
    public bool AreAllCadLayersSelected => LayerToggles.Count > 0 && LayerToggles.All(static toggle => toggle.IsSelected);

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
        ApplyToggleSelection(LayerToggles, row => snapshot.GetValueOrDefault(row.Name, row.IsSelected), undoLabel: null);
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
        if (_layerOperations.Suppression.IsLayerToggleChangeActive || e.PropertyName != nameof(LayerToggle.IsSelected))
        {
            return;
        }

        Dictionary<string, bool>? previous = PendingLayerSelection.UndoSnapshot;
        PendingLayerSelection.UndoSnapshot = null;
        ApplyVisibilityChange(sender is not LayerToggle { IsReference: true }, previous, "DXF layer selection");
        NotifyCadLayerAggregateStateChanged();
    }

    private void ApplyVisibilityChange(bool sensorsChanged, Dictionary<string, bool>? undoSnapshot, string? undoLabel)
    {
        _layerOperations.MarkUnsaved();
        if (VisibleReferencePads is null) _layerOperations.DeselectReferencePads();
        OnPropertyChanged(nameof(VisibleReferencePads));
        if (sensorsChanged) FilterCadPadsByLayer();
        if (undoSnapshot is { Count: > 0 } && undoLabel is not null)
        {
            _layerOperations.PushUndo(() => RestoreLayerSelectionSnapshot(undoSnapshot), undoLabel);
        }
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
    private bool ApplyToggleSelection(IEnumerable<LayerToggle> toggles, Func<LayerToggle, bool> target, string? undoLabel)
    {
        var undoSnapshot = undoLabel is null ? null : CaptureLayerSelectionSnapshot();
        var changed = false;
        var sensorsChanged = false;
        using (_layerOperations.Suppression.EnterLayerToggleChange())
        {
            foreach (var toggle in toggles)
            {
                var isSelected = target(toggle);
                if (toggle.IsSelected == isSelected)
                {
                    continue;
                }

                toggle.IsSelected = isSelected;
                changed = true;
                sensorsChanged |= !toggle.IsReference;
            }
        }

        if (changed)
        {
            ApplyVisibilityChange(sensorsChanged, undoSnapshot, undoLabel);
        }

        return changed;
    }

    internal PendingLayerSelectionState PendingLayerSelection { get; } = new();

    internal void PreserveDxfDependentLayerSelections(CadLayerEditSelection? selection = null)
    {
        // An absent layer forced the selector back to its default. A later choice on an existing layer wins.
        string? Resolve(string? current, string? previous)
        {
            return current ?? (LayerToggles.Any(row => row.Name == previous) ? null : previous);
        }

        PendingLayerSelection.BoundLayerName = Resolve(SelectedBoundLayerOption?.Name, selection?.Bounds);
        PendingLayerSelection.RegularSourceLayerName = Resolve(SelectedRegularSourceLayerOption?.Name, selection?.RegularSource);
    }

    internal void RestoreLayerSelectionAfterCadLayerEdit(
        Dictionary<string, bool> previousSelection, HashSet<string> visibleLayers)
    {
        if (LayerToggles.Count == 0)
        {
            return;
        }

        using (_layerOperations.Suppression.EnterLayerToggleChange())
        {
            foreach (var toggle in LayerToggles)
            {
                toggle.IsSelected = visibleLayers.Contains(toggle.Name)
                    || previousSelection.GetValueOrDefault(toggle.Name, toggle.IsSelected);
            }
        }

        OnPropertyChanged(nameof(VisibleReferencePads));
        // The moved pads keep their old layer in the visible pad list until it is filtered again, so filter on every move.
        FilterCadPads(rebuildBounds: false);
        NotifyCadLayerAggregateStateChanged();
    }
}
