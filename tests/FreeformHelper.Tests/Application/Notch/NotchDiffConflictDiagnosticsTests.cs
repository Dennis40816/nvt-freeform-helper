// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Export;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Presentation;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchDiffConflictDiagnosticsTests
{
    [Theory]
    [InlineData(NotchAlgorithmVersion.V21)]
    [InlineData(NotchAlgorithmVersion.V22)]
    public void Generate_ManualWinnerCannotBeReplacedByConflictLoserFallback(NotchAlgorithmVersion version)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([4]);
        CadPad[] pads =
        [
            TestGeometryFactory.CreateCadPad(1, "Copper", 0, 0, 0.25, 1),
            TestGeometryFactory.CreateCadPad(2, "Copper", 0, 0, 0.75, 1),
        ];
        var cad = new CadPadSet(pads);
        PadMatcher.Match(cad, grid);
        grid.Pads[0].Freeform = FreeformType.XWay;
        var settings = CreateSettings();
        settings.Notch.EnabledVersions = [version];
        var assignment = CadOutputFwDiffIndexAssignmentService.Assign(pads, grid, settings.Grid,
            CadOutputFwDiffAutoMode.BestMatchDirect, new Dictionary<int, int?> { [1] = 4, [2] = 4 },
            new Dictionary<int, int> { [1] = 4 },
            seedRegularCoverageByCadId: new Dictionary<int, double> { [1] = 0.25, [2] = 0.75 });

        var (batch, table) = new NotchTableGenerator().GenerateCadAllocationResolvedBatch(cad, grid, settings,
            cadOutputFwDiffIndexByCadId: assignment.AssignedIndexByCadId);

        Assert.Equal(1, Assert.Single(table.Rows).CadPadId);
        Assert.Empty(table.Diagnostics);
        Assert.Equal(1, Assert.Single(NotchTableGenerator.ProjectCadAllocationResolvedBatch(batch, settings).Rows).CadPadId);
        Assert.Equal(1, Assert.Single(new NotchTableGenerator().Generate(cad, grid, settings,
            cadOutputFwDiffIndexByCadId: assignment.AssignedIndexByCadId).Rows).CadPadId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Generate_DuplicateSources_ReportWinnerAndEveryDroppedCadWithoutChangingSelection(int mapKind)
    {
        using var culture = TestCulture.UseEnUs();
        var grid = TestGeometryFactory.CreateLinearRegularGrid([1, 0]);
        CadPad[] pads =
        [
            TestGeometryFactory.CreateCadPad(1, "Copper", 0, 0, 0.25, 1),
            TestGeometryFactory.CreateCadPad(2, "Copper", 0, 0, 0.75, 1),
            TestGeometryFactory.CreateCadPad(3, "Copper", 0, 0, 0.1, 1),
        ];
        PadMatcher.Match(new CadPadSet(pads), grid);
        grid.Pads[0].Freeform = FreeformType.XWay;
        var settings = CreateSettings();
        var map = mapKind switch
        {
            1 => new Dictionary<int, int> { [1] = 0, [2] = 0, [3] = 0 },
            2 => new Dictionary<int, int> { [2] = 1 },
            _ => null,
        };
        string? firstC = null;
        foreach (var order in new[] { pads, pads.Reverse().ToArray() })
        {
            var cad = new CadPadSet(order);
            var generator = new NotchTableGenerator();
            var (batch, table) = generator.GenerateCadAllocationResolvedBatch(cad, grid, settings,
                cadOutputFwDiffIndexByCadId: map);
            var row = Assert.Single(table.Rows);
            Assert.Equal(2, row.CadPadId);
            Assert.Equal(mapKind == 1 ? 0 : 1, row.DiffIndex);
            Assert.Equal($"V22 duplicate source IC1/diff{row.DiffIndex}: selected CAD 2; dropped CAD 1, 3.",
                Assert.Single(table.Diagnostics));
            Assert.Equal(table.Diagnostics, NotchTableGenerator.ProjectCadAllocationResolvedBatch(batch, settings).Diagnostics);

            var projected = NotchCadOutputFwDiffProjectionService.Project(grid, table,
                new Dictionary<int, int> { [2] = 12 });
            Assert.Equal(table.Diagnostics, projected.Table.Diagnostics);
            var selected = new NotchExportSelectionViewModel(projected.Table).BuildSelectedTable();
            Assert.Equal(table.Diagnostics, selected.Diagnostics);
            Assert.Contains("diagnostics=1",
                NotchExportText.BuildStage2RowSummary("Firmware C", table, new(0, 0, string.Empty), 5), StringComparison.Ordinal);
            var exported = NotchTableExporter.ExportAsCInitializer(table, cad, grid, settings);
            firstC ??= exported;
            Assert.Equal(firstC, exported);
        }
    }

    [Theory]
    [InlineData(CadOutputFwDiffAutoMode.BestMatchDirect)]
    [InlineData(CadOutputFwDiffAutoMode.StrictUnique)]
    public void Assign_NoDuplicate_PreservesSeedsAndGeneratedC(CadOutputFwDiffAutoMode mode)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([0, 1]);
        var pads = grid.Pads.Select(pad => TestGeometryFactory.CreateCadPad(pad.RegularPadId + 1,
            "Copper", pad.Bounds.MinX, 0, pad.Bounds.MinX + 0.75, 1)).ToArray();
        var cad = new CadPadSet(pads);
        var matches = PadMatcher.Match(cad, grid);
        foreach (var regular in grid.Pads)
        {
            regular.Freeform = FreeformType.XWay;
        }

        var settings = CreateSettings();
        settings.Grid.XChannels = 2;
        var seeds = CadBestMatchSeedService.BuildSeedDetailsByCadId(pads, matches.CadToRegular,
            grid.Pads.ToDictionary(static pad => pad.RegularPadId), pads.ToDictionary(static pad => pad.Id, static _ => 0));
        var expected = seeds.ToDictionary(static pair => pair.Key, static pair => pair.Value.BestMatchFwDiffIndex!.Value);
        var result = CadOutputFwDiffIndexAssignmentService.Assign(pads, grid, settings.Grid, mode,
            seeds.ToDictionary(static pair => pair.Key, static pair => pair.Value.BestMatchFwDiffIndex),
            seedRegularCoverageByCadId: seeds.ToDictionary(static pair => pair.Key, static pair => pair.Value.RegularCoverage!.Value));
        Assert.Equal(expected, result.AssignedIndexByCadId);
        Assert.Equal(0, result.AutoConflictCount);
        Assert.Empty(result.ConflictCadPadIds);

        var generator = new NotchTableGenerator();
        var original = generator.Generate(cad, grid, settings);
        var assigned = generator.Generate(cad, grid, settings, cadOutputFwDiffIndexByCadId: result.AssignedIndexByCadId);
        Assert.Empty(assigned.Diagnostics);
        Assert.Equal(NotchTableExporter.ExportAsCInitializer(original, cad, grid, settings),
            NotchTableExporter.ExportAsCInitializer(assigned, cad, grid, settings));
    }

    private static ProjectSettings CreateSettings() => new()
    {
        Grid = new GridSettings { XChannels = 1, YChannels = 1 },
        Notch = new NotchSettings
        {
            ComputationMode = NotchComputationMode.CadAllocation,
            EnableToFull = false,
            EnabledVersions = [NotchAlgorithmVersion.V22],
        },
    };
}
