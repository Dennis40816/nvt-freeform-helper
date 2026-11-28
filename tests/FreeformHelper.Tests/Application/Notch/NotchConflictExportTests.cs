// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Export;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchConflictExportTests
{
    [Theory]
    [InlineData(NotchComputationMode.CadAllocation, NotchAlgorithmVersion.V21)]
    [InlineData(NotchComputationMode.CadAllocation, NotchAlgorithmVersion.V22)]
    [InlineData(NotchComputationMode.LegacyRegularAnchor, NotchAlgorithmVersion.V21)]
    [InlineData(NotchComputationMode.LegacyRegularAnchor, NotchAlgorithmVersion.V22)]
    public void LoserIsExcludedOnlyFromItsLosingIcIncludingOtherAnchorDiffs(
        NotchComputationMode mode, NotchAlgorithmVersion version)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([4, 5, 6], col => col < 2 ? 0 : 1);
        CadPad[] pads =
        [
            TestGeometryFactory.CreateCadPad(1, "Copper", 0, 0, 0.25, 1),
            TestGeometryFactory.CreateCadPad(2, "Copper", 0.5, 0, 3, 1),
        ];
        var cad = new CadPadSet(pads);
        PadMatcher.Match(cad, grid);
        foreach (var pad in grid.Pads)
        {
            pad.Freeform = FreeformType.XWay;
        }
        var settings = Settings(mode, version, 3);
        settings.Grid.CascadeNum = 2;
        settings.Grid.PerIcXChannels = [2, 1];
        var assignment = CadOutputFwDiffIndexAssignmentService.Assign(pads, grid, settings.Grid,
            CadOutputFwDiffAutoMode.BestMatchDirect, new Dictionary<int, int?> { [1] = 4, [2] = 4 },
            new Dictionary<int, int> { [1] = 4 });
        Assert.Equal(2, Assert.Single(assignment.ConflictCadPadIds));

        var generator = new NotchTableGenerator();
        var originalMap = new Dictionary<int, int> { [1] = 4, [2] = 4 };
        var baseline = generator.Generate(cad, grid, settings,
            cadOutputFwDiffIndexByCadId: originalMap);
        var actual = generator.Generate(cad, grid, settings, cadOutputFwDiffIndexByCadId: assignment.AssignedIndexByCadId);
        actual = NotchCadOutputFwDiffProjectionService.Project(grid, actual, assignment.AssignedIndexByCadId).Table;
        baseline = NotchCadOutputFwDiffProjectionService.Project(grid, baseline, originalMap).Table;

        Assert.DoesNotContain(actual.Rows, row => row.CadPadId == 2 && row.IcIndex == 0);
        var otherIc = Assert.Single(actual.Rows, row => row.IcIndex == 1);
        var oldOtherIc = Assert.Single(baseline.Rows, row => row.IcIndex == 1);
        Assert.Equal(oldOtherIc.CadPadId, otherIc.CadPadId);
        Assert.Equal(oldOtherIc.Values, otherIc.Values);
        Assert.Equal(4, otherIc.DiffIndex);

        var projectedLegacy = NotchCadOutputFwDiffProjectionService.Project(grid, baseline, assignment.AssignedIndexByCadId).Table;
        Assert.DoesNotContain(projectedLegacy.Rows, row => row.CadPadId == 2 && row.IcIndex == 0);
    }

    [Theory]
    [InlineData(NotchComputationMode.CadAllocation, NotchAlgorithmVersion.V21)]
    [InlineData(NotchComputationMode.CadAllocation, NotchAlgorithmVersion.V22)]
    [InlineData(NotchComputationMode.LegacyRegularAnchor, NotchAlgorithmVersion.V21)]
    [InlineData(NotchComputationMode.LegacyRegularAnchor, NotchAlgorithmVersion.V22)]
    public void WinnerWithoutEligibleRowLeavesLostDiffEmpty(NotchComputationMode mode, NotchAlgorithmVersion version)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([4, 5]);
        CadPad[] pads =
        [
            TestGeometryFactory.CreateCadPad(1, "Copper", 1, 0, 1.25, 1),
            TestGeometryFactory.CreateCadPad(2, "Copper", 0, 0, 0.75, 1),
        ];
        var cad = new CadPadSet(pads);
        PadMatcher.Match(cad, grid);
        grid.Pads[0].Freeform = FreeformType.XWay;
        var settings = Settings(mode, version, 2);
        var assignment = CadOutputFwDiffIndexAssignmentService.Assign(pads, grid, settings.Grid,
            CadOutputFwDiffAutoMode.BestMatchDirect, new Dictionary<int, int?> { [1] = 5, [2] = 4 },
            new Dictionary<int, int> { [1] = 4 });
        var generator = new NotchTableGenerator();
        var baseline = generator.Generate(cad, grid, settings,
            cadOutputFwDiffIndexByCadId: new Dictionary<int, int>(assignment.AssignedIndexByCadId));
        Assert.NotEmpty(baseline.Rows);
        Assert.Empty(generator.Generate(cad, grid, settings, cadOutputFwDiffIndexByCadId: assignment.AssignedIndexByCadId).Rows);
    }

    // CAD 2 loses its diff in IC 0 only. In IC 1 it still drives diff 1, so that target keeps its original 100%.
    [Fact]
    public void LoserKeepsItsElectrodeBaselineInTheOtherIc()
    {
        var grid = TestGeometryFactory.CreateRegularGrid(1, 4, 10, 10,
            diffIndexSelector: static (_, col) => col % 2, icIndexSelector: static (_, col) => col / 2);
        CadPad[] pads =
        [
            TestGeometryFactory.CreateCadPad(1, "Copper", 0, 0, 5, 10),
            TestGeometryFactory.CreateCadPad(2, "Copper", 9, 0, 30, 10),
            TestGeometryFactory.CreateCadPad(3, "Copper", 30, 0, 35, 10),
        ];
        var cad = new CadPadSet(pads);
        PadMatcher.Match(cad, grid);
        grid.Pads[3].Freeform = FreeformType.XWay;
        var settings = Settings(NotchComputationMode.CadAllocation, NotchAlgorithmVersion.V22, 4);
        settings.Grid.CascadeNum = 2;
        settings.Grid.PerIcXChannels = [2, 2];
        settings.Notch.CompensationModel = NotchCompensationModel.CurrentGain;
        settings.Notch.EnableToRegular = true;
        settings.Notch.EnableTargetCoverageGuard = true;
        settings.Notch.TargetCoverageCapPercent = 130;
        var assignment = CadOutputFwDiffIndexAssignmentService.Assign(pads, grid, settings.Grid,
            CadOutputFwDiffAutoMode.BestMatchDirect, new Dictionary<int, int?> { [1] = 0, [2] = 1, [3] = 1 },
            new Dictionary<int, int> { [1] = 1, [3] = 0 });
        Assert.Equal(2, Assert.Single(assignment.ConflictCadPadIds));

        var table = new NotchTableGenerator().Generate(cad, grid, settings,
            cadOutputFwDiffIndexByCadId: assignment.AssignedIndexByCadId);

        var row = Assert.Single(table.Rows);
        Assert.Equal(3, row.CadPadId);
        Assert.Equal(1, row.Values[2]);
        Assert.Equal(30, row.Values[3]);
    }

    [Fact]
    public void MissingMapEntryWithoutConflictRetainsFallbackAndCText()
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([0]);
        var cad = new CadPadSet([TestGeometryFactory.CreateCadPad(2, "Copper", 0, 0, 0.75, 1)]);
        PadMatcher.Match(cad, grid);
        grid.Pads[0].Freeform = FreeformType.XWay;
        var settings = Settings(NotchComputationMode.CadAllocation, NotchAlgorithmVersion.V22, 1);
        var generator = new NotchTableGenerator();
        var baseline = generator.Generate(cad, grid, settings);
        var actual = generator.Generate(cad, grid, settings, cadOutputFwDiffIndexByCadId: new CadOutputFwDiffIndexMap(new Dictionary<int, int>(), []));
        Assert.Equal(2, Assert.Single(actual.Rows).CadPadId);
        Assert.Equal(NotchTableExporter.ExportAsCInitializer(baseline, cad, grid, settings),
            NotchTableExporter.ExportAsCInitializer(actual, cad, grid, settings));
    }

    [Fact]
    public void GenerationCacheFingerprintIncludesConflictIcAndDiffAndSnapshotIsImmutable()
    {
        var entries = new Dictionary<int, int> { [1] = 4 };
        var conflicts = new List<CadOutputFwDiffConflict> { new(2, 0, 4) };
        var map = new CadOutputFwDiffIndexMap(entries, conflicts);
        var originalHash = NotchExportFingerprints.ComputeCadOutputFwDiffHash(map);
        entries[1] = 5;
        conflicts.Clear();
        Assert.Equal(4, map[1]);
        Assert.Single(map.Conflicts);
        Assert.NotEqual(NotchExportFingerprints.ComputeCadOutputFwDiffHash(new Dictionary<int, int> { [1] = 4 }), originalHash);
        foreach (var other in new[] { new CadOutputFwDiffConflict(2, 1, 4), new CadOutputFwDiffConflict(2, 0, 5) })
        {
            Assert.NotEqual(originalHash, NotchExportFingerprints.ComputeCadOutputFwDiffHash(
                new CadOutputFwDiffIndexMap(map, [other])));
        }
    }

    private static ProjectSettings Settings(NotchComputationMode mode, NotchAlgorithmVersion version, int columns) => new()
    {
        Grid = new GridSettings { XChannels = columns, YChannels = 1 },
        Notch = new NotchSettings { ComputationMode = mode, EnabledVersions = [version], EnableToFull = false },
    };
}
