using System.Collections.ObjectModel;

namespace FreeformHelper.Application.Services;

/// <summary>One cell above the EMS signal cap.</summary>
/// <param name="RegularPadId">The stable regular pad ID.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The zero-based diff index within the IC.</param>
/// <param name="BeforeValue">The signal value before simulation.</param>
/// <param name="AfterValue">The signal value after simulation.</param>
/// <param name="DeltaValue">The After signal value minus the Before signal value.</param>
/// <param name="ExcessValue">The After signal value minus the EMS cap.</param>
public sealed record SimulationSafetyViolation(
    int RegularPadId,
    int IcIndex,
    int DiffIndex,
    double BeforeValue,
    double AfterValue,
    double DeltaValue,
    double ExcessValue);

/// <summary>A cell in the preview sorted by highest After signal value.</summary>
/// <param name="Rank">The one-based position in the preview.</param>
/// <param name="RegularPadId">The stable regular pad ID.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The zero-based diff index within the IC.</param>
/// <param name="BeforeValue">The signal value before simulation.</param>
/// <param name="AfterValue">The signal value after simulation.</param>
/// <param name="DeltaValue">The After signal value minus the Before signal value.</param>
/// <param name="MarginToCap">The EMS cap minus the After signal value; negative when above the cap.</param>
public sealed record SimulationSafetyHighRiskDiff(
    int Rank,
    int RegularPadId,
    int IcIndex,
    int DiffIndex,
    double BeforeValue,
    double AfterValue,
    double DeltaValue,
    double MarginToCap);

/// <summary>How an audit finding relates to geometry, modeled flow and the EMS cap.</summary>
public enum SimulationPhysicalAuditClassification
{
    /// <summary>Coverage exceeds the cap while the After value remains within the EMS cap.</summary>
    GeometryExpected = 0,
    /// <summary>Cell signal change disagrees with the modeled net flow.</summary>
    NetFlowSuspicious = 1,
    /// <summary>The After signal value exceeds the EMS cap.</summary>
    EmsRisk = 2,
}

/// <summary>Global signal change compared with the modeled action flow.</summary>
/// <param name="HasActionFlowModel">Whether any simulation actions provide a flow model.</param>
/// <param name="BeforeTotal">The sum of Before signal values.</param>
/// <param name="AfterTotal">The sum of After signal values.</param>
/// <param name="DeltaTotal">The After total minus the Before total.</param>
/// <param name="ActionNetFlowTotal">The sum of source and target signal changes from actions.</param>
/// <param name="ResidualValue">The cell delta total minus modeled action flow; zero when no model exists.</param>
public sealed record SimulationGlobalFlowAudit(
    bool HasActionFlowModel,
    double BeforeTotal,
    double AfterTotal,
    double DeltaTotal,
    double ActionNetFlowTotal,
    double ResidualValue)
{
    /// <summary>Whether there is no action-flow model or the global residual is within the signal tolerance.</summary>
    public bool IsBalanced => !HasActionFlowModel || Math.Abs(ResidualValue) <= 1e-9;

    /// <summary>A balanced audit without an action model and with zero totals.</summary>
    public static SimulationGlobalFlowAudit Empty { get; } = new(
        HasActionFlowModel: false,
        BeforeTotal: 0d,
        AfterTotal: 0d,
        DeltaTotal: 0d,
        ActionNetFlowTotal: 0d,
        ResidualValue: 0d);
}

/// <summary>Accumulated action signal changes for one channel.</summary>
/// <param name="SourceDelta">The total change from actions using the channel as a source.</param>
/// <param name="TargetDelta">The total change from action legs targeting the channel.</param>
public readonly record struct SimulationDiffFlow(double SourceDelta, double TargetDelta)
{
    /// <summary>The modeled source signal change plus the modeled target signal change.</summary>
    public double NetFlow => SourceDelta + TargetDelta;
}

