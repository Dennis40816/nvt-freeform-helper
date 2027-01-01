using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Infrastructure.Dxf;

public sealed partial class DxfPadImporter
{
    private const double GeometryTolerance = 1e-9;

    /// <summary>
    /// Attempts to commit a polyline to the list of CAD pads.
    /// Performs validation such as minimum vertex count and closed-polyline filtering.
    /// </summary>
    private static void TryCommitPolyline(
        List<CadPad> pads,
        List<(string Layer, Polygon2 Polygon)> deferred,
        ParsedPolyline polyline,
        DxfImportOptions options)
    {
        const int MinimumVertices = 3;
        var vertices = polyline.Vertices;
        // A ring with any non-finite vertex (for example after an INSERT transform overflows) is damaged.
        // Reject the whole ring instead of dropping corners and importing a smaller polygon.
        foreach (var vertex in vertices)
        {
            if (!HasFiniteCoordinates(vertex))
            {
                return;
            }
        }

        // Some DXF writers might repeat the first vertex at the end. Remove it if present.
        if (vertices.Count >= 2 && vertices[0].DistanceTo(vertices[^1]) < GeometryTolerance)
        {
            vertices.RemoveAt(vertices.Count - 1);
        }

        if (vertices.Count < MinimumVertices || (!polyline.IsClosed && options.OnlyClosedPolylines))
        {
            return;
        }

        var polygon = new Polygon2(vertices);
        // Before bulge support, outlines with too few source vertices consumed no ID.
        if (polyline.SourceVertexCount < MinimumVertices)
        {
            deferred.Add((polyline.Layer, polygon));
            return;
        }

        AddPad(pads, polyline.Layer, polygon);
    }

    private static void AddPad(List<CadPad> pads, string layer, Polygon2 polygon)
    {
        pads.Add(new CadPad(pads.Count, $"PAD_{pads.Count + 1}", layer, polygon));
    }

    private static ParsedPolyline BuildPolyline(string layer, bool isClosed, List<(double X, double Y, double Bulge)> vertices)
    {
        var points = new List<Point2>(vertices.Count);
        var sourceVertexCount = 0;
        var previousBulge = 0d;
        foreach (var (x, y, bulge) in vertices)
        {
            var point = new Point2(x, y);
            if (!HasFiniteCoordinates(point))
            {
                continue;
            }

            // Group 42 belongs to the start of the segment, including the last-to-first arc.
            if (previousBulge != 0)
            {
                AppendArcInterior(points, point, previousBulge);
            }

            points.Add(point);
            sourceVertexCount++;
            previousBulge = bulge;
        }

        if (points.Count >= 2)
        {
            if (points[0].DistanceTo(points[^1]) < GeometryTolerance)
            {
                points.RemoveAt(points.Count - 1);
                sourceVertexCount--;
            }
            else if (isClosed && previousBulge != 0)
            {
                AppendArcInterior(points, points[0], previousBulge);
            }
        }

        return new ParsedPolyline(layer, isClosed, points, sourceVertexCount);
    }

    private static void AppendArcInterior(List<Point2> points, Point2 end, double bulge)
    {
        var start = points[^1];
        if (Math.Abs(bulge) * start.DistanceTo(end) / 2 < GeometryTolerance)
        {
            return;
        }

        // Bulge = tan(signed sweep / 4). A one-degree chord deviates by at most 0.00381% of the radius.
        const double MaxStepDegrees = 1;
        var sweep = double.RadiansToDegrees(4 * Math.Atan(bulge));
        var segments = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweep) / MaxStepDegrees));
        var rotation = Transform2.RotationDegrees(sweep / segments);

        var chord = end - start;
        // The signed distance from the chord midpoint to the center is half the chord times cot(sweep / 2).
        var center = (start + end) / 2 + new Point2(-chord.Y, chord.X) * ((1 / bulge - bulge) / 4);
        var radius = start - center;
        for (var i = 1; i < segments; i++)
        {
            radius = rotation.Apply(radius);
            points.Add(center + radius);
        }
    }

    private static bool HasFiniteCoordinates(Point2 point)
    {
        return double.IsFinite(point.X) && double.IsFinite(point.Y);
    }
}
