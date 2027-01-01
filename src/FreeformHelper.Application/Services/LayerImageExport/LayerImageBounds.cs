// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

/// <summary>Computes the common pad bounds used by sizing, preview and export.</summary>
public static class LayerImageBounds
{
    public static Rect2 Compute(IReadOnlyList<LayerImageLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        Rect2 bounds = default;
        foreach (LayerImageLayer layer in layers)
        {
            bounds = Rect2.Union(bounds, layer.Bounds);
        }

        return bounds;
    }
}
