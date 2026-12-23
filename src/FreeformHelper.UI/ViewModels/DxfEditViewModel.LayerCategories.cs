// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfEditViewModel
{
    private readonly Func<IReadOnlyList<DxfLayerCategoryState>> _readCategoryStates;
    private readonly Action<FreeformHelperViewModel.DxfLayerCategory, bool> _applyCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLayerCategoryRows))]
    private ObservableCollection<LayerCategoryRow> _layerCategoryRows = new();

    public bool HasLayerCategoryRows => LayerCategoryRows.Count > 0;

    internal void RefreshLayerCategoryRows() => LayerCategoryRows = new(
        _readCategoryStates().Select(state => new LayerCategoryRow(state, _applyCategory)));

    public sealed class LayerCategoryRow
    {
        private readonly DxfLayerCategoryState _state;

        public LayerCategoryRow(
            DxfLayerCategoryState state,
            Action<FreeformHelperViewModel.DxfLayerCategory, bool> applySelection)
        {
            _state = state;
            EnableCommand = new RelayCommand(() => applySelection(state.Category, true));
            DisableCommand = new RelayCommand(() => applySelection(state.Category, false));
        }

        public FreeformHelperViewModel.DxfLayerCategory Category => _state.Category;
        public IRelayCommand EnableCommand { get; }
        public IRelayCommand DisableCommand { get; }
        public string Display => _state.Display;
        public string Description => _state.Description;
        public int TotalCount => _state.TotalCount;
        public int SelectedCount => _state.SelectedCount;
        public bool IsAllOn => TotalCount > 0 && SelectedCount == TotalCount;
        public bool IsAllOff => SelectedCount == 0;

        public string Summary => $"{SelectedCount}/{TotalCount} selected";
    }
}