/// <summary>A channel where cell signal change disagrees with modeled flow.</summary>
/// <param name="RegularPadId">The stable regular pad ID.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The zero-based diff index within the IC.</param>
/// <param name="CellDeltaValue">The observed cell signal change.</param>
/// <param name="SourceDeltaValue">The accumulated modeled source change.</param>
/// <param name="TargetDeltaValue">The accumulated modeled target change.</param>
/// <param name="NetFlowValue">The sum of modeled source and target changes.</param>
/// <param name="ResidualValue">The observed cell change minus the modeled net flow.</param>
/// <param name="Classification">Whether the After signal also violates the EMS cap.</param>
public sealed record SimulationNetFlowAuditDiff(
    int RegularPadId,
    int IcIndex,
    int DiffIndex,
    double CellDeltaValue,
    double SourceDeltaValue,
    double TargetDeltaValue,
    double NetFlowValue,
    double ResidualValue,
    SimulationPhysicalAuditClassification Classification);

/// <summary>A channel whose accumulated coverage exceeds the configured cap.</summary>
/// <param name="RegularPadId">The regular pad ID with greatest After value, or null when the channel has no cells.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The zero-based diff index within the IC.</param>
/// <param name="CoveragePercent">The sum of source-retained and incoming-leg coverage in percent units.</param>
/// <param name="CoverageExcessPercent">Coverage minus its cap, in percentage points.</param>
/// <param name="MaxAfterValue">The greatest After signal value for this channel, or zero when no cells exist.</param>
/// <param name="Classification">Whether the After signal violates the EMS cap or the excess is classified as geometry.</param>
public sealed record SimulationTargetCoverageAuditDiff(
    int? RegularPadId,
    int IcIndex,
    int DiffIndex,
    double CoveragePercent,
    double CoverageExcessPercent,
    double MaxAfterValue,
    SimulationPhysicalAuditClassification Classification);

/// <summary>Complete audit counts with limited display previews.</summary>
/// <param name="AfterCap">The EMS upper cap in signal units.</param>
/// <param name="CellCount">The number of audited cells.</param>
/// <param name="MaxAfterValue">The greatest After signal value, or zero when there are no cells.</param>
/// <param name="MaxAfterRegularPadId">The regular pad ID at the maximum, or null when there are no cells.</param>
/// <param name="MaxAfterIcIndex">The zero-based IC index at the maximum, or null when there are no cells.</param>
/// <param name="MaxAfterDiffIndex">The zero-based per-IC diff index at the maximum, or null when there are no cells.</param>
/// <param name="TotalViolationCount">The full count of cells above the EMS cap.</param>
/// <param name="Violations">A limited preview of violations sorted by descending After value, then regular pad ID.</param>
/// <param name="HighRiskDiffs">A limited preview of all cells with greatest After values, including cells below the cap.</param>
/// <param name="GlobalFlowAudit">The global cell-change and modeled-flow comparison.</param>
/// <param name="TotalNetFlowResidualCount">The full count of per-cell channel residual findings.</param>
/// <param name="NetFlowResiduals">A limited preview sorted by descending absolute residual, then regular pad ID.</param>
/// <param name="TargetCoveragePercentCap">The accumulated target-coverage cap in percent units.</param>
/// <param name="TotalTargetCoverageRiskCount">The full count of channels above the coverage cap.</param>
/// <param name="TargetCoverageRisks">A limited preview sorted by descending coverage, then regular pad ID.</param>
public sealed record SimulationSafetyAuditResult(
    double AfterCap,
    int CellCount,
    double MaxAfterValue,
    int? MaxAfterRegularPadId,
    int? MaxAfterIcIndex,
    int? MaxAfterDiffIndex,
    int TotalViolationCount,
    IReadOnlyList<SimulationSafetyViolation> Violations,
    IReadOnlyList<SimulationSafetyHighRiskDiff> HighRiskDiffs,
    SimulationGlobalFlowAudit GlobalFlowAudit,
    int TotalNetFlowResidualCount,
    IReadOnlyList<SimulationNetFlowAuditDiff> NetFlowResiduals,
    double TargetCoveragePercentCap,
    int TotalTargetCoverageRiskCount,
    IReadOnlyList<SimulationTargetCoverageAuditDiff> TargetCoverageRisks)
{
    /// <summary>Modeled source and target signal changes keyed by zero-based IC and per-IC diff identity; empty when there are no actions.</summary>
    public IReadOnlyDictionary<NotchDiffKey, SimulationDiffFlow> FlowByDiff { get; init; } =
        ReadOnlyDictionary<NotchDiffKey, SimulationDiffFlow>.Empty;

    /// <summary>Whether any cells were audited.</summary>
    public bool HasCells => CellCount > 0;
    /// <summary>Whether any cell exceeded the EMS cap, even if the preview is empty.</summary>
    public bool HasViolations => TotalViolationCount > 0;
    /// <summary>Whether the high-risk preview contains any cells.</summary>
    public bool HasHighRiskDiffs => HighRiskDiffs.Count > 0;
    /// <summary>Whether the global signal change disagrees with modeled action flow beyond tolerance.</summary>
    public bool HasGlobalFlowResidual => !GlobalFlowAudit.IsBalanced;
    /// <summary>Whether any per-diff residual exists, even if the preview is empty.</summary>
    public bool HasNetFlowResiduals => TotalNetFlowResidualCount > 0;
    /// <summary>Whether any target coverage exceeds its cap, even if the preview is empty.</summary>
    public bool HasTargetCoverageRisks => TotalTargetCoverageRiskCount > 0;
    /// <summary>Whether a global flow residual, per-diff residual or target-coverage risk exists.</summary>
    public bool HasPhysicalAuditRisks =>
        HasGlobalFlowResidual ||
        HasNetFlowResiduals ||
        HasTargetCoverageRisks;

    /// <summary>Creates an audit with the supplied signal cap, no cells or risks and the default target-coverage cap.</summary>
    public static SimulationSafetyAuditResult Empty(double afterCap) => new(
        afterCap,
        CellCount: 0,
        MaxAfterValue: 0d,
        MaxAfterRegularPadId: null,
        MaxAfterIcIndex: null,
        MaxAfterDiffIndex: null,
        TotalViolationCount: 0,
        Violations: Array.Empty<SimulationSafetyViolation>(),
        HighRiskDiffs: Array.Empty<SimulationSafetyHighRiskDiff>(),
        GlobalFlowAudit: SimulationGlobalFlowAudit.Empty,
        TotalNetFlowResidualCount: 0,
        NetFlowResiduals: Array.Empty<SimulationNetFlowAuditDiff>(),
        TargetCoveragePercentCap: SimulationSafetyAuditService.DefaultTargetCoveragePercentCap,
        TotalTargetCoverageRiskCount: 0,
        TargetCoverageRisks: Array.Empty<SimulationTargetCoverageAuditDiff>());
}

