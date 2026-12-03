using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FreeformHelper.Application.Export;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

/// <summary>Inputs for sampling a moving copper pillar.</summary>
/// <param name="Start">The start center in world millimeters.</param>
/// <param name="End">The end center in world millimeters.</param>
/// <param name="StepCount">The requested sample count, raised to at least one by replay.</param>
/// <param name="Diameter">The pillar diameter in millimeters.</param>
/// <param name="PeakValue">The signal increment for full pillar coverage.</param>
/// <param name="BaselineValue">The signal value before adding pillar contributions.</param>
/// <param name="CircleSegmentCount">The polygon segment count, clamped to 16..256 during projection.</param>
public sealed record CopperPillarPathReplayRequest(
    Point2 Start,
    Point2 End,
    int StepCount,
    double Diameter,
    double PeakValue,
    double BaselineValue = 0d,
    int CircleSegmentCount = 96);

/// <summary>Simulation and audit results at one sampled pillar position.</summary>
/// <param name="StepIndex">The zero-based replay position.</param>
/// <param name="CenterX">The center X in world millimeters.</param>
/// <param name="CenterY">The center Y in world millimeters.</param>
/// <param name="MaxAfterValue">The largest simulated After signal value.</param>
/// <param name="EmsViolationCount">The count of cells above the EMS cap.</param>
/// <param name="WorstRegularPadId">The regular pad ID at the maximum After value, or null when there are no cells.</param>
/// <param name="WorstIcIndex">The zero-based IC index at the maximum, or null when there are no cells.</param>
/// <param name="WorstDiffIndex">The zero-based per-IC diff index at the maximum, or null when there are no cells.</param>
/// <param name="NetFlowResidualCount">The total count of per-diff flow residuals.</param>
/// <param name="TargetCoverageRiskCount">The total count of target-coverage risks.</param>
/// <param name="StatusText">The status label selected from support and audit results.</param>
/// <param name="Diagnostics">Simulation diagnostics; empty when no diagnostic was produced.</param>
public sealed record CopperPillarPathReplayStep(
    int StepIndex,
    double CenterX,
    double CenterY,
    double MaxAfterValue,
    int EmsViolationCount,
    int? WorstRegularPadId,
    int? WorstIcIndex,
    int? WorstDiffIndex,
    int NetFlowResidualCount,
    int TargetCoverageRiskCount,
    string StatusText,
    IReadOnlyList<string> Diagnostics)
{
    /// <summary>Whether the simulation supports this step.</summary>
    [JsonIgnore]
    public bool IsSupported { get; init; } = true;

    /// <summary>Whether the global signal change disagrees with modeled action flow.</summary>
    [JsonIgnore]
    public bool HasGlobalFlowResidual { get; init; }

    /// <summary>Whether any cell exceeds the EMS cap at this step.</summary>
    public bool HasEmsViolations => EmsViolationCount > 0;
    /// <summary>Whether this step has a global flow residual, per-diff residual or target-coverage risk.</summary>
    public bool HasPhysicalAuditRisks =>
        HasGlobalFlowResidual || NetFlowResidualCount > 0 || TargetCoverageRiskCount > 0;
}

/// <summary>Simulation results in sampled path order.</summary>
/// <param name="Steps">The replay steps; an empty list represents no replay.</param>
public sealed record CopperPillarPathReplayResult(IReadOnlyList<CopperPillarPathReplayStep> Steps)
{
    /// <summary>A replay with no steps.</summary>
    public static CopperPillarPathReplayResult Empty { get; } = new(Array.Empty<CopperPillarPathReplayStep>());

    /// <summary>Whether at least one replay step exists.</summary>
    public bool HasSteps => Steps.Count > 0;
    /// <summary>Whether any step has an unsupported simulation.</summary>
    [JsonIgnore]
    public bool HasUnsupportedSteps => Steps.Any(static step => !step.IsSupported);

    /// <summary>Whether any step has cells above the EMS cap.</summary>
    public bool HasEmsViolations => Steps.Any(static step => step.HasEmsViolations);
    /// <summary>Whether any step has a global flow, per-diff flow or target-coverage risk.</summary>
    [JsonIgnore]
    public bool HasPhysicalAuditRisks => Steps.Any(static step => step.HasPhysicalAuditRisks);

    /// <summary>The sum of EMS violation counts across all steps.</summary>
    public int TotalEmsViolationCount => Steps.Sum(static step => step.EmsViolationCount);
    /// <summary>The sum of per-diff flow residual counts across all steps.</summary>
    public int TotalNetFlowResidualCount => Steps.Sum(static step => step.NetFlowResidualCount);
    /// <summary>The sum of target-coverage risk counts across all steps.</summary>
    public int TotalTargetCoverageRiskCount => Steps.Sum(static step => step.TargetCoverageRiskCount);
    /// <summary>The step with the greatest maximum After value, choosing the earliest index on ties; null for an empty replay.</summary>
    public CopperPillarPathReplayStep? WorstStep => Steps
        .OrderByDescending(static step => step.MaxAfterValue)
        .ThenBy(static step => step.StepIndex)
        .FirstOrDefault();
}

