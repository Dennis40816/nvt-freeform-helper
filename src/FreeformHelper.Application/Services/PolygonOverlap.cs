// Copyright (c) 2027 Dennis Liu. All rights reserved.

using Clipper2Lib;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

internal static class PolygonOverlap
{
    // Clipper's six-decimal grid applies to both inputs and the intersection.
    private const double CoordinateScale = 1_000_000;
    private const double AreaScale = CoordinateScale * CoordinateScale;
    private const double EdgeTolerance = 1e-12;

    internal static bool IsAxisAlignedRectangle(Polygon2 polygon, Rect2 bounds)
    {
        for (var i = 0; i < polygon.Vertices.Length; i++)
        {
            var a = polygon.Vertices[i];
            var b = polygon.Vertices[(i + 1) % polygon.Vertices.Length];
            var horizontal = OnEdge(a.Y, b.Y, bounds.MinY) || OnEdge(a.Y, b.Y, bounds.MaxY);
            var vertical = OnEdge(a.X, b.X, bounds.MinX) || OnEdge(a.X, b.X, bounds.MaxX);
            if (!horizontal && !vertical)
            {
                return false;
            }
        }

        return true;

        // A quarter-turn DXF transform can leave a small residual at either endpoint.
        static bool OnEdge(double start, double end, double edge) =>
            Math.Abs(start - edge) <= EdgeTolerance && Math.Abs(end - edge) <= EdgeTolerance;
    }

    internal static (double Intersection, double SubjectArea, double ClipArea) Measure(Polygon2 subject, Polygon2 clip)
    {
        // Preserve the unrounded rectangle clip for grid cells and rectangular DXF pads.
        var bounds = clip.Bounds;
        if (IsAxisAlignedRectangle(clip, bounds))
        {
            return (Polygon2.IntersectionAreaWithRect(subject, bounds), subject.Area(), clip.Area());
        }

        var subjectPath = ToClipperPath(subject);
        var clipPath = ToClipperPath(clip);
        var intersection = Intersect(subjectPath, clipPath);
        return (intersection.Area() / AreaScale, Area(subjectPath), Area(clipPath));
    }

    internal static double AreaAtClipPrecision(Polygon2 polygon) => Area(ToClipperPath(polygon));

    private static double Area(Path64 path) => Math.Abs(Clipper.Area(path)) / AreaScale;

    internal static Polygon2[] IntersectPolygons(Polygon2 subject, Polygon2 clip)
    {
        // The intersection of two simple outlines can have multiple disconnected pieces.
        var pieces = new List<Polygon2>();
        foreach (PolyPath64 child in Intersect(ToClipperPath(subject), ToClipperPath(clip)))
        {
            pieces.Add(new Polygon2(child.Polygon!.Select(static point =>
                new Point2(point.X / CoordinateScale, point.Y / CoordinateScale))));
        }

        return pieces.ToArray();
    }

    private static PolyTree64 Intersect(Path64 subject, Path64 clip)
    {
        var solutionTree = new PolyTree64();
        Clipper.BooleanOp(
            ClipType.Intersection,
            new Paths64 { subject },
            new Paths64 { clip },
            solutionTree,
            FillRule.NonZero);
        return solutionTree;
    }

    private static Path64 ToClipperPath(Polygon2 polygon)
    {
        var path = new Path64(polygon.Vertices.Length);
        foreach (var vertex in polygon.Vertices)
        {
            path.Add(new Point64(vertex.X * CoordinateScale, vertex.Y * CoordinateScale));
        }

        return path;
    }
}
