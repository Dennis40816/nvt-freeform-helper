// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Assigns output diff indices and records rejected duplicate sources.</summary>
public sealed partial class CadOutputFwDiffIndexAssignmentService
{
    private const double CsvLocalRepairAutoApplyMinConfidence = 0.80;

    /// <summary>Checks whether a CSV-constrained repair has confidence of at least 0.8, changes the current assignment and has no manual override.</summary>
    /// <param name="decision">The assignment evidence. A missing suggestion or confidence prevents automatic repair; an unassigned pad may be repaired.</param>
    /// <param name="overrides">Manual diff assignments keyed by CAD pad ID. An empty map leaves all pads eligible.</param>
    /// <returns>Whether the repair meets these conditions. Conflicts with other pads are checked by <see cref="SelectRepairs"/>.</returns>
    public static bool ShouldAutoApply(
        CadOutputFwDiffAssignmentDecision decision,
        IReadOnlyDictionary<int, int> overrides)
    {
        if (decision.Mode != CadOutputFwDiffAssignmentMode.CsvConstrained ||
            decision.RepairSuggestionDiffIndex is null ||
            !decision.Confidence.HasValue ||
            decision.Confidence.Value < CsvLocalRepairAutoApplyMinConfidence)
        {
            return false;
        }

        if (decision.CurrentPrimaryDiffIndex.HasValue &&
            decision.CurrentPrimaryDiffIndex.Value == decision.RepairSuggestionDiffIndex.Value)
        {
            return false;
        }

        return !overrides.ContainsKey(decision.CadPadId);
    }

    /// <summary>Applies eligible repair suggestions in ascending input order, skipping diff indices held by another pad in the same IC.</summary>
    /// <param name="decisions">Assignment evidence keyed by CAD pad ID, processed by its zero-based ordered CAD index.</param>
    /// <param name="overrides">Manual diff assignments keyed by CAD pad ID. These pads are left unchanged; an empty map protects none.</param>
    /// <param name="diffIndexByCadId">The current zero-based per-IC diff indices keyed by CAD pad ID. Accepted repairs update this map in place.</param>
    /// <param name="icIndexByCadId">Zero-based IC indices keyed by CAD pad ID. Pads absent from this map are omitted from conflict checks.</param>
    /// <returns>The stable CAD pad IDs changed, in repair order. Empty when no repair is applied.</returns>
    public static List<int> SelectRepairs(
        IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> decisions,
        IReadOnlyDictionary<int, int> overrides,
        Dictionary<int, int> diffIndexByCadId,
        IReadOnlyDictionary<int, int> icIndexByCadId)
    {
        var appliedCadIds = new List<int>();
        foreach (var decision in decisions.Values.OrderBy(static row => row.OrderedCadIndex))
        {
            if (!ShouldAutoApply(decision, overrides))
            {
                continue;
            }

            var targetDiff = decision.RepairSuggestionDiffIndex!.Value;
            var held = BuildHeldDiffLookup(diffIndexByCadId, icIndexByCadId);
            if (IsHeldByAnotherPad(decision.CadPadId, targetDiff, icIndexByCadId, held))
            {
                continue;
            }

            diffIndexByCadId[decision.CadPadId] = targetDiff;
            appliedCadIds.Add(decision.CadPadId);
        }

        return appliedCadIds;
    }

    /// <summary>Keeps one assignment per IC and diff index, preferring manual assignments, then greater seed coverage, then lower CAD IDs. Null coverage counts as zero; a null grid omits row details.</summary>
    public static CadOutputFwDiffIndexAssignmentResult ResolveConflicts(
        CadOutputFwDiffIndexAssignmentResult result,
        IReadOnlyList<CadPad> pads,
        RegularGrid? grid,
        IReadOnlyDictionary<int, int>? manualOverrides,
        IReadOnlyDictionary<int, int?> strictDiffByCadId,
        IReadOnlyDictionary<int, double>? seedRegularCoverageByCadId)
    {
        var losers = result.AssignedIndexByCadId
            .GroupBy(pair => (IcIndex: result.CadIcIndexByCadId[pair.Key], DiffIndex: pair.Value))
            .Where(static group => group.Count() > 1)
            .SelectMany(group => group
                .OrderByDescending(pair => IsManualAssignment(pair.Key, pair.Value, manualOverrides))
                .ThenByDescending(pair => seedRegularCoverageByCadId?.GetValueOrDefault(pair.Key) ?? 0)
                .ThenBy(static pair => pair.Key)
                .Skip(1))
            .OrderBy(static pair => pair.Key)
            .ToArray();
        if (losers.Length == 0)
        {
            return result;
        }

        var assigned = new Dictionary<int, int>(result.AssignedIndexByCadId);
        var padsById = pads.DistinctBy(static pad => pad.Id).ToDictionary(static pad => pad.Id);
        var samples = new List<string>(5);
        var losingOverrideMismatchCount = 0;
        foreach (var (cadPadId, diffIndex) in losers)
        {
            assigned.Remove(cadPadId);
            if (IsManualAssignment(cadPadId, diffIndex, manualOverrides))
            {
                if (strictDiffByCadId.TryGetValue(cadPadId, out var seedDiff) && seedDiff.HasValue && seedDiff.Value != diffIndex)
                {
                    losingOverrideMismatchCount++;
                }
            }

            if (samples.Count < 5)
            {
                var row = grid is null ? "?" : DxfIndexAssigner.ResolveGridCell(grid, padsById[cadPadId].Centroid).Row.ToString(System.Globalization.CultureInfo.InvariantCulture);
                samples.Add($"IC{result.CadIcIndexByCadId[cadPadId] + 1}/R{row}: CAD {cadPadId} -> diff {diffIndex}");
            }
        }

        return result with
        {
            AssignedIndexByCadId = new CadOutputFwDiffIndexMap(assigned, losers.Select(pair =>
                new CadOutputFwDiffConflict(pair.Key, result.CadIcIndexByCadId[pair.Key], pair.Value))),
            OverrideAssignedCount = assigned.Count(pair => IsManualAssignment(pair.Key, pair.Value, manualOverrides)),
            OverrideMismatchCount = result.OverrideMismatchCount - losingOverrideMismatchCount,
            AutoAssignedCount = assigned.Count(pair => !IsManualAssignment(pair.Key, pair.Value, manualOverrides)),
            AutoConflictCount = losers.Length,
            ConflictSamples = samples,
            Conflicts = losers.Select(pair => new CadOutputFwDiffConflict(pair.Key, result.CadIcIndexByCadId[pair.Key], pair.Value)).ToArray(),
        };
    }