/// <summary>Replay totals and rows ready for display and export.</summary>
/// <param name="StepCount">The number of sampled steps.</param>
/// <param name="TotalEmsViolationCount">The total EMS violation count over all steps.</param>
/// <param name="TotalNetFlowResidualCount">The total per-diff flow residual count over all steps.</param>
/// <param name="TotalTargetCoverageRiskCount">The total target-coverage risk count over all steps.</param>
/// <param name="WorstStepIndex">The zero-based worst step index, or null for an empty replay.</param>
/// <param name="Rows">The artifact rows in replay order.</param>
public sealed record CopperPillarPathReplayArtifactSnapshot(
    int StepCount,
    int TotalEmsViolationCount,
    int TotalNetFlowResidualCount,
    int TotalTargetCoverageRiskCount,
    int? WorstStepIndex,
    IReadOnlyList<CopperPillarPathReplayArtifactRow> Rows)
{
    /// <summary>An artifact with zero counts, no worst step and no rows.</summary>
    public static CopperPillarPathReplayArtifactSnapshot Empty { get; } = new(
        0,
        0,
        0,
        0,
        null,
        Array.Empty<CopperPillarPathReplayArtifactRow>());
}

/// <summary>One replay step formatted for the artifact table and exports.</summary>
/// <param name="StepIndex">The zero-based replay position.</param>
/// <param name="CenterX">The center X in world millimeters.</param>
/// <param name="CenterY">The center Y in world millimeters.</param>
/// <param name="MaxAfterValue">The largest simulated After signal value.</param>
/// <param name="EmsViolationCount">The count of cells above the EMS cap.</param>
/// <param name="WorstRegularPadId">The regular pad ID at the maximum After value, or null when there are no cells.</param>
/// <param name="WorstIcIndex">The zero-based IC index at the maximum, or null when there are no cells.</param>
/// <param name="WorstDiffIndex">The zero-based per-IC diff index at the maximum, or null when there are no cells.</param>
/// <param name="NetFlowResidualCount">The total count of per-diff flow residuals.</param>
/// <param name="TargetCoverageRiskCount">The total count of target-coverage risks.</param>
/// <param name="StatusText">The status label selected from support and audit results.</param>
/// <param name="DiagnosticsText">Joined simulation diagnostics; empty when no diagnostic was produced.</param>
public sealed record CopperPillarPathReplayArtifactRow(
    int StepIndex,
    double CenterX,
    double CenterY,
    double MaxAfterValue,
    int EmsViolationCount,
    int? WorstRegularPadId,
    int? WorstIcIndex,
    int? WorstDiffIndex,
    int NetFlowResidualCount,
    int TargetCoverageRiskCount,
    string StatusText,
    string DiagnosticsText)
{
    /// <summary>Whether this row represents a step with a global flow residual.</summary>
    [JsonIgnore]
    public bool HasGlobalFlowResidual { get; init; }

    /// <summary>The one-based step number prefixed with a hash sign, for display.</summary>
    [JsonIgnore]
    public string StepText => $"#{(StepIndex + 1).ToString(CultureInfo.InvariantCulture)}";

    /// <summary>The world center in millimeters formatted to three decimal places.</summary>
    [JsonIgnore]
    public string CenterText => string.Create(CultureInfo.InvariantCulture, $"({CenterX:0.###}, {CenterY:0.###})");

    /// <summary>The maximum After signal value formatted for display.</summary>
    [JsonIgnore]
    public string MaxAfterText => $"Max After {FormatNumber(MaxAfterValue)}";

    /// <summary>The worst regular pad ID, one-based IC number and zero-based diff index. Missing values use a dash.</summary>
    [JsonIgnore]
    public string WorstText => WorstRegularPadId.HasValue
        ? $"REG {WorstRegularPadId.Value.ToString(CultureInfo.InvariantCulture)} · IC {FormatNullableOneBased(WorstIcIndex)} · FW Diff {FormatNullable(WorstDiffIndex)}"
        : "REG -";

    /// <summary>The EMS, per-diff flow and target-coverage risk counts for display.</summary>
    [JsonIgnore]
    public string AuditText =>
        $"EMS {EmsViolationCount.ToString(CultureInfo.InvariantCulture)} · net-flow {NetFlowResidualCount.ToString(CultureInfo.InvariantCulture)} · coverage {TargetCoverageRiskCount.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Whether this row has any EMS cap violations.</summary>
    [JsonIgnore]
    public bool HasEmsViolations => EmsViolationCount > 0;

    /// <summary>Whether this row has a global flow, per-diff flow or target-coverage risk.</summary>
    [JsonIgnore]
    public bool HasPhysicalAuditRisks =>
        HasGlobalFlowResidual || NetFlowResidualCount > 0 || TargetCoverageRiskCount > 0;

    private static string FormatNullable(int? value) =>
        value.HasValue
            ? value.Value.ToString(CultureInfo.InvariantCulture)
            : "-";

    private static string FormatNullableOneBased(int? value) =>
        value.HasValue
            ? (value.Value + 1).ToString(CultureInfo.InvariantCulture)
            : "-";

    private static string FormatNumber(double value) =>
        value.ToString("0.###", CultureInfo.InvariantCulture);
}

