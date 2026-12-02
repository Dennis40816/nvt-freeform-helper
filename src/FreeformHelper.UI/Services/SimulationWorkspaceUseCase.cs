using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Services;

public enum SimulationScenarioKind
{
    Manual = 0,
    Csv = 1,
    Copper = 2,
    CopperPathSweep = 3,
}

public sealed record SimulationScenario(
    SimulationScenarioKind Kind,
    NotchApplySimulationImportedDataset Dataset,
    NotchAlgorithmVersion Version,
    NotchApplySimulationAggregationMode AggregationMode,
    int SelectedFrameIndex,
    string SourceLabel);

public sealed record SimulationScenarioSnapshot(
    SimulationScenario Scenario,
    NotchApplySimulationReviewSnapshot ReviewSnapshot,
    SimulationSafetyAuditResult SafetyAudit)
{
    public NotchApplySimulationImportedDataset Dataset => ReviewSnapshot.Dataset;
    public NotchTable FilteredTable => ReviewSnapshot.FilteredTable;
    public NotchApplySimulationResult SimulationResult => ReviewSnapshot.SimulationResult;
    public IReadOnlyList<string> Diagnostics => ReviewSnapshot.Diagnostics;
}

public sealed partial class SimulationWorkspaceUseCase
{
    private readonly NotchApplySimulationReviewUseCase _reviewUseCase;

    public SimulationWorkspaceUseCase(NotchApplySimulationReviewUseCase reviewUseCase)
    {
        _reviewUseCase = reviewUseCase ?? throw new ArgumentNullException(nameof(reviewUseCase));
    }

    public NotchApplySimulationImportedDataset ImportCsvSources(
        IReadOnlyList<string> sourcePaths,
        RegularGrid grid)
    {
        return _reviewUseCase.ImportSources(sourcePaths, grid);
    }

    public static SimulationScenario BuildManualScenario(
        SimulationWorkspaceSession session,
        NotchAlgorithmVersion version,
        double globalValue,
        IReadOnlyDictionary<int, double> manualOverrides)
    {
        ArgumentNullException.ThrowIfNull(session);

        return new SimulationScenario(
            SimulationScenarioKind.Manual,
            SimulationDatasetBuilder.BuildManualDataset(session.FwDiffGrid, globalValue, manualOverrides),
            version,
            NotchApplySimulationAggregationMode.SingleFrame,
            SelectedFrameIndex: 0,
            "Manual baseline");
    }

    public static SimulationScenario BuildCsvScenario(
        NotchApplySimulationImportedDataset dataset,
        NotchAlgorithmVersion version,
        NotchApplySimulationAggregationMode aggregationMode,
        int selectedFrameIndex)
    {
        ArgumentNullException.ThrowIfNull(dataset);

        return new SimulationScenario(
            SimulationScenarioKind.Csv,
            dataset,
            version,
            aggregationMode,
            selectedFrameIndex,
            "CSV frame");
    }

    public static SimulationScenario BuildCopperScenario(
        SimulationWorkspaceSession session,
        NotchAlgorithmVersion version,
        CopperPillarSimulationRequest request,
        SimulationScenarioKind kind = SimulationScenarioKind.Copper)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(request);

        if (kind is not SimulationScenarioKind.Copper and not SimulationScenarioKind.CopperPathSweep)
        {
            throw new ArgumentException("Copper scenarios must use Copper or CopperPathSweep kind.", nameof(kind));
        }

        return new SimulationScenario(
            kind,
            SimulationDatasetBuilder.BuildCopperDataset(session.FwDiffGrid, session.CadPads,
                session.CadOutputFwDiffIndices, session.CadIcIndices, request),
            version,
            NotchApplySimulationAggregationMode.SingleFrame,
            SelectedFrameIndex: 0,
            kind == SimulationScenarioKind.CopperPathSweep ? "Copper path sweep" : "Copper pillar");
    }

    public static SimulationScenarioSnapshot BuildScenarioSnapshot(
        SimulationWorkspaceSession session,
        SimulationScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(scenario);

        var reviewSnapshot = NotchApplySimulationReviewService.BuildSnapshot(
            scenario.Dataset,
            session.FwDiffGrid,
            session.ActiveRegularPadIds,
            session.Table,
            scenario.Version,
            session.NullDiffValue,
            scenario.AggregationMode,
            scenario.SelectedFrameIndex,
            session.ComputationMode);
        return new SimulationScenarioSnapshot(
            scenario,
            reviewSnapshot,
            SimulationSafetyAuditService.Analyze(
                reviewSnapshot.SimulationResult,
                targetCoveragePercentCap: session.TargetCoverageCapPercent));
    }

    public static CopperPillarPathReplayResult ReplayCopperPath(
        SimulationWorkspaceSession session,
        NotchAlgorithmVersion version,
        CopperPillarPathReplayRequest request)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(request);

        var stepCount = CopperPillarPathReplayProjection.GetStepCount(request.StepCount);
        var steps = new List<CopperPillarPathReplayStep>(stepCount);
        for (var index = 0; index < stepCount; index++)
        {
            var position = CopperPillarPathReplayProjection.Interpolate(request.Start, request.End, index, stepCount);
            var scenario = BuildCopperScenario(
                session,
                version,
                new CopperPillarSimulationRequest(
                    position.X,
                    position.Y,
                    request.Diameter,
                    request.PeakValue,
                    request.BaselineValue,
                    request.CircleSegmentCount),
                SimulationScenarioKind.CopperPathSweep);
            var snapshot = BuildScenarioSnapshot(session, scenario);
            steps.Add(CopperPillarPathReplayProjection.BuildStep(
                index, position, snapshot.ReviewSnapshot, snapshot.SafetyAudit));
        }

        return new CopperPillarPathReplayResult(steps);
    }
}
