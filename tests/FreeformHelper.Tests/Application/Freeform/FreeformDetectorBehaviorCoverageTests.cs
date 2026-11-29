// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class FreeformDetectorBehaviorCoverageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DetectAssignments_WithoutOverlapEvidence_ReturnsNoAssignments(bool useEmptyEvidence)
    {
        var grid = TestGeometryFactory.CreateRegularGrid(2, 2);
        foreach (var pad in grid.Pads)
        {
            pad.Freeform = FreeformType.XYWay;
            pad.MatchScore = 1;
            pad.MatchedCadPadId = 100;
        }
        var settings = new MatchingSettings { FreeformAxisThreshold = 0.2, EnableAutoDetectXy = true };
        var assignments = FreeformDetector.DetectAssignments(grid, settings,
            useEmptyEvidence ? PadMatchResult.Empty : null);
        Assert.Empty(assignments);
        Assert.All(grid.Pads, pad => Assert.Equal(FreeformType.XYWay, pad.Freeform));
        FreeformDetector.ApplyAssignments(grid, assignments);
        Assert.All(grid.Pads, pad => Assert.Equal(FreeformType.None, pad.Freeform));
    }

    [Fact]
    public void DetectAssignments_EmptyMatchFromGeometry_ClearsStalePrimaryMatchesAndTagsNothing()
    {
        var grid = TestGeometryFactory.CreateRegularGrid(1, 2);
        foreach (var pad in grid.Pads)
        {
            pad.MatchedCadPadId = 100;
            pad.MatchScore = 1;
        }
        var cad = new CadPadSet([TestGeometryFactory.CreateCadPad(100, "PAD", 20, 20, 21, 21)]);
        var matches = PadMatcher.Match(cad, grid);
        Assert.Empty(matches.CadToRegular);
        Assert.All(grid.Pads, pad => Assert.Null(pad.MatchedCadPadId));
        Assert.Empty(FreeformDetector.DetectAssignments(grid, new MatchingSettings(), matches));
    }

    [Theory]
    [InlineData(1.0, 0.9, 2.0, 1.3, FreeformType.YWay)]
    [InlineData(1.0, 1.7, 2.0, 2.1, FreeformType.YWay)]
    [InlineData(1.7, 1.0, 2.1, 2.0, FreeformType.XWay)]
    public void DetectAssignments_EdgeSpecialization_PreservesSingleSidedSpillBelowTheAxisThreshold(
        double minX, double minY, double maxX, double maxY, FreeformType expected)
    {
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 3, cols: 3);
        var cad = new CadPadSet([TestGeometryFactory.CreateCadPad(100, "PAD", minX, minY, maxX, maxY)]);
        var matches = PadMatcher.Match(cad, grid);
        var settings = new MatchingSettings { FreeformAxisThreshold = 0.3 };

        Assert.Empty(FreeformDetector.DetectAssignments(grid, settings, matches));
        settings.EnableFreeformEdgeSpecialization = true;
        var assignments = FreeformDetector.DetectAssignments(grid, settings, matches);
        FreeformDetector.ApplyAssignments(grid, assignments);

        Assert.Equal(2, assignments.Count);
        Assert.All(matches.Links, link => Assert.Equal(expected, assignments[link.RegularPadId]));
        Assert.Contains(matches.Links, link => link.RegularCoverage < settings.FreeformAxisThreshold);
        Assert.All(grid.Pads.Where(pad => !assignments.ContainsKey(pad.RegularPadId)),
            pad => Assert.Equal(FreeformType.None, pad.Freeform));
    }

    [Theory]
    [InlineData(false, FreeformType.None)]
    [InlineData(true, FreeformType.XYWay)]
    public void DetectAssignments_CornerSpill_RequiresXyDetectionForBoundarySpecialization(
        bool enableXy, FreeformType expected)
    {
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 3, cols: 3);
        var cad = new CadPadSet([TestGeometryFactory.CreateCadPad(100, "PAD", 0.9, 0.9, 1.3, 1.3)]);
        var matches = PadMatcher.Match(cad, grid);
        var settings = new MatchingSettings
        {
            FreeformAxisThreshold = 0.3,
            EnableFreeformEdgeSpecialization = true,
            EnableAutoDetectXy = enableXy,
        };

        var assignments = FreeformDetector.DetectAssignments(grid, settings, matches);
        FreeformDetector.ApplyAssignments(grid, assignments);

        Assert.Equal(enableXy ? 4 : 0, assignments.Count);
        Assert.All(matches.Links, link => Assert.Equal(expected, grid.Pads[link.RegularPadId].Freeform));
    }

    [Theory]
    [InlineData(3, 0.9, 1.0, 2.1, 2.0)]
    [InlineData(3, 1.0, 0.9, 2.0, 2.1)]
    [InlineData(5, 1.9, 2.0, 2.3, 3.0)]
    public void DetectAssignments_EdgeSpecialization_RejectsTwoSidedJitterAndInteriorSpill(
        int gridSize, double minX, double minY, double maxX, double maxY)
    {
        var grid = TestGeometryFactory.CreateRegularGrid(gridSize, gridSize);
        var surroundingPads = grid.Pads.Select(pad => new CadPad(1000 + pad.RegularPadId, "Cell", "PAD", pad.Polygon));
        var spill = TestGeometryFactory.CreateCadPad(100, "PAD", minX, minY, maxX, maxY);
        var cad = new CadPadSet(surroundingPads.Append(spill).ToArray());
        var matches = PadMatcher.Match(cad, grid);
        var settings = new MatchingSettings
        {
            FreeformAxisThreshold = 0.3,
            EnableFreeformEdgeSpecialization = true,
            EnableAutoDetectXy = true,
        };

        var assignments = FreeformDetector.DetectAssignments(grid, settings, matches);

        Assert.Equal(grid.Pads.Count, matches.RegularToCad.Count);
        Assert.True(matches.CadToRegular[spill.Id].Count >= 2);
        Assert.Empty(assignments);
    }
}
