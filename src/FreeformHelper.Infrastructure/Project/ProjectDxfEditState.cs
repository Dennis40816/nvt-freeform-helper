using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Infrastructure.Project;

/// <summary>Saved source membership and output geometry used to replay a merged CAD group.</summary>
public sealed class ProjectDxfCombinedCadGroup
{
    private List<int> _sourceCadIds = new();
    private List<ProjectCadPadSnapshot> _outputPads = new();

    /// <summary>The group's saved identity and replay sort key. Replay allocates a new ID for nonpositive values.</summary>
    public int GroupId { get; set; }

    /// <summary>
    /// CAD pad IDs consumed by the merge and hidden after replay.
    /// Null becomes an empty list; replay skips groups with no sources.
    /// </summary>
    public List<int> SourceCadIds
    {
        get => _sourceCadIds;
        set => _sourceCadIds = value is null ? new List<int>() : new List<int>(value);
    }

    /// <summary>
    /// Saved pads restored without recomputing the merge geometry.
    /// Null becomes an empty list; replay skips groups with no outputs.
    /// </summary>
    public List<ProjectCadPadSnapshot> OutputPads
    {
        get => _outputPads;
        set => _outputPads = value is null ? new List<ProjectCadPadSnapshot>() : new List<ProjectCadPadSnapshot>(value);
    }
}

/// <summary>Saved identity, labels, and polygon vertices for a merged output pad.</summary>
public sealed class ProjectCadPadSnapshot
{
    private List<Point2> _vertices = new();

    /// <summary>The CAD pad identity, independent of list position. Replay requires it to be unused.</summary>
    public int Id { get; set; }

    /// <summary>The pad label restored unchanged. Empty means no label was saved.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The layer name restored unchanged. Empty means no layer name was saved.</summary>
    public string Layer { get; set; } = string.Empty;

    /// <summary>
    /// Ordered vertices in the pad's world coordinates, with no unit conversion.
    /// Null becomes an empty list; restoring a polygon requires at least three vertices.
    /// </summary>
    public List<Point2> Vertices
    {
        get => _vertices;
        set => _vertices = value is null ? new List<Point2>() : new List<Point2>(value);
    }

    /// <summary>Copies a pad's identity, labels, and vertices into a saved output snapshot.</summary>
    /// <param name="pad">The non-null pad to capture.</param>
    /// <returns>A snapshot with a separate vertex list.</returns>
    public static ProjectCadPadSnapshot FromCadPad(CadPad pad)
    {
        ArgumentNullException.ThrowIfNull(pad);

        return new ProjectCadPadSnapshot
        {
            Id = pad.Id,
            Name = pad.Name,
            Layer = pad.Layer,
            Vertices = pad.Polygon.Vertices.ToList(),
        };
    }

    /// <summary>Restores a pad with the saved identity and labels and a copy of the saved vertices.</summary>
    /// <exception cref="ArgumentException">Fewer than three vertices are stored.</exception>
    public CadPad ToCadPad()
    {
        return new CadPad(Id, Name, Layer, new Polygon2(Vertices));
    }
}

/// <summary>Saved replacement geometry for an existing CAD pad, without its identity or labels.</summary>
public sealed class ProjectCadGeometrySnapshot
{
    private List<Point2> _vertices = new();

    /// <summary>
    /// Ordered vertices in the pad's world coordinates, with no unit conversion.
    /// Null becomes an empty list; project replay ignores overrides with fewer than three vertices.
    /// </summary>
    public List<Point2> Vertices
    {
        get => _vertices;
        set => _vertices = value is null ? new List<Point2>() : new List<Point2>(value);
    }

    /// <summary>Copies a pad's polygon vertices into a saved geometry override.</summary>
    /// <param name="pad">The non-null pad whose geometry is captured.</param>
    /// <returns>A snapshot with a separate vertex list.</returns>
    public static ProjectCadGeometrySnapshot FromCadPad(CadPad pad)
    {
        ArgumentNullException.ThrowIfNull(pad);

        return new ProjectCadGeometrySnapshot
        {
            Vertices = pad.Polygon.Vertices.ToList(),
        };
    }

    /// <summary>Builds a polygon from a copy of the saved vertices.</summary>
    /// <exception cref="ArgumentException">Fewer than three vertices are stored.</exception>
    public Polygon2 ToPolygon()
    {
        return new Polygon2(Vertices);
    }
}
