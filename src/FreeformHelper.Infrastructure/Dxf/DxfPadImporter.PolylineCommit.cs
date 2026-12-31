using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Infrastructure.Dxf;

public sealed partial class DxfPadImporter
{
    /// <summary>
    /// Attempts to commit a polyline to the list of CAD pads.
    /// Performs validation such as minimum vertex count and closed-polyline filtering.
    /// </summary>
    private static void TryCommitPolyline(
        List<CadPad> pads,
        ref int nextId,
        string layer,
        bool closed,
        List<Point2> vertices,
        DxfImportOptions options)
    {
        // A ring with any non-finite vertex (for example after an INSERT transform overflows) is damaged.
        // Reject the whole ring instead of dropping corners and importing a smaller polygon.
        foreach (var vertex in vertices)
        {
            if (!HasFiniteCoordinates(vertex))
            {
                return;
            }
        }

        var vs = vertices.ToList();
        // Some DXF writers might repeat the first vertex at the end. Remove it if present.
        if (vs.Count >= 2 && vs[0].DistanceTo(vs[^1]) < 1e-9) // Using a small epsilon for double comparison
        {
            vs.RemoveAt(vs.Count - 1);
        }

        // A polygon must have at least 3 vertices after removing the closing vertex.
        if (vs.Count < 3)
        {
            return;
        }

        var isClosed = closed;
        // If option is set to only closed polylines and this one isn't, then skip.
        if (!isClosed && options.OnlyClosedPolylines)
        {
            return;
        }

        var poly = new Polygon2(vs);
        // Add the new CAD pad with a unique ID and a descriptive name.
        pads.Add(new CadPad(nextId++, $"PAD_{nextId}", layer, poly));
    }

    private static ParsedPolyline BuildPolyline(string layer, bool isClosed, List<(double X, double Y, double Bulge)> vertices)
    {
        var points = new List<Point2>(vertices.Count);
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
            previousBulge = bulge;
        }

        if (points.Count >= 2)
        {
            if (points[0].DistanceTo(points[^1]) < 1e-9)
            {
                points.RemoveAt(points.Count - 1);
            }
            else if (isClosed && previousBulge != 0)
            {
                AppendArcInterior(points, points[0], previousBulge);
            }
        }

        return new ParsedPolyline(layer, isClosed, points);
    }

    private static void AppendArcInterior(List<Point2> points, Point2 end, double bulge)
    {
        // Bulge = tan(signed sweep / 4). A one-degree chord deviates by at most 0.00381% of the radius.
        const double MaxStepDegrees = 1;
        var sweep = double.RadiansToDegrees(4 * Math.Atan(bulge));
        var segments = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweep) / MaxStepDegrees));
        var rotation = Transform2.RotationDegrees(sweep / segments);

        var start = points[^1];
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
