using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>
/// DXF reference pads keep their outlines through matching, allocation and owner lookup (#64).
/// </summary>
public sealed class DxfRegularShapeMatchCharacterizationTests
{
    [Fact]
    public void BuildFromLayer_TriangleLayerPad_IsAcceptedAsARegularPad()
    {
        var grid = BuildTriangleGrid();

        var pad = Assert.Single(grid.Pads);
        Assert.Equal(3, pad.Polygon.Vertices.Length);
        Assert.Equal(2.0, pad.Bounds.MaxX, 9);
        Assert.Equal(2.0, pad.Bounds.MaxY, 9);
    }

    [Fact]
    public void Overlap_SquareBisectedByTriangleEdge_CountsOnlyTheInsideHalf()
    {
        var grid = BuildTriangleGrid();
        var square = TestGeometryFactory.CreateCadPad(1, "CAD", 0.5, 0.5, 1.5, 1.5);

        var link = Assert.Single(PadMatcher.Match(new CadPadSet([square]), grid).Links);
        var allocation = Assert.Single(NotchAllocationService.BuildAllocations(square, grid));
        var owner = Assert.Single(RegularPadOwnerShares.ComputeOwnerInfosForRegular(grid.Pads[0], [square], 0));

        Assert.Equal(0.5, link.OverlapArea);
        Assert.Equal(0.5, link.CadCoverage);
        Assert.Equal(0.25, link.RegularCoverage);
        Assert.Equal(0.5, allocation.Ratio);
        Assert.Equal(64, allocation.Q7);
        Assert.Equal(25, owner.RatioPercent);
    }

