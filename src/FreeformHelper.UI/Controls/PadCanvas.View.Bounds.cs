using Avalonia;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.UI.Controls;

public sealed partial class PadCanvas
{
    /// <summary>
    /// Converts a point from world coordinates to screen coordinates.
    /// </summary>
    /// <param name="w">The point in world coordinates.</param>
    /// <returns>The corresponding point in screen coordinates.</returns>
    internal Point WorldToScreen(Point2 w)
    {
        // Apply zoom and pan. Invert Y for screen coordinates (typically Y-down).
        return new Point(w.X * _zoom + _pan.X, -w.Y * _zoom + _pan.Y);
    }

    /// <summary>
    /// Converts a point from screen coordinates to world coordinates.
    /// </summary>
    /// <param name="s">The point in screen coordinates.</param>
    /// <returns>The corresponding point in world coordinates.</returns>
    internal Point2 ScreenToWorld(Point s)
    {
        // Reverse the world-to-screen transformation.
        return new Point2((s.X - _pan.X) / _zoom, -(s.Y - _pan.Y) / _zoom);
    }

    /// <summary>
    /// Calculates the bounding box that encompasses all currently loaded CAD and regular pads.
    /// This cached value is used for operations like FitToContent.
    /// </summary>
    /// <returns>A <see cref="Rect2"/> representing the combined bounds, or null if no pads are loaded.</returns>
    private Rect2? GetWorldBounds()
    {
        if (FitBoundsOverride is { } fitOverride && !fitOverride.IsEmpty)
        {
            return fitOverride;
        }

        // Return cached bounds if available.
        if (_cachedWorldBounds is not null)
        {
            return _cachedWorldBounds;
        }

        var bounds = (CadPads?.Select(static pad => pad.Bounds) ?? [])
            .Concat(RegularPads?.Select(static pad => pad.Bounds) ?? [])
            .Aggregate(default(Rect2), Rect2.Union);
        _cachedWorldBounds = bounds.IsEmpty ? null : bounds;
        return _cachedWorldBounds;
    }

    private Rect2? GetSelectionBounds()
    {
        var bounds = (CadPads?
                .Where(pad => _selectionState.SelectedCadIds.Contains(pad.Id))
                .Select(static pad => pad.Bounds) ?? [])
            .Concat(RegularPads?
                .Where(pad => _selectionState.SelectedRegularIndices.Contains(pad.Index))
                .Select(static pad => pad.Bounds) ?? [])
            .Aggregate(default(Rect2), Rect2.Union);
        return bounds.IsEmpty ? null : bounds;
    }

    /// <summary>
    /// Calculates the center point of a given bounding box.
    /// </summary>
    /// <param name="r">The <see cref="Rect2"/> whose center is to be found.</param>
    /// <returns>A <see cref="Point2"/> representing the center of the rectangle.</returns>
    private static Point2 GetBoundsCenter(Rect2 r)
    {
        return new Point2((r.MinX + r.MaxX) / 2.0, (r.MinY + r.MaxY) / 2.0);
    }

    /// <summary>
    /// Calculates the bounding box that encompasses only the currently loaded regular pads.
    /// </summary>
    /// <returns>A <see cref="Rect2"/> representing the regular pad bounds, or null if no regular pads are loaded.</returns>
    private Rect2? GetRegularBounds()
    {
        if (RegularPads is null || RegularPads.Count == 0) return null;
        var minX = RegularPads.Min(p => p.Bounds.MinX);
        var maxX = RegularPads.Max(p => p.Bounds.MaxX);
        var minY = RegularPads.Min(p => p.Bounds.MinY);
        var maxY = RegularPads.Max(p => p.Bounds.MaxY);
        return new Rect2(minX, minY, maxX, maxY);
    }
}
