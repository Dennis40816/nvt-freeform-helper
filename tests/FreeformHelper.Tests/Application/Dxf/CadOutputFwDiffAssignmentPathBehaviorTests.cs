// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CadOutputFwDiffAssignmentPathBehaviorTests
{
    [Theory]
    [InlineData(false, CadOutputFwDiffAutoMode.StrictUnique, false)]
    [InlineData(true, CadOutputFwDiffAutoMode.StrictUnique, false)]
    [InlineData(false, CadOutputFwDiffAutoMode.BestMatchDirect, false)]
    [InlineData(true, CadOutputFwDiffAutoMode.BestMatchDirect, false)]
    [InlineData(false, CadOutputFwDiffAutoMode.BestMatchDirect, true)]
    [InlineData(true, CadOutputFwDiffAutoMode.BestMatchDirect, true)]
    public void Assign_PreservesOverridePriorityCountsAndDiagnosticSampleOrder(
        bool useGrid, CadOutputFwDiffAutoMode mode, bool deferConflicts)
    {
        using var culture = TestCulture.UseEnUs();
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 1, cols: 18);
        var pads = grid.Pads.Select(pad => TestGeometryFactory.CreateCadPad(
            pad.RegularPadId + 1, "Test", pad.Bounds.MinX, pad.Bounds.MinY, pad.Bounds.MaxX, pad.Bounds.MaxY)).ToList();
        var seeds = new Dictionary<int, int?> { [1] = 99, [2] = 23, [3] = 24, [4] = 21, [5] = null, [12] = null };
        foreach (var id in Enumerable.Range(6, 6))
        {
            seeds[id] = 20;
        }
        var overrides = new Dictionary<int, int> { [1] = 20, [2] = 20, [3] = -1, [4] = 21, [5] = 22 };

        var result = CadOutputFwDiffIndexAssignmentService.Assign(
            pads, useGrid ? grid : null, new GridSettings { XChannels = 18, YChannels = 1 },
            mode, seeds, overrides, deferConflictResolution: deferConflicts);

        var unresolved = mode == CadOutputFwDiffAutoMode.BestMatchDirect && deferConflicts;
        Assert.Equal(unresolved ? 11 : 5, result.AssignedIndexByCadId.Count);
        Assert.Equal(20, result.AssignedIndexByCadId[1]);
        Assert.Equal(23, result.AssignedIndexByCadId[2]);
        Assert.Equal(24, result.AssignedIndexByCadId[3]);
        Assert.Equal(21, result.AssignedIndexByCadId[4]);
        Assert.Equal(22, result.AssignedIndexByCadId[5]);
        foreach (var id in Enumerable.Range(6, 6))
        {
            if (unresolved)
            {
                Assert.Equal(20, result.AssignedIndexByCadId[id]);
            }
            else
            {
                Assert.False(result.AssignedIndexByCadId.ContainsKey(id));
            }
        }
        Assert.All(Enumerable.Range(12, 7), id => Assert.False(result.AssignedIndexByCadId.ContainsKey(id)));
        Assert.Equal((3, unresolved ? 8 : 2, unresolved ? 0 : 6, 7, 1, 1, 1),
            (result.OverrideAssignedCount, result.AutoAssignedCount, result.AutoConflictCount,
             result.AutoUnmatchedCount, result.DuplicateOverrides, result.InvalidOverrides, result.OverrideMismatchCount));
        Assert.Equal(18, result.CadIcIndexByCadId.Count);
        Assert.All(pads, pad => Assert.Equal(0, result.CadIcIndexByCadId[pad.Id]));
        var row = useGrid ? "0" : "?";
        Assert.Equal(Enumerable.Range(12, 5).Select(id => $"IC1/R{row}: CAD {id}"), result.UnmatchedSamples);
        Assert.Equal(Enumerable.Range(6, unresolved ? 0 : 5).Select(id => $"IC1/R{row}: CAD {id} -> diff 20"), result.ConflictSamples);
        Assert.Equal(mode == CadOutputFwDiffAutoMode.BestMatchDirect && !deferConflicts ? 6 : 0, result.Conflicts.Count);
        Assert.Empty(result.SequenceAdjustedCadIds);
        Assert.Equal((0, 0, 0, 0, 0),
            (result.SequenceAdjustedCount, result.AnchorAppliedCount, result.AnchorIgnoredCount,
             result.RowSequenceAppliedCount, result.RowSequenceFallbackCount));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Assign_WithNoPadsReturnsAnEmptyResult(bool useGrid, bool deferConflicts)
    {
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 2, cols: 4);

        var result = CadOutputFwDiffIndexAssignmentService.Assign(
            [], useGrid ? grid : null, new GridSettings { XChannels = 4, YChannels = 2, CascadeNum = 2 },
            CadOutputFwDiffAutoMode.StrictUnique, new Dictionary<int, int?>(),
            new Dictionary<int, int> { [1] = 10 }, deferConflictResolution: deferConflicts);

        Assert.Empty(result.AssignedIndexByCadId);
        Assert.Empty(result.CadIcIndexByCadId);
        Assert.Empty(result.ConflictSamples);
        Assert.Empty(result.UnmatchedSamples);
        Assert.Empty(result.Conflicts);
        Assert.Equal((0, 0, 0, 0, 0, 0, 0),
            (result.OverrideAssignedCount, result.AutoAssignedCount, result.AutoConflictCount,
             result.AutoUnmatchedCount, result.DuplicateOverrides, result.InvalidOverrides, result.OverrideMismatchCount));
    }
    [Fact]
    public void Assign_ReservesOverridesBeforeSeedsAndScopesUniquenessToEachIc()
    {
        using var culture = TestCulture.UseEnUs();
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 2, cols: 4);
        var pads = grid.Pads.Select(pad => TestGeometryFactory.CreateCadPad(
            pad.RegularPadId + 1, "Test", pad.Bounds.MinX, pad.Bounds.MinY, pad.Bounds.MaxX, pad.Bounds.MaxY)).ToList();
        var seeds = pads.ToDictionary(pad => pad.Id, _ => (int?)10);
        var overrides = new Dictionary<int, int> { [5] = 10, [7] = 10 };

        var result = CadOutputFwDiffIndexAssignmentService.Assign(
            pads, grid, new GridSettings { XChannels = 4, YChannels = 2, CascadeNum = 2 },
            CadOutputFwDiffAutoMode.StrictUnique, seeds, overrides);

        Assert.Equal(2, result.AssignedIndexByCadId.Count);
        Assert.Equal(10, result.AssignedIndexByCadId[5]);
        Assert.Equal(10, result.AssignedIndexByCadId[7]);
        Assert.Equal(8, result.CadIcIndexByCadId.Count);
        foreach (var pad in pads)
        {
            Assert.Equal((pad.Id - 1) % 4 / 2, result.CadIcIndexByCadId[pad.Id]);
        }
        Assert.Equal((2, 0, 6, 0, 0, 0, 0),
            (result.OverrideAssignedCount, result.AutoAssignedCount, result.AutoConflictCount,
             result.AutoUnmatchedCount, result.DuplicateOverrides, result.InvalidOverrides, result.OverrideMismatchCount));
        Assert.Collection(result.ConflictSamples,
            sample => Assert.Equal("IC1/R0: CAD 1 -> diff 10", sample),
            sample => Assert.Equal("IC1/R0: CAD 2 -> diff 10", sample),
            sample => Assert.Equal("IC1/R1: CAD 6 -> diff 10", sample),
            sample => Assert.Equal("IC2/R0: CAD 3 -> diff 10", sample),
            sample => Assert.Equal("IC2/R0: CAD 4 -> diff 10", sample));
        Assert.Empty(result.UnmatchedSamples);
        Assert.Empty(result.Conflicts);
    }
}