/// <summary>Projects replay results into shared display and export artifacts.</summary>
public static class CopperPillarPathReplayArtifactService
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Builds rows in replay order and joins each step diagnostic list for display. Empty diagnostics produce empty text.</summary>
    public static CopperPillarPathReplayArtifactSnapshot BuildSnapshot(CopperPillarPathReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var rows = result.Steps
            .Select(static step => new CopperPillarPathReplayArtifactRow(
                step.StepIndex,
                step.CenterX,
                step.CenterY,
                step.MaxAfterValue,
                step.EmsViolationCount,
                step.WorstRegularPadId,
                step.WorstIcIndex,
                step.WorstDiffIndex,
                step.NetFlowResidualCount,
                step.TargetCoverageRiskCount,
                step.StatusText,
                step.Diagnostics.Count == 0
                    ? string.Empty
                    : string.Join(" | ", step.Diagnostics))
            {
                HasGlobalFlowResidual = step.HasGlobalFlowResidual,
            })
            .ToArray();
        return new CopperPillarPathReplayArtifactSnapshot(
            result.Steps.Count,
            result.TotalEmsViolationCount,
            result.TotalNetFlowResidualCount,
            result.TotalTargetCoverageRiskCount,
            result.WorstStep?.StepIndex,
            rows);
    }

    /// <summary>Exports all snapshot rows as CSV with a header.</summary>
    public static string ExportCsv(CopperPillarPathReplayArtifactSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return ExportCsv(snapshot.Rows);
    }

    /// <summary>Exports replay rows in enumeration order as CSV with a header. Empty input yields the header only.</summary>
    public static string ExportCsv(IEnumerable<CopperPillarPathReplayArtifactRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var builder = new StringBuilder();
        builder.AppendLine("step_index,center_x,center_y,max_after,ems_violations,worst_regular_pad,worst_ic,worst_diff,net_flow_residuals,target_coverage_risks,status,diagnostics");
        foreach (var row in rows)
        {
            AppendCsvCell(builder, row.StepIndex);
            AppendCsvCell(builder, row.CenterX);
            AppendCsvCell(builder, row.CenterY);
            AppendCsvCell(builder, row.MaxAfterValue);
            AppendCsvCell(builder, row.EmsViolationCount);
            AppendCsvCell(builder, row.WorstRegularPadId);
            AppendCsvCell(builder, row.WorstIcIndex);
            AppendCsvCell(builder, row.WorstDiffIndex);
            AppendCsvCell(builder, row.NetFlowResidualCount);
            AppendCsvCell(builder, row.TargetCoverageRiskCount);
            CsvField.Append(builder, row.StatusText);
            CsvField.Append(builder, row.DiagnosticsText, endOfRow: true);
        }

        return builder.ToString();
    }

    /// <summary>Exports the replay artifact as indented JSON.</summary>
    public static string ExportJson(CopperPillarPathReplayArtifactSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return JsonSerializer.Serialize(snapshot, _jsonOptions);
    }

    /// <summary>Returns a tab-separated replay table with a header. Empty input yields the header only.</summary>
    public static string ExportClipboardTable(IEnumerable<CopperPillarPathReplayArtifactRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var builder = new StringBuilder();
        builder.AppendLine("Step\tCenter\tMax After\tWorst\tAudit\tStatus\tDiagnostics");
        foreach (var row in rows)
        {
            builder
                .Append(row.StepText).Append('\t')
                .Append(row.CenterText).Append('\t')
                .Append(row.MaxAfterText).Append('\t')
                .Append(row.WorstText).Append('\t')
                .Append(row.AuditText).Append('\t')
                .Append(row.StatusText).Append('\t')
                .Append(row.DiagnosticsText)
                .AppendLine();
        }

        return builder.ToString();
    }

    private static void AppendCsvCell(StringBuilder builder, int value, bool endOfRow = false) =>
        CsvField.Append(builder, value.ToString(CultureInfo.InvariantCulture), endOfRow);

    private static void AppendCsvCell(StringBuilder builder, int? value, bool endOfRow = false) =>
        CsvField.Append(builder, value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : string.Empty, endOfRow);

    private static void AppendCsvCell(StringBuilder builder, double value, bool endOfRow = false) =>
        CsvField.Append(builder, value.ToString("0.######", CultureInfo.InvariantCulture), endOfRow);
}