/// <summary>Audits simulated signal caps, modeled flow and accumulated target coverage.</summary>
public static class SimulationSafetyAuditService
{
    /// <summary>The default upper limit for simulated After signal values.</summary>
    public const double DefaultEmsAfterCap = 480d;
    /// <summary>The default cap for accumulated target coverage, in percent units.</summary>
    public const double DefaultTargetCoveragePercentCap = 120d;
    private const double SignificantEpsilon = 1e-9;
    private const int DefaultViolationPreviewCount = 12;
    private const int DefaultHighRiskPreviewCount = 8;

    /// <summary>Returns whether the After signal exceeds the supplied cap by more than the signal tolerance.</summary>
    public static bool IsEmsAfterCapViolation(double afterValue, double afterCap) =>
        afterValue > afterCap + SignificantEpsilon;

    /// <summary>Audits cell signal values against the EMS cap without an action-flow model. Preview counts limit retained rows, with nonpositive counts retaining none; total counts remain complete.</summary>
    public static SimulationSafetyAuditResult Analyze(
        IReadOnlyList<NotchApplySimulationDiffCell> cells,
        double afterCap = DefaultEmsAfterCap,
        int violationPreviewCount = DefaultViolationPreviewCount,
        int highRiskPreviewCount = DefaultHighRiskPreviewCount)
    {
        ArgumentNullException.ThrowIfNull(cells);

        if (cells.Count == 0)
        {
            return SimulationSafetyAuditResult.Empty(afterCap);
        }

        return AnalyzeCells(
            cells,
            afterCap,
            violationPreviewCount,
            highRiskPreviewCount,
            SimulationGlobalFlowAudit.Empty,
            totalNetFlowResidualCount: 0,
            netFlowResiduals: Array.Empty<SimulationNetFlowAuditDiff>(),
            targetCoveragePercentCap: DefaultTargetCoveragePercentCap,
            totalTargetCoverageRiskCount: 0,
            targetCoverageRisks: Array.Empty<SimulationTargetCoverageAuditDiff>());
    }

