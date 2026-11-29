// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class RegularGridCandidateCoverageBehaviorTests
{
    private static readonly int[] _bothLocalIds = [1, 2];
    private static readonly int[] _widthOnlyIds = [2];
    private static readonly int[] _rowMajorIds = [0, 1, 2, 4, 5, 6];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PublicLocalSizing_MatchAndAllocationIncludeEveryOverlap(bool changeHeight)
    {
        var grid = BuildLocallySizedGrid(changeHeight);
        var cad = TestGeometryFactory.CreateCadPad(1, "SYNTHETIC", 5.25, 5.25, 5.75, 5.75);
        var expectedIds = changeHeight ? _bothLocalIds : _widthOnlyIds;

        Assert.Equal(expectedIds, RegularGridCandidateQuery.QueryByBounds(grid, cad.Bounds)
            .Select(static pad => pad.RegularPadId));
        AssertOverlapResults(grid, cad);
        Assert.True(NotchAllocationService.HasQ7PositiveAllocationInIc(cad, grid, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MappingAnalyzer_LocalSizesRetainAllOverlappingDiagnostics(int padding)
    {
        var grid = BuildLocallySizedGrid(changeHeight: true);
        var cad = TestGeometryFactory.CreateCadPad(1, "SYNTHETIC", 5.25, 5.25, 5.75, 5.75);
        var result = DxfRegularMappingAnalyzer.Analyze(new CadPadSet([cad]), grid, new IndexMappingSettings
        {
            CandidatePaddingCells = padding,
            WeightIou = 1,
            WeightCentroidDistance = 0,
            WeightAreaRatio = 0,
            DiagnosticTopK = 4,
        });

        Assert.InRange(Assert.Single(result.Pairs).RegularPadIndex, 1, 2);
        var issue = Assert.Single(result.Report.Issues, static item => item.Kind == DxfRegularMappingIssueKind.Ambiguous);
        Assert.NotNull(issue.TopCandidates);
        Assert.Equal(_bothLocalIds, issue.TopCandidates.Select(static item => item.RegularPadIndex).Order());
    }

    [Fact]
    public void SharedEdges_PreserveRangesPaddingAndRowMajorOrder()
    {
        var grid = TestGeometryFactory.CreateRegularGrid(3, 4, cellWidth: 10, cellHeight: 10);
        var cases = new[]
        {
            (new Rect2(11, 11, 12, 12), 0, (1, 1, 1, 1)),
            (new Rect2(5, 5, 25, 15), 0, (0, 1, 0, 2)),
            (new Rect2(10, 10, 20, 20), 0, (1, 2, 1, 2)),
            (new Rect2(-5, -5, -1, -1), 0, (0, 0, 0, 0)),
            (new Rect2(50, 50, 60, 60), 0, (2, 2, 3, 3)),
            (new Rect2(11, 11, 22, 22), 1, (0, 2, 0, 3)),
            (new Rect2(11, 11, 12, 12), -1, (1, 1, 1, 1)),
        };
        foreach (var (bounds, padding, expected) in cases)
        {
            Assert.Equal(expected, RegularGridCandidateQuery.GetCandidateRange(grid, bounds, padding));
        }

        Assert.Equal(_rowMajorIds,
            RegularGridCandidateQuery.QueryByBounds(grid, cases[1].Item1).Select(static pad => pad.RegularPadId));
        AssertOverlapResults(grid, TestGeometryFactory.CreateCadPad(1, "SYNTHETIC", 11, 11, 12, 12));
    }

    [Fact]
    public void LocalSizes_FixedSeedQueriesMatchBruteForce()
    {
        var random = new Random(72628);
        for (var sample = 0; sample < 40; sample++)
        {
            var grid = CreateRandomGrid(random, varyHeight: sample % 2 == 0, arrangement: sample % 4);
            for (var query = 0; query < 20; query++)
            {
                var x = random.NextDouble() * 24 - 2;
                var y = random.NextDouble() * 24 - 2;
                var cad = TestGeometryFactory.CreateCadPad(query, "SYNTHETIC", x, y,
                    x + 0.1 + random.NextDouble() * 4, y + 0.1 + random.NextDouble() * 4);
                var expected = grid.Pads.Where(pad => pad.Bounds.Intersects(cad.Bounds));

                Assert.Equal(expected, RegularGridCandidateQuery.QueryByBounds(grid, cad.Bounds, query % 3));
                AssertOverlapResults(grid, cad);
                Assert.Equal(ResolveCellByFullScan(grid, cad.Centroid), DxfIndexAssigner.ResolveGridCell(grid, cad.Centroid));
            }
            AssertTouchingCandidates(grid);
        }
    }

    [Fact]
    public void SeparatedCellsNarrowTheRangeAndKeepInclusiveTouches()
    {
        var grid = CreateSeparatedGrid();

        Assert.Equal((0, 0, 4, 4), RegularGridCandidateQuery.GetCandidateRange(grid, new Rect2(12.25, 0.25, 12.75, 0.75)));
        Assert.Equal((0, 1, 3, 5), RegularGridCandidateQuery.GetCandidateRange(grid, new Rect2(12.25, 0.25, 12.75, 0.75), 1));
        Assert.Equal((0, 0, 4, 4), RegularGridCandidateQuery.GetCandidateRange(grid, new Rect2(13, 0.25, 13.5, 0.75)));
    }

    [Theory]
    [InlineData(2, 0.5)]
    [InlineData(-2, 0.5)]
    [InlineData(40, 0.5)]
    [InlineData(12.5, 2)]
    public void EmptyProjectionRetainsTheFullRangeForDxfNearestFallback(double x, double y)
    {
        var grid = CreateSeparatedGrid();
        var point = new Point2(x, y);

        Assert.Equal((0, 1, 0, 11), RegularGridCandidateQuery.GetCandidateRange(grid, new Rect2(x, y, x, y), 4));
        Assert.Equal(ResolveCellByFullScan(grid, point), DxfIndexAssigner.ResolveGridCell(grid, point));
    }

    [Fact]
    public void EmptyCellIntersectionRetainsNearestCellOutsideThePaddedProjection()
    {
        var pads = Enumerable.Range(0, 12).Select(col => TestGeometryFactory.CreateRegularPad(0, col, col,
            col < 5 ? -100 : 100, 1000, col < 5 ? -99 : 101, 1001)).ToArray();
        pads[0] = TestGeometryFactory.CreateRegularPad(0, 0, 0, -2, -0.5, -1, 0.5);
        pads[5] = TestGeometryFactory.CreateRegularPad(0, 5, 5, -1, 1000, 1, 1001);
        pads[11] = TestGeometryFactory.CreateRegularPad(0, 11, 11, 100, -0.5, 101, 0.5);
        var grid = new RegularGrid(1, 12, Enumerable.Range(0, 13).Select(static i => (double)i).ToArray(), [0, 1], pads);
        var point = new Point2(0, 0);

        Assert.Equal((0, 0, 5, 5), RegularGridCandidateQuery.GetCandidateRange(grid, new Rect2(0, 0, 0, 0)));
        Assert.Equal((0, 0, 0, 11), RegularGridCandidateQuery.GetCandidateRange(grid, new Rect2(0, 0, 0, 0), 4));
        Assert.Equal((0, 0), DxfIndexAssigner.ResolveGridCell(grid, point));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PointLookup_LocalSizeBeyondOldSearchWindowFindsContainingCell(bool transpose)
    {
        var rows = transpose ? 12 : 2;
        var cols = transpose ? 2 : 12;
        var pads = new List<RegularPad>();
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < cols; col++)
            {
                var start = col == 0 ? 0 : 9 + (col - 1) * 3.0 / 11;
                var end = col == 0 ? 9 : 9 + col * 3.0 / 11;
                var bounds = row == 0 ? new Rect2(col, row, col + 1, row + 1) : new Rect2(start, row, end, row + 1);
                if (transpose)
                {
                    start = row == 0 ? 0 : 9 + (row - 1) * 3.0 / 11;
                    end = row == 0 ? 9 : 9 + row * 3.0 / 11;
                    bounds = col == 0 ? new Rect2(col, row, col + 1, row + 1) : new Rect2(col, start, col + 1, end);
                }
                pads.Add(TestGeometryFactory.CreateRegularPad(row, col, row * cols + col,
                    bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY));
            }
        }
        var grid = new RegularGrid(rows, cols,
            Enumerable.Range(0, cols + 1).Select(static i => (double)i).ToArray(),
            Enumerable.Range(0, rows + 1).Select(static i => (double)i).ToArray(), pads);
        var point = transpose ? new Point2(1.5, 8.5) : new Point2(8.5, 1.5);

        Assert.Equal(transpose ? (0, 1) : (1, 0), DxfIndexAssigner.ResolveGridCell(grid, point));
    }

    private static RegularGrid BuildLocallySizedGrid(bool changeHeight)
    {
        var settings = new GridSettings
        {
            XChannels = 2,
            YChannels = 2,
            CascadeNum = 1,
            ActiveAreaWidth = 10,
            ActiveAreaHeight = 10,
            PanelBiasX = 0,
            PanelBiasY = 0,
            AlignmentMode = GridAlignmentMode.FromPanelAa,
            WidthScope = WidthAdjustmentScope.RowLocal,
            HeightScope = HeightAdjustmentScope.ColumnLocal,
        };
        _ = GridBuildService.Build(null, settings, settings.AlignmentMode);
        var sizing = PadEditUseCase.ApplySizing(settings, settings.AlignmentMode,
            cad: null, rows: [1], cols: [0], widthMm: 6m, heightMm: null);
        Assert.True(sizing.Success, sizing.Error);
        var grid = GridBuildService.Build(null, settings, settings.AlignmentMode);
        if (changeHeight)
        {
            sizing = PadEditUseCase.ApplySizing(settings, settings.AlignmentMode,
                cad: null, rows: [0], cols: [1], widthMm: null, heightMm: 6m);
            Assert.True(sizing.Success, sizing.Error);
            grid = GridBuildService.Build(null, settings, settings.AlignmentMode);
        }
        return grid;
    }

    private static RegularGrid CreateRandomGrid(Random random, bool varyHeight, int arrangement)
    {
        var rows = random.Next(2, 8);
        var cols = random.Next(2, 8);
        var xEdges = Enumerable.Range(0, rows).Select(_ => RandomEdges(random, cols)).ToArray();
        var yEdges = Enumerable.Range(0, cols).Select(_ => RandomEdges(random, rows)).ToArray();
        var pads = new List<RegularPad>();
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < cols; col++)
            {
                var y = yEdges[varyHeight ? col : 0];
                var bounds = new Rect2(xEdges[row][col], y[row], xEdges[row][col + 1], y[row + 1]);
                bounds = arrangement switch
                {
                    1 => new Rect2(bounds.MinX, bounds.MinY, bounds.MinX + bounds.Width * 0.6, bounds.MinY + bounds.Height * 0.6),
                    2 => bounds.Inflate(random.NextDouble() * 3, random.NextDouble() * 3),
                    3 => CreateUnorderedBounds(random),
                    _ => bounds,
                };
                pads.Add(TestGeometryFactory.CreateRegularPad(row, col, row * cols + col,
                    bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY));
            }
        }
        return new RegularGrid(rows, cols, xEdges[0], yEdges[0], pads);
    }

    private static double[] RandomEdges(Random random, int count)
    {
        var sizes = Enumerable.Range(0, count).Select(_ => 0.1 + random.NextDouble()).ToArray();
        var edges = new double[count + 1];
        var total = sizes.Sum();
        for (var i = 0; i < count; i++)
        {
            edges[i + 1] = edges[i] + 20 * sizes[i] / total;
        }
        return edges;
    }

    private static RegularGrid CreateSeparatedGrid()
    {
        var pads = Enumerable.Range(0, 24).Select(index => TestGeometryFactory.CreateRegularPad(
            index / 12, index % 12, index, index % 12 * 3, index / 12 * 3, index % 12 * 3 + 1, index / 12 * 3 + 1)).ToArray();
        return new RegularGrid(2, 12, Enumerable.Range(0, 13).Select(static i => i * 3.0).ToArray(), [0, 3, 6], pads);
    }

    private static Rect2 CreateUnorderedBounds(Random random)
    {
        var x = random.NextDouble() * 20;
        var y = random.NextDouble() * 20;
        return new Rect2(x, y, x + 0.1 + random.NextDouble() * 8, y + 0.1 + random.NextDouble() * 8);
    }

    private static void AssertTouchingCandidates(RegularGrid grid)
    {
        foreach (var pad in grid.Pads)
        {
            var bounds = new Rect2(pad.Bounds.MaxX, pad.Bounds.MinY, pad.Bounds.MaxX + 0.5, pad.Bounds.MaxY);
            Assert.Equal(grid.Pads.Where(candidate => candidate.Bounds.Intersects(bounds)),
                RegularGridCandidateQuery.QueryByBounds(grid, bounds));
        }
    }

    private static (int Row, int Col) ResolveCellByFullScan(RegularGrid grid, Point2 point)
    {
        var row = Math.Clamp(grid.YEdges.TakeWhile(edge => edge <= point.Y).Count() - 1, 0, grid.Rows - 1);
        var col = Math.Clamp(grid.XEdges.TakeWhile(edge => edge <= point.X).Count() - 1, 0, grid.Cols - 1);
        if (grid.GetPad(row, col).Bounds.Contains(point))
        {
            return (row, col);
        }
        var containing = grid.Pads.Where(pad => pad.Bounds.Contains(point))
            .OrderBy(pad => Math.Abs(pad.Row - row) + Math.Abs(pad.Col - col))
            .ThenBy(pad => CellDistanceSquared(pad, point)).FirstOrDefault();
        var chosen = containing ?? grid.Pads.OrderBy(pad => CellDistanceSquared(pad, point)).First();
        return (chosen.Row, chosen.Col);
    }

    private static double CellDistanceSquared(RegularPad pad, Point2 point)
    {
        var center = pad.Centroid;
        return (center.X - point.X) * (center.X - point.X) + (center.Y - point.Y) * (center.Y - point.Y);
    }

    private static void AssertOverlapResults(RegularGrid grid, CadPad cad)
    {
        var overlaps = grid.Pads.Select(pad => (Pad: pad, Area: Polygon2.IntersectionAreaWithRect(cad.Polygon, pad.Bounds))).ToArray();
        var expectedLinks = overlaps.Where(static item => item.Area > Math.Max(1e-6, item.Pad.Area * 0.00001)).ToArray();
        var links = PadMatcher.Match(new CadPadSet([cad]), grid).Links.OrderBy(static link => link.RegularPadId).ToArray();
        Assert.Equal(expectedLinks.Select(static item => item.Pad.RegularPadId), links.Select(static link => link.RegularPadId));
        for (var i = 0; i < links.Length; i++)
        {
            Assert.Equal(expectedLinks[i].Area, links[i].OverlapArea, 10);
            Assert.Equal(expectedLinks[i].Area / expectedLinks[i].Pad.Area, links[i].RegularCoverage, 10);
            Assert.Equal(expectedLinks[i].Area / cad.Area, links[i].CadCoverage, 10);
        }
        var expectedAllocations = overlaps.Where(item => item.Area > 0 && NotchThresholdQ7Contract.EncodeFraction(item.Area / cad.Area) > 0).ToArray();
        var allocations = NotchAllocationService.BuildAllocations(cad, grid).OrderBy(static item => item.Pad.RegularPadId).ToArray();
        Assert.Equal(expectedAllocations.Select(static item => item.Pad.RegularPadId), allocations.Select(static item => item.Pad.RegularPadId));
        for (var i = 0; i < allocations.Length; i++)
        {
            var ratio = expectedAllocations[i].Area / cad.Area;
            Assert.Equal(ratio, allocations[i].Ratio, 10);
            Assert.Equal(NotchThresholdQ7Contract.EncodeFraction(ratio), allocations[i].Q7);
        }
    }
}
