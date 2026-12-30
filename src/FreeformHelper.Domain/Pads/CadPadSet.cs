using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Domain.Pads;

/// <summary>
/// Represents an immutable collection of <see cref="CadPad"/> objects, typically
/// all the pads imported from a single CAD file or relevant layers.
/// </summary>
public sealed class CadPadSet
{
    /// <summary>
    /// Gets the read-only list of <see cref="CadPad"/> objects in this set.
    /// </summary>
    public IReadOnlyList<CadPad> Pads { get; }
    /// <summary>
    /// Gets the overall bounding rectangle that encloses all pads in this set.
    /// </summary>
    public Rect2 Bounds { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="CadPadSet"/> class.
    /// </summary>
    /// <param name="pads">A read-only list of <see cref="CadPad"/> objects.</param>
    public CadPadSet(IReadOnlyList<CadPad> pads)
    {
        Pads = pads;
        Bounds = ComputeBounds(pads);
    }

    /// <summary>
    /// Computes the union of the bounding boxes of all pads in the set.
    /// </summary>
    /// <param name="pads">The list of CAD pads.</param>
    /// <returns>A <see cref="Rect2"/> representing the overall bounding box, or an empty rect if no pads.</returns>
    public static Rect2 ComputeBounds(IReadOnlyList<CadPad> pads)
    {
        ArgumentNullException.ThrowIfNull(pads);
        Rect2 bounds = default;
        foreach (CadPad pad in pads)
        {
            bounds = Rect2.Union(bounds, pad.Bounds);
        }

        return bounds;
    }
}
