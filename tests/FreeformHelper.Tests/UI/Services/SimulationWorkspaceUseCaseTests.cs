using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationWorkspaceUseCaseTests
{
    private const int NullDiffValue = 65535;
    private static readonly int[] _simulationDiffIndices = { 10, 11 };

    [Fact]
    public void BuildScenarioSnapshot_WhenSourcesVary_UsesSingleResultAndAuditModel()
    {
        var session = BuildSession();
        var useCase = SimulationWorkspaceTestData.CreateUseCase();
        var csvPath = SimulationWorkspaceTestData.WriteSingleFrameCsv();
        var csvDataset = useCase.ImportCsvSources(new[] { csvPath }, session.FwDiffGrid);
        var copperRequest = new CopperPillarSimulationRequest(
            CenterX: 0.5d,
            CenterY: 0.5d,
            Diameter: 0.5d,
            PeakValue: 400d);
        var scenarios = new[]
        {
            SimulationWorkspaceUseCase.BuildManualScenario(
                session,
                NotchAlgorithmVersion.V22,
                globalValue: 100d,
                new Dictionary<int, double>()),
            SimulationWorkspaceUseCase.BuildCsvScenario(
                csvDataset,
                NotchAlgorithmVersion.V22,
                NotchApplySimulationAggregationMode.SingleFrame,
                selectedFrameIndex: 0),
            SimulationWorkspaceUseCase.BuildCopperScenario(
                session,
                NotchAlgorithmVersion.V22,
                copperRequest),
            SimulationWorkspaceUseCase.BuildCopperScenario(
                session,
                NotchAlgorithmVersion.V22,
                copperRequest,
                SimulationScenarioKind.CopperPathSweep),
        };

        var snapshots = scenarios
            .Select(scenario => SimulationWorkspaceUseCase.BuildScenarioSnapshot(session, scenario))
            .ToArray();

        Assert.Equal(
            new[]
            {
                SimulationScenarioKind.Manual,
                SimulationScenarioKind.Csv,
                SimulationScenarioKind.Copper,
                SimulationScenarioKind.CopperPathSweep,
            },
            snapshots.Select(static snapshot => snapshot.Scenario.Kind));
        foreach (var snapshot in snapshots)
        {
            Assert.True(snapshot.SimulationResult.IsSupported);
            Assert.True(snapshot.SafetyAudit.HasCells);
            Assert.Equal(snapshot.SimulationResult.Cells.Count, snapshot.SafetyAudit.CellCount);
            Assert.Same(snapshot.ReviewSnapshot.SimulationResult, snapshot.SimulationResult);
            Assert.Same(snapshot.ReviewSnapshot.Dataset, snapshot.Dataset);
        }
    }

    [Fact]
    public void SingleFramePlaybackDoesNotRescanImportedFrames()
    {
        var session = BuildSession();
        var imported = SimulationWorkspaceTestData.CreateUseCase().ImportCsvSources(
            [SimulationWorkspaceTestData.WriteIncompatibleFrameCsv(), SimulationWorkspaceTestData.WriteTwoFrameCsv()],
            session.FwDiffGrid);
        var frames = new TrackedFrames(imported.Frames);
        var dataset = new NotchApplySimulationImportedDataset(imported.Files, frames, imported.Diagnostics);
        var scenario = SimulationWorkspaceUseCase.BuildCsvScenario(
            dataset, NotchAlgorithmVersion.V22, NotchApplySimulationAggregationMode.SingleFrame, selectedFrameIndex: 1);

        var first = SimulationWorkspaceUseCase.BuildScenarioSnapshot(session, scenario);
        Assert.Equal(2, first.Dataset.CompatibleFrameCount);
        Assert.Equal(100d, first.SimulationResult.Cells[0].BeforeValue);
        var scans = frames.Scans;

        var next = SimulationWorkspaceUseCase.BuildScenarioSnapshot(session, scenario with { SelectedFrameIndex = 2 });
        Assert.Equal(2, next.Dataset.CompatibleFrameCount);
        Assert.Equal(200d, next.SimulationResult.Cells[0].BeforeValue);
        Assert.Equal(scans, frames.Scans);
    }

    [Fact]
    public void ReplayCopperPath_ProjectsEachStepThroughScenarioSnapshotAudit()
    {
        var session = BuildSession();

        var result = SimulationWorkspaceUseCase.ReplayCopperPath(
            session,
            NotchAlgorithmVersion.V22,
            new CopperPillarPathReplayRequest(
                new Point2(0.5d, 0.5d),
                new Point2(1.5d, 0.5d),
                StepCount: 2,
                Diameter: 0.5d,
                PeakValue: 1000d));

        Assert.Equal(2, result.Steps.Count);
        Assert.True(result.HasEmsViolations);
        Assert.All(result.Steps, step => Assert.NotEqual("unsupported", step.StatusText));
        Assert.Equal(result.Steps.Sum(static step => step.EmsViolationCount), result.TotalEmsViolationCount);
    }

    [Fact]
    public void BuildScenarioSnapshot_UsesCurrentV21FirmwareProjection()
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid(_simulationDiffIndices);
        var table = new NotchTable(new[]
        {
            new NotchTableRow(
                NotchAlgorithmVersion.V21,
                icIndex: 0,
                diffIndex: 10,
                regularPadIndex: 0,
                cadPadId: 313,
                values: [10, 100, 50, 11, 1, 128, NullDiffValue, 0, 0],
                comment: "current source row"),
        });
        var session = new SimulationWorkspaceSession(
            grid,
            table,
            NullDiffValue,
            SourceRevision: 1,
            ActiveRegularPadIds: grid.Pads.Select(static pad => pad.RegularPadId).ToHashSet(),
            ComputationMode: NotchComputationMode.CadAllocation);
        var scenario = SimulationWorkspaceUseCase.BuildManualScenario(
            session,
            NotchAlgorithmVersion.V21,
            globalValue: 100d,
            new Dictionary<int, double>());

        var snapshot = SimulationWorkspaceUseCase.BuildScenarioSnapshot(session, scenario);

        Assert.Equal("V2.1 projected apply (v2.2 canonical)", snapshot.SimulationResult.ContractText);
        Assert.NotEmpty(snapshot.SimulationResult.Actions);
        Assert.True(snapshot.SafetyAudit.GlobalFlowAudit.HasActionFlowModel);
        Assert.Collection(
            snapshot.SimulationResult.Cells,
            cell => Assert.Equal((10, 0d), (cell.DiffIndex, cell.AfterValue)),
            cell => Assert.Equal((11, 200d), (cell.DiffIndex, cell.AfterValue)));
    }

    private static SimulationWorkspaceSession BuildSession() =>
        SimulationWorkspaceTestData.CreateSampleSession();

    private sealed class TrackedFrames(IReadOnlyList<NotchApplySimulationImportedFrame> frames)
        : IReadOnlyList<NotchApplySimulationImportedFrame>
    {
        public int Scans { get; private set; }
        public int Count => frames.Count;
        public NotchApplySimulationImportedFrame this[int index] => frames[index];

        public IEnumerator<NotchApplySimulationImportedFrame> GetEnumerator()
        {
            Scans++;
            return frames.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