    /// <summary>Audits cell signal caps, global and per-diff modeled flow, and accumulated coverage in percent units. Preview counts limit retained rows without changing totals; empty cells still retain the modeled flow index.</summary>
    public static SimulationSafetyAuditResult Analyze(
        NotchApplySimulationResult result,
        double afterCap = DefaultEmsAfterCap,
        double targetCoveragePercentCap = DefaultTargetCoveragePercentCap,
        int violationPreviewCount = DefaultViolationPreviewCount,
        int highRiskPreviewCount = DefaultHighRiskPreviewCount)
    {
        ArgumentNullException.ThrowIfNull(result);

        var flowByDiff = BuildFlowByDiff(result.Actions);

        if (result.Cells.Count == 0)
        {
            return SimulationSafetyAuditResult.Empty(afterCap) with
            {
                TargetCoveragePercentCap = targetCoveragePercentCap,
                FlowByDiff = flowByDiff,
            };
        }

        var globalFlowAudit = BuildGlobalFlowAudit(result);
        var netFlowResiduals = BuildNetFlowResiduals(
            result.Cells,
            flowByDiff,
            afterCap,
            highRiskPreviewCount,
            out var totalNetFlowResidualCount);
        var targetCoverageRisks = BuildTargetCoverageRisks(
            result.Cells,
            result.Actions,
            afterCap,
            targetCoveragePercentCap,
            highRiskPreviewCount,
            out var totalTargetCoverageRiskCount);

        return AnalyzeCells(
            result.Cells,
            afterCap,
            violationPreviewCount,
            highRiskPreviewCount,
            globalFlowAudit,
            totalNetFlowResidualCount,
            netFlowResiduals,
            targetCoveragePercentCap,
            totalTargetCoverageRiskCount,
            targetCoverageRisks) with
        {
            FlowByDiff = flowByDiff,
        };
    }

    private static SimulationSafetyAuditResult AnalyzeCells(
        IReadOnlyList<NotchApplySimulationDiffCell> cells,
        double afterCap,
        int violationPreviewCount,
        int highRiskPreviewCount,
        SimulationGlobalFlowAudit globalFlowAudit,
        int totalNetFlowResidualCount,
        IReadOnlyList<SimulationNetFlowAuditDiff> netFlowResiduals,
        double targetCoveragePercentCap,
        int totalTargetCoverageRiskCount,
        IReadOnlyList<SimulationTargetCoverageAuditDiff> targetCoverageRisks)
    {
        var maxCell = cells
            .OrderByDescending(static cell => cell.AfterValue)
            .ThenBy(static cell => cell.RegularPadId)
            .First();
        var exceedingCells = cells
            .Where(cell => IsEmsAfterCapViolation(cell.AfterValue, afterCap))
            .OrderByDescending(static cell => cell.AfterValue)
            .ThenBy(static cell => cell.RegularPadId)
            .ToArray();
        var preview = exceedingCells
            .Take(Math.Max(0, violationPreviewCount))
            .Select(cell => new SimulationSafetyViolation(
                cell.RegularPadId,
                cell.IcIndex,
                cell.DiffIndex,
                cell.BeforeValue,
                cell.AfterValue,
                cell.DeltaValue,
                cell.AfterValue - afterCap))
            .ToArray();
        var highRiskPreview = cells
            .OrderByDescending(static cell => cell.AfterValue)
            .ThenBy(static cell => cell.RegularPadId)
            .Take(Math.Max(0, highRiskPreviewCount))
            .Select((cell, index) => new SimulationSafetyHighRiskDiff(
                Rank: index + 1,
                RegularPadId: cell.RegularPadId,
                IcIndex: cell.IcIndex,
                DiffIndex: cell.DiffIndex,
                BeforeValue: cell.BeforeValue,
                AfterValue: cell.AfterValue,
                DeltaValue: cell.DeltaValue,
                MarginToCap: afterCap - cell.AfterValue))
            .ToArray();

        return new SimulationSafetyAuditResult(
            afterCap,
            cells.Count,
            maxCell.AfterValue,
            maxCell.RegularPadId,
            maxCell.IcIndex,
            maxCell.DiffIndex,
            exceedingCells.Length,
            preview,
            highRiskPreview,
            globalFlowAudit,
            totalNetFlowResidualCount,
            netFlowResiduals,
            targetCoveragePercentCap,
            totalTargetCoverageRiskCount,
            targetCoverageRisks);
    }