    /// <summary>Copies decisions and marks the listed existing CAD IDs as automatically repaired.</summary>
    public static Dictionary<int, CadOutputFwDiffAssignmentDecision> MarkAutoRepaired(
        IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> decisions,
        IReadOnlyList<int> cadPadIds)
    {
        var marked = decisions.ToDictionary(static pair => pair.Key, static pair => pair.Value);
        foreach (var cadId in cadPadIds)
        {
            if (marked.TryGetValue(cadId, out var decision))
            {
                marked[cadId] = decision with
                {
                    DecisionSource = CadOutputFwDiffAssignmentDecisionSource.AutoRepaired,
                };
            }
        }

        return marked;
    }

    /// <summary>Returns CAD IDs marked automatically repaired that still have an output assignment.</summary>
    public static int[] SelectAssignedAutoRepairedCadPadIds(
        IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> decisions,
        IReadOnlyDictionary<int, int> assignedDiffByCadId) =>
        decisions
            .Where(pair => pair.Value.DecisionSource == CadOutputFwDiffAssignmentDecisionSource.AutoRepaired
                && assignedDiffByCadId.ContainsKey(pair.Key))
            .Select(static pair => pair.Key)
            .ToArray();

    /// <summary>
    /// Drop held repair suggestions in ICs with conflicts, or in every IC for StrictUnique mode.
    /// </summary>
    public static IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> DropHeldRepairSuggestions(
        IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> decisions,
        IReadOnlyDictionary<int, int> assignedDiffByCadId,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlyList<CadOutputFwDiffConflict> conflicts,
        CadOutputFwDiffAutoMode autoMode)
    {
        if (conflicts.Count == 0 && autoMode != CadOutputFwDiffAutoMode.StrictUnique)
        {
            return decisions;
        }

        var conflictIcs = conflicts.Select(static conflict => conflict.IcIndex).ToHashSet();
        var held = BuildHeldDiffLookup(assignedDiffByCadId, cadIcIndexByCadId);
        return decisions.ToDictionary(
            static pair => pair.Key,
            pair => cadIcIndexByCadId.TryGetValue(pair.Key, out var icIndex) &&
                (autoMode == CadOutputFwDiffAutoMode.StrictUnique || conflictIcs.Contains(icIndex)) &&
                IsHeldByAnotherPad(pair.Key, pair.Value.RepairSuggestionDiffIndex, cadIcIndexByCadId, held)
                    ? pair.Value with { RepairSuggestionDiffIndex = null }
                    : pair.Value);
    }

    internal static ILookup<(int IcIndex, int DiffIndex), int> BuildHeldDiffLookup(
        IReadOnlyDictionary<int, int> assignedDiffByCadId,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId) =>
        assignedDiffByCadId.Where(pair => cadIcIndexByCadId.ContainsKey(pair.Key))
            .ToLookup(pair => (IcIndex: cadIcIndexByCadId[pair.Key], DiffIndex: pair.Value), static pair => pair.Key);

    internal static bool IsHeldByAnotherPad(
        int cadPadId,
        int? diffIndex,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        ILookup<(int IcIndex, int DiffIndex), int>? held) =>
        diffIndex is int diff && held is not null &&
        cadIcIndexByCadId.TryGetValue(cadPadId, out var icIndex) &&
        held[(icIndex, diff)].Any(holder => holder != cadPadId);

    private static bool IsManualAssignment(int cadPadId, int diffIndex, IReadOnlyDictionary<int, int>? manualOverrides) =>
        manualOverrides is not null && manualOverrides.TryGetValue(cadPadId, out var manualDiff) && manualDiff == diffIndex;
}
