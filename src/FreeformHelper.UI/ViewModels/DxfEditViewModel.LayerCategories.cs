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

    public sealed partial class LayerCategoryRow : ObservableObject
    {
        private readonly Action<FreeformHelperViewModel.DxfLayerCategory, bool> _applySelection;

        public LayerCategoryRow(
            DxfLayerCategoryState state,
            Action<FreeformHelperViewModel.DxfLayerCategory, bool> applySelection)
        {
            Category = state.Category;
            _display = state.Display;
            _description = state.Description;
            _totalCount = state.TotalCount;
            _selectedCount = state.SelectedCount;
            _applySelection = applySelection;
            EnableCommand = new RelayCommand(() => _applySelection(Category, true));
            DisableCommand = new RelayCommand(() => _applySelection(Category, false));
        }

        public FreeformHelperViewModel.DxfLayerCategory Category { get; }
        public IRelayCommand EnableCommand { get; }
        public IRelayCommand DisableCommand { get; }

        [ObservableProperty] private string _display;
        [ObservableProperty] private string _description;
        [ObservableProperty] private int _totalCount;
        [ObservableProperty] private int _selectedCount;

        public string Summary => $"{SelectedCount}/{TotalCount} selected";
    }
}
