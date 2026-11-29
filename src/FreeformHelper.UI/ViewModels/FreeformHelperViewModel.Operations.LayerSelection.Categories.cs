// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    internal IReadOnlyList<DxfLayerCategoryState> GetDxfLayerCategoryStates() =>
        DxfWorkspace.GetDxfLayerCategoryStates(_layerCatalogStateService.Catalog);

    internal void ApplyLayerCategorySelection(DxfLayerCategory category, bool isSelected) =>
        DxfWorkspace.ApplyLayerCategorySelection(category, isSelected, () => _layerCatalogStateService.Catalog, CreateDxfLayerOperations());
}
