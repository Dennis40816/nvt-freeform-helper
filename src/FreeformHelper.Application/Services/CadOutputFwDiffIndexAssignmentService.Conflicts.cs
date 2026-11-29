// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class CadOutputFwDiffIndexAssignmentService
{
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

    /// <summary>
    /// A loser leaves its diff free of its own claim but held by the winner, and the decisions are then
    /// computed again. In an IC with a conflict, drop every repair suggestion that names a diff another pad holds.
    /// </summary>
    public static IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> DropHeldRepairSuggestions(
        IReadOnlyDictionary<int, CadOutputFwDiffAssignmentDecision> decisions,
        IReadOnlyDictionary<int, int> assignedDiffByCadId,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlyList<CadOutputFwDiffConflict> conflicts)
    {
        if (conflicts.Count == 0)
        {
            return decisions;
        }

        var conflictIcs = conflicts.Select(static conflict => conflict.IcIndex).ToHashSet();
        var held = assignedDiffByCadId.ToLookup(pair => (IcIndex: cadIcIndexByCadId[pair.Key], DiffIndex: pair.Value),
            static pair => pair.Key);
        return decisions.ToDictionary(
            static pair => pair.Key,
            pair => pair.Value.RepairSuggestionDiffIndex is int suggestion &&
                cadIcIndexByCadId.TryGetValue(pair.Key, out var icIndex) && conflictIcs.Contains(icIndex) &&
                held[(icIndex, suggestion)].Any(holder => holder != pair.Key)
                    ? pair.Value with { RepairSuggestionDiffIndex = null }
                    : pair.Value);
    }

    private static bool IsManualAssignment(int cadPadId, int diffIndex, IReadOnlyDictionary<int, int>? manualOverrides) =>
        manualOverrides is not null && manualOverrides.TryGetValue(cadPadId, out var manualDiff) && manualDiff == diffIndex;
}
