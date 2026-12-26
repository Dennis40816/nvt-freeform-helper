// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Describes one ordered layer and its CAD pads for image rendering.</summary>
public sealed class LayerImageLayer
{
    /// <summary>Captures the bounds of a stable layer for sizing and rendering.</summary>
    public LayerImageLayer(string name, IReadOnlyList<CadPad> pads)
    {
        Name = name;
        Pads = pads;
        Bounds = CadPadSet.ComputeBounds(pads);
    }

    /// <summary>Gets the drawing layer name.</summary>
    public string Name { get; }

    /// <summary>Gets the pads in drawing order.</summary>
    public IReadOnlyList<CadPad> Pads { get; }

    /// <summary>Gets the union of the pad bounds.</summary>
    public Rect2 Bounds { get; }
}
