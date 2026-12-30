// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Owns a stable pad snapshot and supplies layer lists and sizing through the renderer's bounds path.</summary>
public sealed class LayerImageExportSource
{
    private readonly Dictionary<string, LayerImageLayer> _layers;
    private readonly (int? X, int? Y) _projectPixels;

    public LayerImageExportSource(IEnumerable<CadPad> pads, int? projectPixelsX, int? projectPixelsY)
    {
        ArgumentNullException.ThrowIfNull(pads);
        _layers = pads.Where(pad => !string.IsNullOrWhiteSpace(pad.Layer))
            .GroupBy(pad => pad.Layer, StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => new LayerImageLayer(group.Key, Array.AsReadOnly(group.ToArray())), StringComparer.Ordinal);
        Entries = Array.AsReadOnly(_layers.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new LayerListEntry(pair.Key, pair.Value.Pads.Count)).ToArray());
        _projectPixels = (projectPixelsX, projectPixelsY);
    }

    public IReadOnlyList<LayerListEntry> Entries { get; }

    /// <summary>Returns the prepared layer, including the bounds shared by all output jobs.</summary>
    public LayerImageLayer ReadLayer(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _layers[name];
    }

    public LayerImageSize CreateDefaultSize(IReadOnlyList<string> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        Rect2 bounds = LayerImageBounds.Compute(layers.Select(ReadLayer).ToArray());
        return LayerImageSize.CreateDefault(bounds.Width, bounds.Height, _projectPixels.X, _projectPixels.Y);
    }
}
