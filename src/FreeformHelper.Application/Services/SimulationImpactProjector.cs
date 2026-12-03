// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;

namespace FreeformHelper.Application.Services;

/// <summary>Projects simulation actions into per-pad impact details for display.</summary>
public static class SimulationImpactProjector
{
    private const double SignificantDeltaEpsilon = 1e-9;

    /// <summary>Returns the signed signal change as a percentage of the Before value. Returns null when the Before value is within the zero tolerance.</summary>
    public static double? CalculatePercentChange(double beforeValue, double afterValue) =>
        Math.Abs(beforeValue) <= SignificantDeltaEpsilon
            ? (double?)null
            : ((afterValue - beforeValue) / beforeValue) * 100d;

    /// <summary>Groups source and target action details by stable regular pad ID, using zero-based IC and per-IC diff keys. Sorts impacts by descending absolute signal change, then role text.</summary>
    public static Dictionary<int, IReadOnlyList<NotchApplySimulationImpactItemViewModel>> BuildIndex(
        IReadOnlyList<NotchApplySimulationAction> actions,
        IReadOnlyDictionary<(int IcIndex, int DiffIndex), int[]> regularPadIdsByIcDiff)
    {
        var indexed = new Dictionary<int, List<(double SortKey, NotchApplySimulationImpactItemViewModel Item)>>();
        foreach (var action in actions)
        {
            var sourceRowsText = BuildSourceRowsText(action.SourceRowNumbers);
            var sourceCadText = FormatCadPadId(action.CadPadId);
            var sourceDelta = action.SourceAfterValue - action.SourceBeforeValue;
            if (Math.Abs(sourceDelta) > SignificantDeltaEpsilon)
            {
                var sourceImpact = new NotchApplySimulationImpactItemViewModel(
                    "Anchor retain",
                    $"FW Diff Idx {action.AnchorDiffIndex} keeps {action.SourceRetainedPercent}%",
                    $"Total {action.CombinePercent}% · CAD {sourceCadText}",
                    sourceDelta.ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture),
                    sourceRowsText);
                AppendImpactForDiff(
                    action.IcIndex,
                    action.AnchorDiffIndex,
                    Math.Abs(sourceDelta),
                    sourceImpact,
                    indexed, regularPadIdsByIcDiff);
            }

            foreach (var leg in action.Legs)
            {
                var targetImpact = new NotchApplySimulationImpactItemViewModel(
                    "Target receive",
                    $"From FW Diff Idx {action.AnchorDiffIndex} at {leg.RatioPercent}%",
                    $"CAD {sourceCadText} · anchor REG {action.RegularPadId}",
                    leg.DeltaValue.ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture),
                    sourceRowsText);
                AppendImpactForDiff(
                    action.IcIndex,
                    leg.TargetDiffIndex,
                    Math.Abs(leg.DeltaValue),
                    targetImpact,
                    indexed, regularPadIdsByIcDiff);
            }
        }

        var finalized = new Dictionary<int, IReadOnlyList<NotchApplySimulationImpactItemViewModel>>(indexed.Count);
        foreach (var (regularPadId, impacts) in indexed)
        {
            finalized[regularPadId] = impacts
                .OrderByDescending(static item => item.SortKey)
                .ThenBy(static item => item.Item.RoleText, StringComparer.Ordinal)
                .Select(static item => item.Item)
                .ToArray();
        }

        return finalized;
    }

    private static void AppendImpactForDiff(
        int icIndex,
        int diffIndex,
        double sortKey,
        NotchApplySimulationImpactItemViewModel impact,
        Dictionary<int, List<(double SortKey, NotchApplySimulationImpactItemViewModel Item)>> indexed,
        IReadOnlyDictionary<(int IcIndex, int DiffIndex), int[]> regularPadIdsByIcDiff)
    {
        if (!regularPadIdsByIcDiff.TryGetValue((icIndex, diffIndex), out var regularPadIds))
        {
            return;
        }

        foreach (var regularPadId in regularPadIds)
        {
            if (!indexed.TryGetValue(regularPadId, out var impacts))
            {
                impacts = new List<(double SortKey, NotchApplySimulationImpactItemViewModel Item)>();
                indexed[regularPadId] = impacts;
            }

            impacts.Add((sortKey, impact));
        }
    }

    /// <summary>Formats supplied source row numbers with hash prefixes, preserving their values and order. An empty list displays a dash.</summary>
    public static string BuildSourceRowsText(IReadOnlyList<int> sourceRowNumbers)
    {
        if (sourceRowNumbers.Count == 0)
        {
            return "Rows: -";
        }

        return "Rows: #" + string.Join(", #", sourceRowNumbers);
    }

    /// <summary>Formats a stable CAD pad ID using invariant text, or a dash for null.</summary>
    public static string FormatCadPadId(int? cadPadId)
    {
        return cadPadId.HasValue
            ? cadPadId.Value.ToString(CultureInfo.InvariantCulture)
            : "-";
    }
}
