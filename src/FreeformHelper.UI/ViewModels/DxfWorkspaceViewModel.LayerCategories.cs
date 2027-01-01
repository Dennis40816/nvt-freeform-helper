// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Infrastructure.Dxf;
using DxfLayerCategory = FreeformHelper.UI.ViewModels.FreeformHelperViewModel.DxfLayerCategory;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
    internal IReadOnlyList<DxfLayerCategoryState> GetDxfLayerCategoryStates()
    {
        if (LayerToggles.Count == 0)
        {
            return Array.Empty<DxfLayerCategoryState>();
        }

        var categories = new[]
        {
            DxfLayerCategory.Polyline,
            DxfLayerCategory.Block,
            DxfLayerCategory.Text,
        };

        var catalog = CatalogSource.Catalog;
        var states = new List<DxfLayerCategoryState>(categories.Length);
        foreach (var category in categories)
        {
            var members = GetLayerTogglesForCategory(category, catalog);
            if (members.Count == 0)
            {
                continue;
            }

            var (display, description) = GetLayerCategoryMeta(category);
            var selected = members.Count(static toggle => toggle.IsSelected);
            states.Add(new DxfLayerCategoryState(category, display, description, members.Count, selected));
        }

        return states;
    }

    internal void ApplyLayerCategorySelection(DxfLayerCategory category, bool isSelected)
    {
        if (!_layerOperations.CanProceedWithPendingEdits())
        {
            return;
        }

        var targets = GetLayerTogglesForCategory(category, CatalogSource.Catalog);
        if (targets.Count == 0)
        {
            return;
        }

        var (display, _) = GetLayerCategoryMeta(category);
        var action = isSelected ? "On" : "Off";
        if (ApplyToggleSelection(targets, _ => isSelected, $"DXF layer category {display} {action}"))
        {
            NotifyCadLayerAggregateStateChanged();
        }
    }

    private List<LayerToggle> GetLayerTogglesForCategory(DxfLayerCategory category, DxfLayerCatalog catalog)
    {
        return LayerToggles
            .Where(toggle => !IsReferenceLayer(toggle.Name) && LayerMatchesCategory(toggle.OriginalName, category, catalog))
            .ToList();
    }

    private static bool LayerMatchesCategory(string layerName, DxfLayerCategory category, DxfLayerCatalog catalog)
    {
        if (catalog.TryGetLayer(layerName, out var item))
        {
            return category switch
            {
                DxfLayerCategory.Polyline => item.HasPolylineContent,
                DxfLayerCategory.Block => item.HasBlockSectionContent,
                DxfLayerCategory.Text => item.HasTextContent,
                _ => false,
            };
        }

        return category == DxfLayerCategory.Polyline;
    }

    private static (string Display, string Description) GetLayerCategoryMeta(DxfLayerCategory category)
    {
        return category switch
        {
            DxfLayerCategory.Polyline => ("Polyline", "Layers containing LWPOLYLINE/POLYLINE"),
            DxfLayerCategory.Block => ("Block", "Layers with entities in BLOCKS section"),
            DxfLayerCategory.Text => ("Text", "Layers containing TEXT/MTEXT"),
            _ => ("Unknown", string.Empty),
        };
    }
}