    private static SimulationGlobalFlowAudit BuildGlobalFlowAudit(NotchApplySimulationResult result)
    {
        if (result.Actions.Count == 0)
        {
            return new SimulationGlobalFlowAudit(
                HasActionFlowModel: false,
                BeforeTotal: result.BeforeTotal,
                AfterTotal: result.AfterTotal,
                DeltaTotal: result.DeltaTotal,
                ActionNetFlowTotal: 0d,
                ResidualValue: 0d);
        }

        var actionNetFlowTotal = 0d;
        foreach (var action in result.Actions)
        {
            actionNetFlowTotal += action.GetSourceDeltaValue();
            actionNetFlowTotal += action.Legs.Sum(static leg => leg.DeltaValue);
        }

        return new SimulationGlobalFlowAudit(
            HasActionFlowModel: true,
            BeforeTotal: result.BeforeTotal,
            AfterTotal: result.AfterTotal,
            DeltaTotal: result.DeltaTotal,
            ActionNetFlowTotal: actionNetFlowTotal,
            ResidualValue: result.DeltaTotal - actionNetFlowTotal);
    }

    private static SimulationNetFlowAuditDiff[] BuildNetFlowResiduals(
        IReadOnlyList<NotchApplySimulationDiffCell> cells,
        ReadOnlyDictionary<NotchDiffKey, SimulationDiffFlow> flowByDiff,
        double afterCap,
        int previewCount,
        out int totalResidualCount)
    {
        if (flowByDiff.Count == 0)
        {
            totalResidualCount = 0;
            return Array.Empty<SimulationNetFlowAuditDiff>();
        }

        var residuals = new List<SimulationNetFlowAuditDiff>();
        foreach (var cell in cells)
        {
            var key = new NotchDiffKey(cell.IcIndex, cell.DiffIndex);
            flowByDiff.TryGetValue(key, out var flow);
            var residual = cell.DeltaValue - flow.NetFlow;
            if (Math.Abs(residual) <= SignificantEpsilon)
            {
                continue;
            }

            residuals.Add(new SimulationNetFlowAuditDiff(
                cell.RegularPadId,
                cell.IcIndex,
                cell.DiffIndex,
                cell.DeltaValue,
                flow.SourceDelta,
                flow.TargetDelta,
                flow.NetFlow,
                residual,
                IsEmsAfterCapViolation(cell.AfterValue, afterCap)
                    ? SimulationPhysicalAuditClassification.EmsRisk
                    : SimulationPhysicalAuditClassification.NetFlowSuspicious));
        }

        totalResidualCount = residuals.Count;
        return residuals
            .OrderByDescending(static item => Math.Abs(item.ResidualValue))
            .ThenBy(static item => item.RegularPadId)
            .Take(Math.Max(0, previewCount))
            .ToArray();
    }

