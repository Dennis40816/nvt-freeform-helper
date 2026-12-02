using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

public static class CopperPillarPathReplayProjection
{
    public static int GetStepCount(int requestedStepCount) => Math.Max(1, requestedStepCount);

    public static Point2 Interpolate(Point2 start, Point2 end, int index, int stepCount)
    {
        if (stepCount <= 1)
        {
            return start;
        }

        var ratio = index / (stepCount - 1d);
        return new Point2(
            start.X + ((end.X - start.X) * ratio),
            start.Y + ((end.Y - start.Y) * ratio));
    }

    public static CopperPillarPathReplayStep BuildStep(
        int stepIndex,
        Point2 position,
        NotchApplySimulationReviewSnapshot snapshot,
        SimulationSafetyAuditResult audit)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(audit);

        return new CopperPillarPathReplayStep(
            StepIndex: stepIndex,
            CenterX: position.X,
            CenterY: position.Y,
            MaxAfterValue: audit.MaxAfterValue,
            EmsViolationCount: audit.TotalViolationCount,
            WorstRegularPadId: audit.MaxAfterRegularPadId,
            WorstIcIndex: audit.MaxAfterIcIndex,
            WorstDiffIndex: audit.MaxAfterDiffIndex,
            NetFlowResidualCount: audit.TotalNetFlowResidualCount,
            TargetCoverageRiskCount: audit.TotalTargetCoverageRiskCount,
            StatusText: BuildStatusText(
                snapshot.SimulationResult.IsSupported,
                audit.HasViolations,
                audit.HasPhysicalAuditRisks),
            Diagnostics: snapshot.Diagnostics)
        {
            IsSupported = snapshot.SimulationResult.IsSupported,
            HasGlobalFlowResidual = audit.HasGlobalFlowResidual,
        };
    }

    public static string BuildStatusText(
        bool isSupported,
        bool hasEmsViolations,
        bool hasPhysicalAuditRisks)
    {
        if (!isSupported)
        {
            return "unsupported";
        }

        if (hasEmsViolations)
        {
            return "EMS risk";
        }

        return hasPhysicalAuditRisks ? "audit warning" : "EMS OK";
    }
}
