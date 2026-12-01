using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// Builds pad inspector rule traces and diagnostic details.
/// </summary>
internal static class PadInspectorRuleTraceBuilder
{
    private static readonly char[] _toFullDiagnosticsLineSeparators = ['\r', '\n'];

    internal static List<PadInspectorRuleTraceEntry> BuildCadRuleTrace(
        int? dxfIndex,
        string cadOutputFwDiffAssignmentModeText,
        IReadOnlyList<PadInspectorMatchedRegularSnapshot> matchedRegularDetails,
        PadInspectorNotchSnapshot? notch,
        NotchCadRowEligibility notchEligibility)
    {
        var notchEligibilityPending = string.Equals(
            notchEligibility.Reason,
            "Computing in background.",
            StringComparison.Ordinal);
        var trace = new List<PadInspectorRuleTraceEntry>
        {
            new(
                Rule: "Diff idx",
                Outcome: cadOutputFwDiffAssignmentModeText,
                Detail: dxfIndex.HasValue
                    ? $"Diff idx value: {dxfIndex.Value}"
                    : "Diff idx unresolved (-).")
        };

        if (matchedRegularDetails.Count == 0)
        {
            trace.Add(new(
                Rule: "Match",
                Outcome: "No matched regular pad",
                Detail: "Best overlap target: none."));
        }
        else
        {
            var best = matchedRegularDetails
                .OrderByDescending(detail => detail.CadCoverage)
                .ThenBy(detail => detail.RegularPadId)
                .First();
            var bestKey = best.IcIndex.HasValue && best.DiffIndex.HasValue
                ? $"IC{best.IcIndex.Value + 1}/diff{best.DiffIndex.Value}"
                : $"REG{best.RegularPadId}";
            trace.Add(new(
                Rule: "Match",
                Outcome: $"Matched regular pad count: {matchedRegularDetails.Count}",
                Detail: $"Best target: {bestKey}. CAD coverage: {best.CadCoverage:P1}. Regular coverage: {best.RegularCoverage:P1}."));
        }

        var notchOutcome = notchEligibilityPending
            ? "Computing..."
            : notchEligibility.HasRows
                ? $"Eligible ({string.Join(", ", notchEligibility.EligibleVersions.Select(v => v.ToDisplayLabel()))})"
                : "No row";
        var notchDetail = notchEligibilityPending
            ? "Deferred notch-row eligibility is running."
            : notchEligibility.Reason;
        trace.Add(new(
            Rule: "Notch export",
            Outcome: notchOutcome,
            Detail: notchDetail));

        if (notch is null)
        {
            trace.Add(new(
                Rule: "Notch 2.2",
                Outcome: "Not available",
                Detail: "Grid is not ready."));
            return trace;
        }

        trace.Add(new(
            Rule: "To Regular",
            Outcome: notch.ToRegularRatio.ToString("P1", CultureInfo.InvariantCulture),
            Detail: "Undo NF ratio from overlap-area / regular-area sum."));
        trace.Add(new(
            Rule: "To Full",
            Outcome: notch.IsToFullEnabled ? "Enabled" : "Disabled",
            Detail: BuildToFullDetail(notch.IsToFullEnabled, notch.Diagnostics, notch.ToFullRatio)));
        return trace;
    }

    internal static List<PadInspectorRuleTraceEntry> BuildRegularRuleTrace(
        RegularPad regularPad,
        List<PadInspectorMatchedCadSnapshot> matchedCadDetails,
        string diffSource,
        string freeformSource,
        string freeformSourceDetail)
    {
        var trace = new List<PadInspectorRuleTraceEntry>
        {
            new(
                Rule: "Identity",
                Outcome: $"IC{regularPad.IcIndex + 1}/diff{regularPad.DiffIndex}",
                Detail: $"R{regularPad.Row}  C{regularPad.Col}  REG{regularPad.RegularPadId}")
        };

        if (matchedCadDetails.Count == 0)
        {
            trace.Add(new(
                Rule: "Match",
                Outcome: "No matched CAD pad",
                Detail: "Best overlap target: none."));
        }
        else
        {
            var best = matchedCadDetails
                .OrderByDescending(detail => detail.CadCoverage)
                .ThenBy(detail => detail.CadPadId)
                .First();
            var bestKey = best.DxfIndex.HasValue
                ? $"D{best.DxfIndex.Value}"
                : $"CAD{best.CadPadId}";
            trace.Add(new(
                Rule: "Match",
                Outcome: $"Matched CAD pad count: {matchedCadDetails.Count}",
                Detail: $"Best target: {bestKey}. Regular coverage: {best.RegularCoverage:P1}. CAD coverage: {best.CadCoverage:P1}."));
        }

        trace.Add(new(
            Rule: "Diff source",
            Outcome: diffSource,
            Detail: string.Equals(diffSource, "Strict", StringComparison.OrdinalIgnoreCase)
                ? "Exact CAD Output FW Diff match: Yes."
                : "Exact CAD Output FW Diff match: No."));
        trace.Add(new(
            Rule: "Freeform",
            Outcome: regularPad.Freeform.ToString(),
            Detail: $"Source: {freeformSource}{Environment.NewLine}{freeformSourceDetail}"));
        return trace;
    }