    [Fact]
    public void Overlap_SquareInEmptyCornerOfTriangleBounds_HasNoMatchAllocationOrOwner()
    {
        var grid = BuildTriangleGrid();
        var regular = grid.Pads[0];
        var square = TestGeometryFactory.CreateCadPad(1, "CAD", 1.5, 1.5, 1.8, 1.8);
        Assert.All(square.Polygon.Vertices, static vertex => Assert.True(vertex.X + vertex.Y > 2.0));
        Assert.Equal(0.09, Polygon2.IntersectionAreaWithRect(square.Polygon, regular.Bounds), 9);

        var result = PadMatcher.Match(new CadPadSet([square]), grid);

        Assert.Empty(result.Links);
        Assert.Null(regular.MatchedCadPadId);
        Assert.Empty(NotchAllocationService.BuildAllocations(square, grid));
        Assert.False(NotchAllocationService.HasQ7PositiveAllocationInIc(square, grid, regular.IcIndex));
        Assert.Empty(RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [square], 0));
    }

    [Fact]
    public void Analyze_SquareBisectedByTriangleEdge_UsesPolygonIntersectionOverUnion()
    {
        var square = TestGeometryFactory.CreateCadPad(1, "CAD", 0.5, 0.5, 1.5, 1.5);
        var settings = new IndexMappingSettings { WeightCentroidDistance = 0, WeightAreaRatio = 0 };

        var result = DxfRegularMappingAnalyzer.Analyze(new CadPadSet([square]), BuildTriangleGrid(), settings);

        // The intersection is half the square. The union is the triangle plus the other half.
        Assert.Equal(0.5 / 2.5, Assert.Single(result.Pairs).Score);
    }

    [Fact]
    public void Analyze_DisjointBoundsKeepDistanceAndAreaScores()
    {
        var reference = new Polygon2([new Point2(0, 0), new Point2(3, 0), new Point2(0, 4)]);
        var shifted = new Polygon2(reference.Vertices.Select(static p => p + new Point2(4, 0)));
        var cad = new CadPadSet([new CadPad(1, "CAD", "P", shifted)]);
        var settings = new IndexMappingSettings { WeightIou = 1, WeightCentroidDistance = 1, WeightAreaRatio = 1 };

        var result = DxfRegularMappingAnalyzer.Analyze(cad, BuildGrid(reference), settings);

        // Equal weights average zero IoU, a distance score of 1 - 4/5 and equal areas.
        Assert.Equal(0.4, Assert.Single(result.Pairs).Score, 12);
    }

    [Fact]
    public void BoundaryQuery_PadInEmptyCorner_IsNeitherOwnerNorBlocker()
    {
        var regular = BuildTriangleGrid().Pads[0];
        var inside = TestGeometryFactory.CreateCadPad(1, "CAD", 0, 0, 1, 1);
        var outside = TestGeometryFactory.CreateCadPad(2, "CAD", 1.5, 1.5, 1.8, 1.8);
        var query = NotchV22CompensationService.CreateBoundaryQueryContext([inside, outside], 0.001);

        Assert.Same(inside, Assert.Single(query.GetStrictOwnerCadPads(regular)));
        Assert.Empty(query.GetBlockingCadPads(regular, inside.Id));
    }

    [Fact]
    public void Compute_UnobstructedTriangle_ExpandsFromTheClippedSeedToTheReferenceOutline()
    {
        var grid = BuildTriangleGrid();
        var square = TestGeometryFactory.CreateCadPad(1, "CAD", 0.5, 0.5, 1.5, 1.5);

        var result = NotchV22CompensationService.Compute(square, grid, enableToRegular: true, enableToFull: true);

        Assert.Equal(0.5, Assert.Single(result.ToFullSeedPolygons).Area());
        Assert.Equal(2, Assert.Single(result.ToFullCandidatePolygons).Area());
        Assert.Equal(2, Assert.Single(result.ToFullPolygons).Area());
        var debug = Assert.Single(result.RegularDebugInfos);
        Assert.Equal(2, debug.ReachableArea);
        // Each row includes the cell cut by the diagonal, giving 40 + 39 + ... + 1.
        Assert.Equal(820, debug.TotalCellCount);
    }

    [Fact]
    public void Compute_FullyCoveredLShapeCountsOnlyCellsInsideTheReference()
    {
        var grid = BuildGrid(new Polygon2(
        [
            new Point2(0, 0), new Point2(2, 0), new Point2(2, 1),
            new Point2(1, 1), new Point2(1, 2), new Point2(0, 2),
        ]));
        var square = TestGeometryFactory.CreateCadPad(1, "CAD", 0, 0, 2, 2);

        var result = NotchV22CompensationService.Compute(square, grid, enableToRegular: true, enableToFull: true);

        // The missing quadrant removes 20 by 20 cells from the 40 by 40 grid.
        var debug = Assert.Single(result.RegularDebugInfos);
        Assert.Equal(1200, debug.TotalCellCount);
        Assert.Equal(1200, debug.SourceCellCount);
        Assert.Equal(1200, debug.ReachableCellCount);
        Assert.Equal(0, debug.BlockedCellCount);
    }

    [Fact]
    public void Compute_FullyCoveredTriangleBlockScaledToOneThird_CountsEveryCoveredCell()
    {
        var grid = BuildScaledTriangleGrid();
        var square = TestGeometryFactory.CreateCadPad(1, "CAD", 0, 0, 4, 4);

        var result = NotchV22CompensationService.Compute(square, grid, enableToRegular: true, enableToFull: true);

        var debug = Assert.Single(result.RegularDebugInfos);
        // Scaling preserves the 40 + 39 + ... + 1 cells along and below the diagonal.
        Assert.Equal((820, 820, 820), (debug.SourceCellCount, debug.ReachableCellCount, debug.TotalCellCount));
    }

    [Fact]
    public void Overlap_IdenticalScaledTriangles_HaveFullCoverageAndNoRoomToExpand()
    {
        var grid = BuildScaledTriangleGrid();
        var regular = grid.Pads[0];
        var cad = new CadPad(1, "CAD", "P", regular.Polygon);
        var pads = new CadPadSet([cad]);

        var link = Assert.Single(PadMatcher.Match(pads, grid).Links);
        var allocation = Assert.Single(NotchAllocationService.BuildAllocations(cad, grid));
        var owner = Assert.Single(RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [cad], 0));
        var mapping = DxfRegularMappingAnalyzer.Analyze(pads, grid, new IndexMappingSettings());
        var result = NotchV22CompensationService.Compute(cad, grid,
            enableToRegular: true, enableToFull: true, strictOverlapRatioOverride: 0);

        Assert.Equal((1d, 1d), (link.RegularCoverage, link.CadCoverage));
        Assert.Equal(1d, allocation.Ratio);
        Assert.Equal(100d, owner.RatioPercent);
        Assert.Equal(1d, Assert.Single(mapping.Pairs).Score);
        Assert.Equal(1d, result.ToRegularRatio);
        Assert.False(Assert.Single(result.RegularDebugInfos).IsToFullBoundaryCandidate);
    }

    [Fact]
    public void Compute_SymmetricOwnersOnSlantedPad_SplitOnlyTheReferenceArea()
    {
        var grid = BuildGrid(new Polygon2(
            [new Point2(0, 0), new Point2(2, 0), new Point2(1.5, 2), new Point2(0.5, 2)]));
        var left = TestGeometryFactory.CreateCadPad(1, "CAD", 0.25, 0, 0.75, 0.5);
        var right = TestGeometryFactory.CreateCadPad(2, "CAD", 1.25, 0, 1.75, 0.5);

        var result = NotchV22CompensationService.Compute(left, grid,
            enableToRegular: true, enableToFull: true, allCadPads: [left, right]);

        // The trapezoid has area 3 and the two owners mirror each other across its center.
        Assert.Equal(1.5, Assert.Single(result.RegularDebugInfos).ReachableArea, 9);
        Assert.Equal(1.5, result.ToFullPolygons.Sum(static polygon => polygon.Area()), 9);
    }

    [Fact]
    public void BuildAllocations_QuarterTurnReferenceKeepsRectangleQ7()
    {
        // A DXF block rotation retains the small cosine of a quarter turn.
        var cos = Math.Cos(Math.PI / 2);
        var grid = BuildGrid(new Polygon2(
            [new Point2(0, 0), new Point2(cos, 1), new Point2(cos - 1, cos + 1), new Point2(-1, cos)]));
        var cad = new CadPad(1, "CAD", "P", new Polygon2(
            [new Point2(-0.3125, 0), new Point2(0.6875, 0), new Point2(-0.3125, 0.1875)]));

        var allocation = Assert.Single(NotchAllocationService.BuildAllocations(cad, grid));

        // The uncovered triangle is 11/16 of the original in each dimension, leaving 67.5 Q7 units.
        Assert.Equal(68, allocation.Q7);
    }

    [Fact]
    public void RectangleWithStraightCadOutline_PreservesRectangleClippingBits()
    {
        var grid = BuildGrid(TestGeometryFactory.CreateRect(0, 0, 1, 1));
        var regular = grid.Pads[0];
        // The sloped edge crosses the rectangle at a precision finer than Clipper's six digits.
        var cad = new CadPad(1, "CAD", "P", new Polygon2(
            [new Point2(0, 0), new Point2(2, 0), new Point2(0, 0.87654321)]));
        var area = Polygon2.IntersectionAreaWithRect(cad.Polygon, regular.Bounds);

        var link = Assert.Single(PadMatcher.Match(new CadPadSet([cad]), grid).Links);
        var allocation = Assert.Single(NotchAllocationService.BuildAllocations(cad, grid));
        var owner = Assert.Single(RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [cad], 0));

        Assert.Equal(BitConverter.GetBytes(area), BitConverter.GetBytes(link.OverlapArea));
        Assert.Equal(BitConverter.GetBytes(area), BitConverter.GetBytes(link.RegularCoverage));
        Assert.Equal(BitConverter.GetBytes(area / cad.Area), BitConverter.GetBytes(link.CadCoverage));
        Assert.Equal(BitConverter.GetBytes(area / cad.Area), BitConverter.GetBytes(allocation.Ratio));
        Assert.Equal(BitConverter.GetBytes(area * 100), BitConverter.GetBytes(owner.RatioPercent));
        Assert.Equal(96, allocation.Q7);
    }

    private static RegularGrid BuildScaledTriangleGrid()
    {
        const string dxf =
            "0\nSECTION\n2\nBLOCKS\n0\nBLOCK\n2\nTRI\n10\n0\n20\n0\n" +
            "0\nLWPOLYLINE\n8\n0\n70\n1\n10\n0\n20\n0\n10\n10\n20\n0\n10\n0\n20\n10\n" +
            "0\nENDBLK\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n" +
            "0\nINSERT\n8\nREG\n2\nTRI\n10\n0\n20\n0\n41\n0.3333333333333333\n42\n0.3333333333333333\n" +
            "0\nENDSEC\n0\nEOF\n";
        using var stream = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(dxf));
        return BuildGrid(Assert.Single(DxfPadImporter.Import(stream).Pads).Polygon);
    }

    private static RegularGrid BuildTriangleGrid()
    {
        var triangle = new Polygon2(new[]
        {
            new Point2(0, 0),
            new Point2(2, 0),
            new Point2(0, 2),
        });
        return BuildGrid(triangle);
    }

    private static RegularGrid BuildGrid(Polygon2 reference)
    {
        var layer = new CadPadSet(new[] { new CadPad(10, "L", "REG", reference) });
        var settings = new GridSettings { XChannels = 1, YChannels = 1 };
        return DxfRegularLayerGridBuilder.BuildFromLayer(layer, settings);
    }
}