    private static SimulationTargetCoverageAuditDiff[] BuildTargetCoverageRisks(
        IReadOnlyList<NotchApplySimulationDiffCell> cells,
        IReadOnlyList<NotchApplySimulationAction> actions,
        double afterCap,
        double targetCoveragePercentCap,
        int previewCount,
        out int totalRiskCount)
    {
        var coveragePercentByDiff = new Dictionary<NotchDiffKey, double>();
        foreach (var action in actions)
        {
            AddCoverage(
                coveragePercentByDiff,
                new NotchDiffKey(action.IcIndex, action.AnchorDiffIndex),
                action.SourceRetainedPercent);
            foreach (var leg in action.Legs)
            {
                AddCoverage(
                    coveragePercentByDiff,
                    new NotchDiffKey(action.IcIndex, leg.TargetDiffIndex),
                    leg.RatioPercent);
            }
        }

        if (coveragePercentByDiff.Count == 0)
        {
            totalRiskCount = 0;
            return Array.Empty<SimulationTargetCoverageAuditDiff>();
        }

        var cellsByDiff = cells
            .GroupBy(static cell => new NotchDiffKey(cell.IcIndex, cell.DiffIndex))
            .ToDictionary(static group => group.Key, static group => group.ToArray());
        var risks = new List<SimulationTargetCoverageAuditDiff>();
        foreach (var pair in coveragePercentByDiff)
        {
            var excess = pair.Value - targetCoveragePercentCap;
            if (excess <= SignificantEpsilon)
            {
                continue;
            }

            cellsByDiff.TryGetValue(pair.Key, out var diffCells);
            var primaryCell = diffCells?
                .OrderByDescending(static cell => cell.AfterValue)
                .ThenBy(static cell => cell.RegularPadId)
                .FirstOrDefault();
            var maxAfter = diffCells?.Length > 0
                ? diffCells.Max(static cell => cell.AfterValue)
                : 0d;
            risks.Add(new SimulationTargetCoverageAuditDiff(
                primaryCell?.RegularPadId,
                pair.Key.IcIndex,
                pair.Key.DiffIndex,
                pair.Value,
                excess,
                maxAfter,
                IsEmsAfterCapViolation(maxAfter, afterCap)
                    ? SimulationPhysicalAuditClassification.EmsRisk
                    : SimulationPhysicalAuditClassification.GeometryExpected));
        }

        totalRiskCount = risks.Count;
        return risks
            .OrderByDescending(static item => item.CoveragePercent)
            .ThenBy(static item => item.RegularPadId ?? int.MaxValue)
            .Take(Math.Max(0, previewCount))
            .ToArray();
    }

    /// <summary>Selects source and target contributions for the simulation flow details of one diff channel.</summary>
    /// <param name="actions">The simulated actions in display order. An empty list yields no contributions.</param>
    /// <param name="selectedDiff">The zero-based IC index and zero-based diff index within that IC.</param>
    /// <returns>Matching contributions in action order, with the source first and targets in leg order. A null target leg marks the source retain contribution. No matches yields an empty sequence.</returns>
    public static IEnumerable<(NotchApplySimulationAction Action, NotchApplySimulationLeg? TargetLeg)> SelectFlowLegs(
        IReadOnlyList<NotchApplySimulationAction> actions,
        NotchDiffKey selectedDiff)
    {
        foreach (var action in actions)
        {
            if (action.IcIndex != selectedDiff.IcIndex)
            {
                continue;
            }

            if (action.AnchorDiffIndex == selectedDiff.DiffIndex)
            {
                yield return (action, null);
            }

            foreach (var leg in action.Legs)
            {
                if (leg.TargetDiffIndex == selectedDiff.DiffIndex)
                {
                    yield return (action, leg);
                }
            }
        }
    }

    private static ReadOnlyDictionary<NotchDiffKey, SimulationDiffFlow> BuildFlowByDiff(
        IReadOnlyList<NotchApplySimulationAction> actions)
    {
        var flowByDiff = new Dictionary<NotchDiffKey, SimulationDiffFlow>();
        foreach (var action in actions)
        {
            var sourceDelta = action.GetSourceDeltaValue();
            var sourceKey = new NotchDiffKey(action.IcIndex, action.AnchorDiffIndex);
            flowByDiff.TryGetValue(sourceKey, out var sourceFlow);
            flowByDiff[sourceKey] = sourceFlow with { SourceDelta = sourceFlow.SourceDelta + sourceDelta };

            foreach (var leg in action.Legs)
            {
                var targetKey = new NotchDiffKey(action.IcIndex, leg.TargetDiffIndex);
                flowByDiff.TryGetValue(targetKey, out var targetFlow);
                flowByDiff[targetKey] = targetFlow with { TargetDelta = targetFlow.TargetDelta + leg.DeltaValue };
            }
        }

        return new ReadOnlyDictionary<NotchDiffKey, SimulationDiffFlow>(flowByDiff);
    }

    private static void AddCoverage(
        Dictionary<NotchDiffKey, double> coveragePercentByDiff,
        NotchDiffKey key,
        int ratioPercent)
    {
        coveragePercentByDiff.TryGetValue(key, out var existing);
        coveragePercentByDiff[key] = existing + ratioPercent;
    }
}
