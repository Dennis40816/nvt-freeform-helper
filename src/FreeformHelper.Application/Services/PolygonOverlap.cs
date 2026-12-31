// Copyright (c) 2027 Dennis Liu. All rights reserved.

using Clipper2Lib;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

internal static class PolygonOverlap
{
    private const int GeometryPrecisionDigits = 6;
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

    internal static double Area(Polygon2 subject, Polygon2 clip)
    {
        // Preserve the unrounded rectangle clip for grid cells and rectangular DXF pads.
        var bounds = clip.Bounds;
        if (IsAxisAlignedRectangle(clip, bounds))
        {
            return Polygon2.IntersectionAreaWithRect(subject, bounds);
        }

        var area = 0d;
        foreach (PolyPathD child in Intersect(subject, clip))
        {
            area += SumArea(child);
        }

        return Math.Max(0d, area);
    }

    internal static Polygon2[] IntersectPolygons(Polygon2 subject, Polygon2 clip)
    {
        // The intersection of two simple outlines can have multiple disconnected pieces.
        var pieces = new List<Polygon2>();
        foreach (PolyPathD child in Intersect(subject, clip))
        {
            pieces.Add(new Polygon2(child.Polygon!.Select(static point => new Point2(point.x, point.y))));
        }

        return pieces.ToArray();
    }

    private static PolyTreeD Intersect(Polygon2 subject, Polygon2 clip)
    {
        var solutionTree = new PolyTreeD();
        Clipper.BooleanOp(
            ClipType.Intersection,
            new PathsD { ToClipperPath(subject) },
            new PathsD { ToClipperPath(clip) },
            solutionTree,
            FillRule.NonZero,
            GeometryPrecisionDigits);
        return solutionTree;
    }

    private static double SumArea(PolyPathD node)
    {
        var area = 0d;
        var polygon = node.Polygon;
        if (polygon is not null && polygon.Count >= 3)
        {
            var absolute = Math.Abs(Clipper.Area(polygon));
            area += node.IsHole ? -absolute : absolute;
        }

        foreach (PolyPathD child in node)
        {
            area += SumArea(child);
        }

        return area;
    }

    private static PathD ToClipperPath(Polygon2 polygon)
    {
        var path = new PathD(polygon.Vertices.Length);
        foreach (var vertex in polygon.Vertices)
        {
            path.Add(new PointD(vertex.X, vertex.Y));
        }

        if (!Clipper.IsPositive(path))
        {
            path.Reverse();
        }

        return path;
    }
}
