using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed record CopperPillarSimulationRequest(
    double CenterX,
    double CenterY,
    double Diameter,
    double PeakValue,
    double BaselineValue = 0d,
    int CircleSegmentCount = 96);

public static class CopperPillarSimulationService
{
    private const double AreaEpsilon = 1e-12;
    private const int MinimumCircleSegments = 16;
    private const int MaximumCircleSegments = 256;

    public static DiffFrameGridProjectionResult ProjectCadOutputToRegularGrid(
        RegularGrid grid,
        IReadOnlyList<CadPad> cadPads,
        IReadOnlyDictionary<int, int> cadOutputFwDiffByCadId,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        CopperPillarSimulationRequest request)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(cadPads);
        ArgumentNullException.ThrowIfNull(cadOutputFwDiffByCadId);
        ArgumentNullException.ThrowIfNull(cadIcIndexByCadId);
        ArgumentNullException.ThrowIfNull(request);

        var rejection = ValidateCadProjectionInputs(grid, cadPads, cadOutputFwDiffByCadId);
        if (rejection is not null)
        {
            return rejection;
        }

        // Physical source is CAD copper overlap; the FW-facing value is written to the CAD Output FW Diff slot.
        var diameter = Math.Max(0d, request.Diameter);
        if (diameter <= AreaEpsilon)
        {
            return DiffFrameGridProjectionResult.Incompatible("Copper diameter must be greater than 0.");
        }

        var circleCenter = new Point2(request.CenterX, request.CenterY);
        var circleRadius = diameter * 0.5d;
        var circle = BuildCirclePolygon(
            circleCenter,
            circleRadius,
            Math.Clamp(request.CircleSegmentCount, MinimumCircleSegments, MaximumCircleSegments));
        var circleBounds = circle.Bounds;
        var circleArea = Math.Max(circle.Area(), AreaEpsilon);
        var valueByRegularPadId = grid.Pads.ToDictionary(
            static pad => pad.RegularPadId,
            _ => request.BaselineValue);
        var primaryRegularByDiff = BuildPrimaryRegularByDiff(grid);

        var touchedCadCount = 0;
        var missingCadOutputCount = 0;
        var missingTargetDiffCount = 0;
        foreach (var cadPad in cadPads)
        {
            if (!cadPad.Bounds.Intersects(circleBounds))
            {
                continue;
            }

            // A contained circle has exact full coverage; clipping rounds coordinates to six digits.
            var overlapArea = ContainsCircle(cadPad.Polygon, circleCenter, circleRadius)
                ? circleArea
                : PolygonOverlap.Measure(cadPad.Polygon, circle).Intersection;
            if (overlapArea <= AreaEpsilon)
            {
                continue;
            }

            touchedCadCount++;
            if (!cadOutputFwDiffByCadId.TryGetValue(cadPad.Id, out var outputFwDiffIndex) ||
                !cadIcIndexByCadId.TryGetValue(cadPad.Id, out var icIndex))
            {
                missingCadOutputCount++;
                continue;
            }

            if (!primaryRegularByDiff.TryGetValue(new NotchDiffKey(icIndex, outputFwDiffIndex), out var targetRegular))
            {
                missingTargetDiffCount++;
                continue;
            }

            valueByRegularPadId[targetRegular.RegularPadId] += request.PeakValue * (overlapArea / circleArea);
        }

        var cells = BuildProjectionCells(grid, valueByRegularPadId);
        var diagnostics = BuildCadProjectionDiagnostic(touchedCadCount, missingCadOutputCount, missingTargetDiffCount);
        return new DiffFrameGridProjectionResult(true, diagnostics, cells);
    }

    private static DiffFrameGridProjectionResult? ValidateCadProjectionInputs(
        RegularGrid grid,
        IReadOnlyList<CadPad> cadPads,
        IReadOnlyDictionary<int, int> cadOutputFwDiffByCadId)
    {
        if (grid.Pads.Count == 0)
        {
            return DiffFrameGridProjectionResult.Incompatible("Regular grid has no pads.");
        }

        if (cadPads.Count == 0 || cadOutputFwDiffByCadId.Count == 0)
        {
            return DiffFrameGridProjectionResult.Incompatible(
                "Copper CAD projection requires CAD pads and CAD Output FW Diff mapping.");
        }

        return null;
    }

    private static Dictionary<NotchDiffKey, RegularPad> BuildPrimaryRegularByDiff(RegularGrid grid)
    {
        return grid.Pads
            .GroupBy(static pad => new NotchDiffKey(pad.IcIndex, pad.DiffIndex))
            .ToDictionary(
                static group => group.Key,
                static group => group
                    .OrderBy(static pad => pad.Row)
                    .ThenBy(static pad => pad.Col)
                    .First());
    }

    private static DiffFrameGridCellValue[] BuildProjectionCells(
        RegularGrid grid,
        Dictionary<int, double> valueByRegularPadId)
    {
        return grid.Pads
            .Select(pad => new DiffFrameGridCellValue(
                pad.Row,
                pad.Col,
                pad.Row,
                pad.Col,
                pad.RegularPadId,
                valueByRegularPadId[pad.RegularPadId]))
            .ToArray();
    }

    private static Polygon2 BuildCirclePolygon(Point2 center, double radius, int segmentCount)
    {
        var points = new Point2[segmentCount];
        for (var index = 0; index < segmentCount; index++)
        {
            var angle = (Math.PI * 2d * index) / segmentCount;
            points[index] = new Point2(
                center.X + (radius * Math.Cos(angle)),
                center.Y + (radius * Math.Sin(angle)));
        }

        return new Polygon2(points);
    }

    private static string? BuildCadProjectionDiagnostic(
        int touchedCadCount,
        int missingCadOutputCount,
        int missingTargetDiffCount)
    {
        if (missingCadOutputCount == 0 && missingTargetDiffCount == 0)
        {
            return null;
        }

        return $"Copper CAD projection touched {touchedCadCount} CAD pad(s); missing CAD output mapping={missingCadOutputCount}, missing target regular diff={missingTargetDiffCount}.";
    }

    private static bool ContainsCircle(Polygon2 polygon, Point2 center, double radius)
    {
        if (!polygon.Contains(center))
        {
            return false;
        }

        // Checking every edge also handles concave pads; bounds or vertices alone cannot prove containment.
        for (var index = 0; index < polygon.Vertices.Length; index++)
        {
            var start = polygon.Vertices[index];
            var end = polygon.Vertices[(index + 1) % polygon.Vertices.Length];
            var edge = end - start;
            var offset = center - start;
            var lengthSquared = (edge.X * edge.X) + (edge.Y * edge.Y);
            var dot = (offset.X * edge.X) + (offset.Y * edge.Y);
            if (lengthSquared == 0d || dot <= 0d || dot >= lengthSquared)
            {
                if (center.DistanceTo(dot <= 0d ? start : end) < radius)
                {
                    return false;
                }
            }
            else
            {
                // Avoid rounding an interior closest point when the circle is exactly tangent.
                var cross = (offset.X * edge.Y) - (offset.Y * edge.X);
                if ((cross * cross) < (radius * radius * lengthSquared))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
