// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
    private LayerSourceSelection _layerSource = LayerSourceSelection.Initial;

    /// <summary>
    /// Gets or sets helper text for DXF regular-source validation and suggested IC/grid settings.
    /// </summary>
    internal string DxfRegularSourceHint
    {
        get => _layerSource.DxfRegularSourceHint;
        set
        {
            if (_layerSource.DxfRegularSourceHint == value)
            {
                return;
            }

            OnPropertyChanging(nameof(DxfRegularSourceHint));
            _layerSource = _layerSource with { DxfRegularSourceHint = value };
            OnPropertyChanged(nameof(DxfRegularSourceHint));
        }
    }

    /// <summary>
    /// Gets or sets the currently selected layer option for DXF regular source mode.
    /// </summary>
    internal RegularSourceLayerOption SelectedRegularSourceLayerOption
    {
        get => _layerSource.SelectedRegularSourceLayerOption;
        set
        {
            if (_layerSource.SelectedRegularSourceLayerOption == value)
            {
                return;
            }

            OnPropertyChanging(nameof(SelectedRegularSourceLayerOption));
            _layerSource = _layerSource with { SelectedRegularSourceLayerOption = value };
            OnPropertyChanged(nameof(SelectedRegularSourceLayerOption));
        }
    }

    /// <summary>
    /// Gets or sets the helper text shown under bounds layer selector,
    /// including truncation hint when available layers exceed dropdown cap.
    /// </summary>
    internal string BoundLayerOptionSummary
    {
        get => _layerSource.BoundLayerOptionSummary;
        set
        {
            if (_layerSource.BoundLayerOptionSummary == value)
            {
                return;
            }

            OnPropertyChanging(nameof(BoundLayerOptionSummary));
            _layerSource = _layerSource with { BoundLayerOptionSummary = value };
            OnPropertyChanged(nameof(BoundLayerOptionSummary));
        }
    }

    /// <summary>
    /// Gets or sets the currently selected layer option for bounding the grid.
    /// </summary>
    internal BoundLayerOption SelectedBoundLayerOption
    {
        get => _layerSource.SelectedBoundLayerOption;
        set
        {
            if (_layerSource.SelectedBoundLayerOption == value)
            {
                return;
            }

            OnPropertyChanging(nameof(SelectedBoundLayerOption));
            _layerSource = _layerSource with { SelectedBoundLayerOption = value };
            OnPropertyChanged(nameof(SelectedBoundLayerOption));
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether any CAD layers are available.
    /// Used to hide the layer section when no DXF is loaded.
    /// </summary>
    internal bool HasCadLayers
    {
        get => _layerSource.HasCadLayers;
        set
        {
            if (_layerSource.HasCadLayers == value)
            {
                return;
            }

            OnPropertyChanging(nameof(HasCadLayers));
            _layerSource = _layerSource with { HasCadLayers = value };
            OnPropertyChanged(nameof(HasCadLayers));
        }
    }

    /// <summary>Gets or sets the layer visibility toggles.</summary>
    [ObservableProperty] private ObservableCollection<LayerToggle> _layerToggles = new();

    /// <summary>Gets or sets the available grid bounds layers.</summary>
    [ObservableProperty] private ObservableCollection<BoundLayerOption> _boundLayerOptions = new();

    /// <summary>Gets or sets the available DXF regular source layers.</summary>
    [ObservableProperty] private ObservableCollection<RegularSourceLayerOption> _regularSourceLayerOptions = new();

    internal List<CadPad> BuildVisibleCadPads(CadPadSet cad, Func<int, bool> isEffectivelyHidden)
    {
        var result = LayerFilterUseCase.Filter(
            cad, LayerToggles.Select(static toggle => (toggle.Name, toggle.IsSelected)).ToArray());
        return result.VisiblePads.Where(pad => !isEffectivelyHidden(pad.Id)).ToList();
    }

    internal void ApplyCadLayerUiSnapshot(
        CadLayerUiSnapshot snapshot,
        SettingsSuppressionScopes suppression,
        PropertyChangingEventHandler changing,
        PropertyChangedEventHandler changed,
        DxfLayerOperations operations,
        Action refreshRegularSourceHint)
    {
        PublishLayerToggles(
            snapshot.ToggleStates.Select(static state => (state.Name, state.IsSelected)),
            changing, changed);
        HasCadLayers = snapshot.HasCadLayers;

        using (suppression.EnterBoundLayerSelectionChange())
        {
            BoundLayerOptions = new ObservableCollection<BoundLayerOption>(snapshot.BoundLayerOptions);
            SelectedBoundLayerOption = BoundLayerOptions.FirstOrDefault(option =>
                string.Equals(option.Name, snapshot.SelectedBoundLayerName, StringComparison.OrdinalIgnoreCase))
                ?? BoundLayerOptions.First();
            BoundLayerOptionSummary = snapshot.BoundLayerOptionSummary;
        }

        using (suppression.EnterRegularSourceLayerSelectionChange())
        {
            RegularSourceLayerOptions = new ObservableCollection<RegularSourceLayerOption>(snapshot.RegularSourceLayerOptions);
            SelectedRegularSourceLayerOption = RegularSourceLayerOptions.FirstOrDefault(option =>
                string.Equals(option.Name, snapshot.SelectedRegularSourceLayerName, StringComparison.OrdinalIgnoreCase))
                ?? RegularSourceLayerOptions.First();
        }

        DxfEdit.DxfEditLayerOptions = new ObservableCollection<string>(snapshot.DxfEditLayerOptions);
        DxfEdit.DxfEditTargetLayerName = snapshot.SelectedDxfEditTargetLayerName;
        DxfEdit.DxfEditRotationLayerName = snapshot.SelectedDxfEditRotationLayerName;
        PendingLayerSelection.BoundLayerName = null;
        PendingLayerSelection.RegularSourceLayerName = null;
        DxfEdit.NotifyDxfEditPanelActionStateChanged();
        operations.ApplyRegularSourceLayerAutoHidePolicy();
        refreshRegularSourceHint();
        NotifyCadLayerAggregateStateChanged();
        operations.FilterCadPadsByLayer();
    }

    private void PublishLayerToggles(
        IEnumerable<(string Name, bool IsSelected)> states,
        PropertyChangingEventHandler changing,
        PropertyChangedEventHandler changed)
    {
        DetachLayerToggles(changing, changed);
        var toggles = new ObservableCollection<LayerToggle>();
        foreach (var state in states)
        {
            var toggle = new LayerToggle(state.Name, state.IsSelected);
            toggle.PropertyChanging += changing;
            toggle.PropertyChanged += changed;
            toggles.Add(toggle);
        }

        LayerToggles = toggles;
    }

    internal void DetachLayerToggles(PropertyChangingEventHandler changing, PropertyChangedEventHandler changed)
    {
        foreach (var toggle in LayerToggles)
        {
            toggle.PropertyChanging -= changing;
            toggle.PropertyChanged -= changed;
        }
    }
}
