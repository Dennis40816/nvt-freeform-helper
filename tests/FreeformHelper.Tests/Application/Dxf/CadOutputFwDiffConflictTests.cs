// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CadOutputFwDiffConflictTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Assign_RepeatedPadIdDoesNotThrowOrCreateAnExtraLoser(bool useGrid)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([4]);
        var first = TestGeometryFactory.CreateCadPad(1, "Copper", 0, 0, 0.25, 1);
        var second = TestGeometryFactory.CreateCadPad(2, "Copper", 0, 0, 0.75, 1);
        var result = CadOutputFwDiffIndexAssignmentService.Assign([first, first, second], useGrid ? grid : null,
            new GridSettings { XChannels = 1, YChannels = 1 }, CadOutputFwDiffAutoMode.BestMatchDirect,
            new Dictionary<int, int?> { [1] = 4, [2] = 4 });

        Assert.Equal(1, Assert.Single(result.AssignedIndexByCadId).Key);
        Assert.Equal(2, Assert.Single(result.ConflictCadPadIds));
        Assert.Equal(1, result.AutoAssignedCount);
        Assert.Equal(1, result.AutoConflictCount);
    }

    [Theory]
    [InlineData(CadOutputFwDiffAutoMode.BestMatchDirect, true)]
    [InlineData(CadOutputFwDiffAutoMode.BestMatchDirect, false)]
    public void Assign_LowerCoverageScannedFirst_LeavesOnlyHigherCoverageAssigned(CadOutputFwDiffAutoMode mode, bool useGrid)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([4]);
        CadPad[] pads =
        [
            TestGeometryFactory.CreateCadPad(1, "Copper", 0, 0, 0.25, 1),
            TestGeometryFactory.CreateCadPad(2, "Copper", 0, 0, 0.75, 1),
        ];
        var matches = PadMatcher.Match(new CadPadSet(pads), grid);
        var seeds = CadBestMatchSeedService.BuildSeedDetailsByCadId(pads, matches.CadToRegular,
            grid.Pads.ToDictionary(static pad => pad.RegularPadId), new Dictionary<int, int> { [1] = 0, [2] = 0 });
        Assert.Equal(0.25, seeds[1].RegularCoverage);
        Assert.Equal(0.75, seeds[2].RegularCoverage);

        foreach (var order in new[] { pads, pads.Reverse().ToArray() })
        {
            var result = CadOutputFwDiffIndexAssignmentService.Assign(
                order, useGrid ? grid : null, new GridSettings { XChannels = 1, YChannels = 1 },
                mode, seeds.ToDictionary(static pair => pair.Key, static pair => pair.Value.BestMatchFwDiffIndex),
                seedRegularCoverageByCadId: seeds.ToDictionary(static pair => pair.Key, static pair => pair.Value.RegularCoverage!.Value));

            var winner = Assert.Single(result.AssignedIndexByCadId);
            Assert.Equal(2, winner.Key);
            Assert.Equal(4, winner.Value);
            Assert.Equal(1, result.AutoAssignedCount);
            Assert.Equal(1, result.AutoConflictCount);
            Assert.Equal(1, Assert.Single(result.ConflictCadPadIds));
            Assert.Contains("CAD 1 -> diff 4", Assert.Single(result.ConflictSamples), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(CadOutputFwDiffAutoMode.BestMatchDirect, false)]
    [InlineData(CadOutputFwDiffAutoMode.BestMatchDirect, true)]
    public void Assign_ExactTieOrManualOverride_IsIndependentOfInputOrder(CadOutputFwDiffAutoMode mode, bool manual)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([4, 5]);
        CadPad[] pads =
        [
            TestGeometryFactory.CreateCadPad(20, "Copper", 0, 0, 0.5, 1),
            TestGeometryFactory.CreateCadPad(10, "Copper", 1, 0, 1.5, 1),
        ];
        var seeds = new Dictionary<int, int?> { [20] = 4, [10] = 4 };
        var coverage = new Dictionary<int, double> { [20] = manual ? 0.1 : 0.5, [10] = 0.5 };
        var overrides = manual ? new Dictionary<int, int> { [20] = 4 } : null;
        foreach (var order in new[] { pads, pads.Reverse().ToArray() })
        {
            var result = CadOutputFwDiffIndexAssignmentService.Assign(order, grid,
                new GridSettings { XChannels = 2, YChannels = 1 }, mode, seeds, overrides,
                seedRegularCoverageByCadId: coverage);
            Assert.Equal(manual ? 20 : 10, Assert.Single(result.AssignedIndexByCadId).Key);
            Assert.Equal(manual ? 10 : 20, Assert.Single(result.ConflictCadPadIds));
            Assert.Equal(manual ? 1 : 0, result.OverrideAssignedCount);
            Assert.Equal(manual ? 0 : 1, result.AutoAssignedCount);
        }
    }

    [Theory]
    [InlineData(CadOutputFwDiffAutoMode.BestMatchDirect)]
    public void Assign_SameDiffInDifferentIcs_IsNotAConflict(CadOutputFwDiffAutoMode mode)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([4, 4], col => col);
        var pads = grid.Pads.Select(pad => TestGeometryFactory.CreateCadPad(pad.RegularPadId + 1,
            "Copper", pad.Bounds.MinX, 0, pad.Bounds.MaxX, 1)).ToArray();
        var result = CadOutputFwDiffIndexAssignmentService.Assign(pads, grid,
            new GridSettings { XChannels = 2, YChannels = 1, CascadeNum = 2, PerIcXChannels = [1, 1] }, mode,
            new Dictionary<int, int?> { [1] = 4, [2] = 4 });

        Assert.Equal(2, result.AutoAssignedCount);
        Assert.Equal(0, result.AutoConflictCount);
        Assert.Empty(result.ConflictCadPadIds);
        Assert.Equal(0, result.CadIcIndexByCadId[1]);
        Assert.Equal(1, result.CadIcIndexByCadId[2]);
    }

    [Theory]
    [InlineData(CadOutputFwDiffAutoMode.BestMatchDirect)]
    public void Assign_ConflictListIncludesEveryLoser_ButSamplesStayLimited(CadOutputFwDiffAutoMode mode)
    {
        var pads = Enumerable.Range(1, 8).Reverse()
            .Select(id => TestGeometryFactory.CreateCadPad(id, "Copper", 0, 0, 1, 1)).ToArray();
        var result = CadOutputFwDiffIndexAssignmentService.Assign(pads, null, new GridSettings(), mode,
            pads.ToDictionary(static pad => pad.Id, static _ => (int?)4));

        Assert.Equal(1, Assert.Single(result.AssignedIndexByCadId).Key);
        Assert.Equal(7, result.AutoConflictCount);
        Assert.Equal(Enumerable.Range(2, 7), result.ConflictCadPadIds);
        Assert.Equal(5, result.ConflictSamples.Count);
    }
}