    internal static string BuildToFullDetail(bool isToFullEnabled, string? diagnostics, double toFullRatio)
    {
        var ratioText = toFullRatio.ToString("P1", CultureInfo.InvariantCulture);
        var switchText = isToFullEnabled ? "ON" : "OFF";
        if (string.IsNullOrWhiteSpace(diagnostics))
        {
            return $"To Full ratio: {ratioText}{Environment.NewLine}" +
                   $"Switch: {switchText}{Environment.NewLine}" +
                   "Diagnostics: unavailable.";
        }

        var firstLine = diagnostics
            .Split(_toFullDiagnosticsLineSeparators, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return $"To Full ratio: {ratioText}{Environment.NewLine}" +
                   $"Switch: {switchText}{Environment.NewLine}" +
                   "Diagnostics: unavailable.";
        }

        if (!NotchToFullDiagnosticLine.TryParse(firstLine, out var parsed))
        {
            return $"To Full ratio: {ratioText}{Environment.NewLine}" +
                   $"Switch: {switchText}{Environment.NewLine}" +
                   $"Raw: {firstLine}";
        }

        var ownersText = parsed.OwnerCadPadIds.Count == 0
            ? "-"
            : PadMatchTextFormatter.CompactList(parsed.OwnerCadPadIds);

        return $"To Full ratio: {ratioText}{Environment.NewLine}" +
               $"Switch: {switchText}{Environment.NewLine}" +
               $"Target: IC {parsed.IcIndex} / Diff idx {parsed.DiffIndex} / REG {parsed.RegularPadId}{Environment.NewLine}" +
               $"Area: ov={parsed.OverlapArea:0.######}, src={parsed.SourceArea:0.######}, blk={parsed.BlockedArea:0.######}, reach={parsed.ReachableArea:0.######}{Environment.NewLine}" +
               $"Owners: {parsed.OwnerCadPadIds.Count} ({ownersText}){Environment.NewLine}" +
               $"Owner share: {(string.IsNullOrWhiteSpace(parsed.OwnerShareText) ? "-" : parsed.OwnerShareText)}{Environment.NewLine}" +
               $"Boundary: {ToYesNo(parsed.IsBoundary)}, Candidate: {ToYesNo(parsed.IsCandidate)}, Blockers: {parsed.BlockerCount}{Environment.NewLine}" +
               $"Applied: {ToYesNo(parsed.IsToFull)}{Environment.NewLine}" +
               $"Rule: {ResolveToFullReasonText(parsed.RuleCode, parsed.IsBoundary, parsed.IsToFull)}" +
               (string.IsNullOrWhiteSpace(parsed.RuleCode) ? string.Empty : $" ({parsed.RuleCode})");
    }

    internal static string ResolveToFullReasonText(string reasonCode, bool isBoundary, bool isToFullApplied)
    {
        return NotchToFullRuleText.ResolveReasonText(
            reasonCode,
            isToFullApplied,
            isBoundary);
    }

    internal static string ToYesNo(bool value)
    {
        return value ? "Yes" : "No";
    }

    internal static IReadOnlyList<PadInspectorRuleTraceEntry> BuildDeferredRuleTracePlaceholder()
    {
        return
        [
            new PadInspectorRuleTraceEntry(
                Rule: "Computing",
                Outcome: "Queued",
                Detail: "Detailed trace is loading in background.")
        ];
    }
}
