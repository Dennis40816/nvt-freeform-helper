// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationCalculationCharacterizationTests
{
    private static readonly double[] _firstManualRow = [8d, -4.5d];
    private static readonly double[] _secondManualRow = [8d, 8d];
    private static readonly (int, int, int)[] _importedFrameOrder = [(0, 0, 0), (1, 0, 1), (2, 1, 0)];
    private static readonly (double, double)[] _replayCenters = [(-2d, 4d), (1d, 1d), (4d, -2d)];
    private static readonly int[] _replayStepIndices = [0, 1, 2];

    [Fact]
    public void BuildManualDataset_PreservesOverrideValuesAndRegularRowOrder()
    {
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 2, cols: 2);
        var overriddenPadId = grid.GetPad(0, 1).RegularPadId;

        var dataset = SimulationDatasetBuilder.BuildManualDataset(
            grid, 8d, new Dictionary<int, double> { [overriddenPadId] = -4.5d, [999] = 20d });

        var frame = Assert.Single(dataset.Frames);
        Assert.Equal(_firstManualRow, frame.Frame.Rows[0]);
        Assert.Equal(_secondManualRow, frame.Frame.Rows[1]);
        var overriddenCell = Assert.Single(frame.Projection.Cells, cell => cell.RegularPadId == overriddenPadId);
        Assert.Equal((0, 1, -4.5d), (overriddenCell.RegularRow, overriddenCell.RegularCol, overriddenCell.Value));
        Assert.Equal("Manual baseline · Frame 0 · manual", frame.DisplayText);
        Assert.Equal("1/1 compatible", Assert.Single(dataset.Files).SummaryText);
        Assert.Empty(dataset.Diagnostics);
    }

    [Fact]
    public void BuildManualDataset_WrapsItsFrameWithTheManualSourceFields()
    {
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 2, cols: 3);

        var dataset = SimulationDatasetBuilder.BuildManualDataset(grid, 1d, new Dictionary<int, double>());

        Assert.Equal(
            "file manual://baseline|Manual baseline|1|1|3x2|3x2|; frame 0,0,0,Manual baseline; "
            + "data 0,0,,manual,,0,,0,1; rows 1,1,1/1,1,1; diagnostics ",
            Describe(dataset));
    }

    [Theory]
    [InlineData(0.5d, true, "file copper://pillar|Copper pillar|1|1|2x2|2x2|; frame 0,0,0,Copper pillar; "
        + "data 0,0,,copper,,0,,0,1; rows 0,100/0,0; diagnostics ")]
    // A compatible projection can carry a diagnostic. The dataset does not repeat it.
    [InlineData(0.5d, false, "file copper://pillar|Copper pillar|1|1|2x2|2x2|; frame 0,0,0,Copper pillar; "
        + "data 0,0,,copper,,0,,0,1; rows 0,0/0,0; diagnostics ")]
    [InlineData(0d, true, "file copper://pillar|Copper pillar|1|0|2x2|2x2|Copper diameter must be greater than 0.; "
        + "frame 0,0,0,Copper pillar; data 0,0,,copper,,0,,0,1; rows 0,0/0,0; "
        + "diagnostics Copper diameter must be greater than 0.")]
    public void BuildCopperDataset_WrapsItsFrameWithTheCopperSourceFields(double diameter, bool mapped, string expected)
    {
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 2, cols: 2, diffIndexSelector: (row, col) => (row * 2) + col);
        var target = grid.GetPad(0, 1).Bounds;
        var cadPad = TestGeometryFactory.CreateCadPad(1, "AA", target.MinX, target.MinY, target.MaxX, target.MaxY);

        var dataset = SimulationDatasetBuilder.BuildCopperDataset(
            grid,
            [cadPad],
            new Dictionary<int, int> { [1] = 1 },
            mapped ? new Dictionary<int, int> { [1] = 0 } : new Dictionary<int, int>(),
            new CopperPillarSimulationRequest(
                (target.MinX + target.MaxX) / 2d, (target.MinY + target.MaxY) / 2d, diameter, 100d));

        Assert.Equal(expected, Describe(dataset));
    }

    private static string Describe(NotchApplySimulationImportedDataset dataset)
    {
        var file = Assert.Single(dataset.Files);
        var frame = Assert.Single(dataset.Frames);
        var data = frame.Frame;
        return FormattableString.Invariant(
                   $"file {file.SourcePath}|{file.FileName}|{file.FrameCount}|{file.CompatibleFrameCount}|")
               + $"{file.DeclaredCols}x{file.DeclaredRows}|{file.FirstFrameCols}x{file.FirstFrameRows}|"
               + $"{string.Join(',', file.Diagnostics)}; "
               + $"frame {frame.GlobalIndex},{frame.SourceIndex},{frame.SourceFrameIndex},{frame.SourceFileName}; "
               + $"data {data.SequenceIndex},{data.FrameIndex},{data.BreakpointIndex},{data.TimestampText},{data.Timestamp},"
               + $"{data.HeaderLineNumber},{data.MarkerLineNumber},{data.DataStartLineNumber},{data.DataEndLineNumber}; "
               + $"rows {string.Join('/', data.Rows.Select(static row => FormattableString.Invariant($"{string.Join(',', row)}")))}; "
               + $"diagnostics {string.Join(',', dataset.Diagnostics)}";
    }

    [Fact]
    public void ImportSources_PreservesSourceOrderTopRowProjectionAndFrameSummaries()
    {
        using var culture = TestCulture.UseEnUs();
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 2, cols: 2);
        var firstPath = TestFiles.WriteTempCsv(
            """
            LogVer:"1.0",Xch:"2",Ych:"2",
            timestamp(mm:ss:nnn):"09:14:165",Frame index:"7",DiffData:
            1,2
            3,4
            timestamp(mm:ss:nnn):"",DiffData:
            5,6
            """);
        var secondPath = TestFiles.WriteTempCsv(
            """
            timestamp(mm:ss:nnn):"",DiffData:
            7,8
            9,10
            """);

        var dataset = new NotchApplySimulationReviewUseCase().ImportSources([firstPath, secondPath], grid);

        Assert.Equal(2, dataset.CompatibleFrameCount);
        Assert.Equal(_importedFrameOrder,
            dataset.Frames.Select(static frame => (frame.GlobalIndex, frame.SourceIndex, frame.SourceFrameIndex)));
        Assert.Equal("1/2 compatible", dataset.Files[0].SummaryText);
        Assert.Equal("Xch/Ych 2 x 2 · frame 2 x 2", dataset.Files[0].ShapeText);
        Assert.Equal("Xch/Ych not declared · frame 2 x 2", dataset.Files[1].ShapeText);
        Assert.Equal($"{Path.GetFileName(firstPath)} · Frame 7 · 09:14:165", dataset.Frames[0].DisplayText);
        Assert.Equal($"{Path.GetFileName(firstPath)} · Frame 2", dataset.Frames[1].DisplayText);
        Assert.Equal($"{Path.GetFileName(secondPath)} · Frame 1", dataset.Frames[2].DisplayText);
        var topLeft = Assert.Single(dataset.Frames[0].Projection.Cells,
            static cell => cell.RegularRow == 1 && cell.RegularCol == 0);
        Assert.Equal(1d, topLeft.Value);
        Assert.Contains($"{Path.GetFileName(firstPath)} frame 2: Frame dimensions 1x2 do not match grid 2x2.",
            dataset.Diagnostics);
        Assert.Same(NotchApplySimulationImportedDataset.Empty,
            new NotchApplySimulationReviewUseCase().ImportSources([], grid));
        Assert.Equal("Xch/Ych not declared · frame shape unknown",
            new NotchApplySimulationImportedFile("empty.csv", "empty.csv", 0, 0, null, null, null, null, []).ShapeText);
    }

    [Fact]
    public void ReplayCopperPath_IncludesBothEndpointsAndInterpolatesTheInteriorStep()
    {
        var grid = TestGeometryFactory.CreateRegularGrid(rows: 1, cols: 1);
        var session = new SimulationWorkspaceSession(
            grid, new NotchTable([]), 65535, 1, new HashSet<int> { 0 });

        var replay = SimulationWorkspaceUseCase.ReplayCopperPath(
            session, NotchAlgorithmVersion.V22,
            new CopperPillarPathReplayRequest(new Point2(-2d, 4d), new Point2(4d, -2d), 3, 0.5d, 100d));

        Assert.Equal(_replayCenters,
            replay.Steps.Select(static step => (step.CenterX, step.CenterY)));
        Assert.Equal(_replayStepIndices, replay.Steps.Select(static step => step.StepIndex));
        Assert.All(replay.Steps, static step => Assert.Equal("unsupported", step.StatusText));
    }
}
