using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class NotchV22CompensationService
{
    private static IReadOnlyList<Polygon2> BuildToFullPolygons(IReadOnlyList<Polygon2> polygons)
    {
        if (polygons.Count == 0)
        {
            return Array.Empty<Polygon2>();
        }

        var allAxisAlignedRectangles = polygons.All(
            polygon => IsAxisAlignedRectangle(polygon));
        if (!allAxisAlignedRectangles)
        {
            return polygons
                .Where(static polygon => polygon.Area() > AreaEpsilon)
                .ToList();
        }

        // Keep To Full preview in axis-aligned rectangles for clear in-app visualization.
        var rectangles = polygons
            .Select(polygon => polygon.Bounds)
            .Where(rect => rect.Width > AreaEpsilon && rect.Height > AreaEpsilon)
            .ToList();
        if (rectangles.Count == 0)
        {
            return Array.Empty<Polygon2>();
        }

        var merged = MergeRectangles(rectangles);
        return merged
            .Select(static rect => new Polygon2(new[]
            {
                new Point2(rect.MinX, rect.MinY),
                new Point2(rect.MaxX, rect.MinY),
                new Point2(rect.MaxX, rect.MaxY),
                new Point2(rect.MinX, rect.MaxY),
            }))
            .ToList();
    }

    private static List<Rect2> MergeRectangles(IReadOnlyList<Rect2> rectangles)
    {
        const int precision = 9;
        var groupedByX = rectangles
            .GroupBy(rect => (MinX: Math.Round(rect.MinX, precision), MaxX: Math.Round(rect.MaxX, precision)))
            .OrderBy(group => group.Key.MinX)
            .ThenBy(group => group.Key.MaxX);

        var merged = new List<Rect2>();
        foreach (var group in groupedByX)
        {
            var ordered = group
                .OrderBy(rect => rect.MinY)
                .ThenBy(rect => rect.MaxY)
                .ToList();

            if (ordered.Count == 0)
            {
                continue;
            }

            var current = ordered[0];
            for (var i = 1; i < ordered.Count; i++)
            {
                var next = ordered[i];
                if (Math.Abs(next.MinY - current.MaxY) <= AreaEpsilon)
                {
                    current = new Rect2(current.MinX, current.MinY, current.MaxX, Math.Max(current.MaxY, next.MaxY));
                    continue;
                }

                merged.Add(current);
                current = next;
            }

            merged.Add(current);
        }

        return merged;
    }

    private static Polygon2[] BuildCadOverlapPolygons(Polygon2 cadPolygon, Polygon2 regular)
    {
        var regularBounds = regular.Bounds;
        if (!PolygonOverlap.IsAxisAlignedRectangle(regular, regularBounds))
        {
            return PolygonOverlap.IntersectPolygons(cadPolygon, regular);
        }

        var clipped = cadPolygon.ClipAgainstRect(regularBounds);
        if (clipped.Count < 3)
        {
            return Array.Empty<Polygon2>();
        }

        var normalized = NormalizePolygonVertices(clipped);
        if (normalized.Count < 3)
        {
            return Array.Empty<Polygon2>();
        }

        var overlapPolygon = new Polygon2(normalized);
        return overlapPolygon.Area() > AreaEpsilon
            ? new[] { overlapPolygon }
            : Array.Empty<Polygon2>();
    }

    private static double ComputeExactOccupiedAreaInRegular(
        CadPad targetCad,
        RegularPad regularPad,
        CadPad[] blockerCandidates)
    {
        var overlapPolygons = new List<Polygon2>(1 + blockerCandidates.Length);
        overlapPolygons.AddRange(BuildCadOverlapPolygons(targetCad.Polygon, regularPad.Polygon));
        foreach (var blocker in blockerCandidates)
        {
            overlapPolygons.AddRange(BuildCadOverlapPolygons(blocker.Polygon, regularPad.Polygon));
        }

        if (overlapPolygons.Count == 0)
        {
            return 0.0;
        }

        var union = CadPadUnionService.Union(overlapPolygons);
        return PolygonOverlap.IsAxisAlignedRectangle(regularPad.Polygon, regularPad.Bounds)
            ? union.OuterPolygons.Sum(static polygon => polygon.Area())
            : union.OuterPolygons.Sum(PolygonOverlap.AreaAtClipPrecision);
    }

    private static List<Point2> NormalizePolygonVertices(List<Point2> points)
    {
        var normalized = new List<Point2>(points.Count);
        foreach (var point in points)
        {
            if (normalized.Count > 0 && DistanceSquared(normalized[^1], point) <= AreaEpsilon * AreaEpsilon)
            {
                continue;
            }

            normalized.Add(point);
        }

        if (normalized.Count >= 2 && DistanceSquared(normalized[0], normalized[^1]) <= AreaEpsilon * AreaEpsilon)
        {
            normalized.RemoveAt(normalized.Count - 1);
        }

        return normalized;
    }

    private static bool IsAxisAlignedRectangle(Polygon2 polygon)
    {
        if (polygon.Vertices.Length != 4)
        {
            return false;
        }

        var bounds = polygon.Bounds;
        foreach (var point in polygon.Vertices)
        {
            var onHorizontalEdge = Math.Abs(point.Y - bounds.MinY) <= AreaEpsilon || Math.Abs(point.Y - bounds.MaxY) <= AreaEpsilon;
            var onVerticalEdge = Math.Abs(point.X - bounds.MinX) <= AreaEpsilon || Math.Abs(point.X - bounds.MaxX) <= AreaEpsilon;
            if (!onHorizontalEdge || !onVerticalEdge)
            {
                return false;
            }
        }

        return Math.Abs(polygon.Area() - (bounds.Width * bounds.Height)) <= AreaEpsilon;
    }

    private static double DistanceSquared(Point2 a, Point2 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return (dx * dx) + (dy * dy);
    }
}
