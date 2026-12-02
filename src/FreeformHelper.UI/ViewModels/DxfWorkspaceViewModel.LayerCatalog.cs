// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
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

    internal void PublishLayerToggles(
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
