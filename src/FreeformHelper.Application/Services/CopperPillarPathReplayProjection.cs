using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

/// <summary>Shares path sampling and audit projection for copper replay.</summary>
public static class CopperPillarPathReplayProjection
{
    /// <summary>Raises the requested replay sample count to at least one.</summary>
    public static int GetStepCount(int requestedStepCount) => Math.Max(1, requestedStepCount);

    /// <summary>Interpolates at a zero-based sample index, including both endpoints for multiple samples. A count of one or less returns the start.</summary>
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

    /// <summary>Projects a simulation review and its safety audit into the specified zero-based replay step at a world position.</summary>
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

    /// <summary>Returns the replay status label, giving unsupported simulation precedence over EMS violations and other audit risks.</summary>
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
