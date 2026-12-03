using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class CadOutputFwDiffIndexAssignmentService
{
    /// <summary>Counts supplied pads whose IDs have no output assignment.</summary>
    public static int CountUnassigned(IReadOnlyList<CadPad> pads, IReadOnlyDictionary<int, int> assignedByCadId) =>
        pads.Count(pad => !assignedByCadId.ContainsKey(pad.Id));

    /// <summary>Assigns zero-based output diff indices from manual overrides and strict seeds. A null grid uses the grid-free path; null overrides or coverage supply none. Deferring leaves duplicate resolution to the caller.</summary>
    public static CadOutputFwDiffIndexAssignmentResult Assign(
        IReadOnlyList<CadPad> orderedPads,
        RegularGrid? grid,
        GridSettings gridSettings,
        CadOutputFwDiffAutoMode autoMode,
        IReadOnlyDictionary<int, int?> strictDiffByCadId,
        IReadOnlyDictionary<int, int>? manualOverrides = null,
        IReadOnlyDictionary<int, double>? seedRegularCoverageByCadId = null,
        bool deferConflictResolution = false)
    {
        ArgumentNullException.ThrowIfNull(orderedPads);
        ArgumentNullException.ThrowIfNull(gridSettings);
        ArgumentNullException.ThrowIfNull(strictDiffByCadId);

        var assignedByCadId = new Dictionary<int, int>(orderedPads.Count);
        var cadIcIndexByCadId = new Dictionary<int, int>(orderedPads.Count);
        var conflictSamples = new List<string>(5);
        var unmatchedSamples = new List<string>(5);

        if (orderedPads.Count == 0)
        {
            return new CadOutputFwDiffIndexAssignmentResult(
                assignedByCadId,
                cadIcIndexByCadId,
                Array.Empty<int>(),
                conflictSamples,
                unmatchedSamples,
                OverrideAssignedCount: 0,
                AutoAssignedCount: 0,
                AutoConflictCount: 0,
                AutoUnmatchedCount: 0,
                DuplicateOverrides: 0,
                InvalidOverrides: 0,
                OverrideMismatchCount: 0,
                SequenceAdjustedCount: 0,
                AnchorAppliedCount: 0,
                AnchorIgnoredCount: 0,
                RowSequenceAppliedCount: 0,
                RowSequenceFallbackCount: 0);
        }

        if (grid is null || grid.Rows <= 0 || grid.Cols <= 0)
        {
            var result = AssignWithoutGrid(
                orderedPads,
                autoMode,
                strictDiffByCadId,
                manualOverrides,
                assignedByCadId,
                cadIcIndexByCadId,
                conflictSamples,
                unmatchedSamples);
            return deferConflictResolution ? result : ResolveConflicts(result, orderedPads, null, manualOverrides, strictDiffByCadId, seedRegularCoverageByCadId);
        }

        var gridResult = AssignWithGridDirect(
            orderedPads,
            grid,
            gridSettings,
            autoMode,
            strictDiffByCadId,
            manualOverrides,
            assignedByCadId,
            cadIcIndexByCadId,
            conflictSamples,
            unmatchedSamples);
        return deferConflictResolution ? gridResult : ResolveConflicts(gridResult, orderedPads, grid, manualOverrides, strictDiffByCadId, seedRegularCoverageByCadId);
    }

    private static CadOutputFwDiffIndexAssignmentResult AssignWithGridDirect(
        IReadOnlyList<CadPad> orderedPads,
        RegularGrid grid,
        GridSettings gridSettings,
        CadOutputFwDiffAutoMode autoMode,
        IReadOnlyDictionary<int, int?> strictDiffByCadId,
        IReadOnlyDictionary<int, int>? manualOverrides,
        Dictionary<int, int> assignedByCadId,
        Dictionary<int, int> cadIcIndexByCadId,
        List<string> conflictSamples,
        List<string> unmatchedSamples)
    {
        var perIcCols = GridIcChannelAllocationService.ResolvePerIcColumns(gridSettings, grid.Cols);
        var rowGroupsByIc = BuildRowGroups(orderedPads, grid, perIcCols, cadIcIndexByCadId);
        var overrideAssignedCount = 0;
        var autoAssignedCount = 0;
        var autoConflictCount = 0;
        var autoUnmatchedCount = 0;
        var duplicateOverrides = 0;
        var invalidOverrides = 0;
        var overrideMismatchCount = 0;

        foreach (var icEntry in rowGroupsByIc.OrderBy(pair => pair.Key))
        {
            var icIndex = icEntry.Key;
            var usedDiffs = new HashSet<int>();

            ApplyOverridesForIc(
                icEntry.Value, manualOverrides, strictDiffByCadId, assignedByCadId, usedDiffs,
                ref overrideAssignedCount, ref duplicateOverrides, ref invalidOverrides, ref overrideMismatchCount);

            AssignAutoForIc(
                icIndex, icEntry.Value, autoMode, strictDiffByCadId, assignedByCadId, usedDiffs, conflictSamples, unmatchedSamples,
                ref autoAssignedCount, ref autoConflictCount, ref autoUnmatchedCount);
        }

        return new CadOutputFwDiffIndexAssignmentResult(
            assignedByCadId,
            cadIcIndexByCadId,
            Array.Empty<int>(),
            conflictSamples,
            unmatchedSamples,
            overrideAssignedCount,
            autoAssignedCount,
            autoConflictCount,
            autoUnmatchedCount,
            duplicateOverrides,
            invalidOverrides,
            overrideMismatchCount,
            SequenceAdjustedCount: 0,
            AnchorAppliedCount: 0,
            AnchorIgnoredCount: 0,
            RowSequenceAppliedCount: 0,
            RowSequenceFallbackCount: 0);
    }

    private static void ApplyOverridesForIc(
        List<RowGroup> rowGroups,
        IReadOnlyDictionary<int, int>? manualOverrides,
        IReadOnlyDictionary<int, int?> strictDiffByCadId,
        Dictionary<int, int> assignedByCadId,
        HashSet<int> usedDiffs,
        ref int overrideAssignedCount,
        ref int duplicateOverrides,
        ref int invalidOverrides,
        ref int overrideMismatchCount)
    {
        foreach (var rowGroup in rowGroups)
        {
            foreach (var pad in rowGroup.Pads)
            {
                if (manualOverrides is null ||
                    !manualOverrides.TryGetValue(pad.Id, out var overrideIndex))
                {
                    continue;
                }

                if (overrideIndex < 0)
                {
                    invalidOverrides++;
                    continue;
                }

                if (!usedDiffs.Add(overrideIndex))
                {
                    duplicateOverrides++;
                    continue;
                }

                assignedByCadId[pad.Id] = overrideIndex;
                overrideAssignedCount++;
                if (strictDiffByCadId.TryGetValue(pad.Id, out var strictDiff) &&
                    strictDiff.HasValue &&
                    strictDiff.Value != overrideIndex)
                {
                    overrideMismatchCount++;
                }
            }
        }
    }

    private static void AssignAutoForIc(
        int icIndex,
        List<RowGroup> rowGroups,
        CadOutputFwDiffAutoMode autoMode,
        IReadOnlyDictionary<int, int?> strictDiffByCadId,
        Dictionary<int, int> assignedByCadId,
        HashSet<int> usedDiffs,
        List<string> conflictSamples,
        List<string> unmatchedSamples,
        ref int autoAssignedCount,
        ref int autoConflictCount,
        ref int autoUnmatchedCount)
    {
        foreach (var rowGroup in rowGroups)
        {
            foreach (var pad in rowGroup.Pads)
            {
                if (assignedByCadId.ContainsKey(pad.Id))
                {
                    continue;
                }

                if (!strictDiffByCadId.TryGetValue(pad.Id, out var strictDiff) || !strictDiff.HasValue)
                {
                    autoUnmatchedCount++;
                    if (unmatchedSamples.Count < 5)
                    {
                        unmatchedSamples.Add($"IC{icIndex + 1}/R{rowGroup.RowIndex}: CAD {pad.Id}");
                    }

                    continue;
                }

                var targetIndex = strictDiff.Value;
                if (autoMode == CadOutputFwDiffAutoMode.StrictUnique && !usedDiffs.Add(targetIndex))
                {
                    autoConflictCount++;
                    if (conflictSamples.Count < 5)
                    {
                        conflictSamples.Add($"IC{icIndex + 1}/R{rowGroup.RowIndex}: CAD {pad.Id} -> diff {targetIndex}");
                    }

                    continue;
                }

                assignedByCadId[pad.Id] = targetIndex;
                autoAssignedCount++;
            }
        }
    }
}

/// <summary>Output assignments and diagnostic counts for one assignment pass.</summary>
/// <param name="AssignedIndexByCadId">Zero-based per-IC output diff indices keyed by CAD pad ID.</param>
/// <param name="CadIcIndexByCadId">Zero-based IC indices keyed by CAD pad ID.</param>
/// <param name="SequenceAdjustedCadIds">CAD IDs adjusted by sequence assignment; empty in the current assignment path.</param>
/// <param name="ConflictSamples">A limited set of readable conflict details.</param>
/// <param name="UnmatchedSamples">A limited set of readable unmatched-pad details.</param>
/// <param name="OverrideAssignedCount">Accepted manual assignments.</param>
/// <param name="AutoAssignedCount">Accepted automatic assignments.</param>
/// <param name="AutoConflictCount">Automatic conflicts, or rejected assignments after conflict resolution.</param>
/// <param name="AutoUnmatchedCount">Pads without a usable strict seed.</param>
/// <param name="DuplicateOverrides">Manual overrides that reused an already held index.</param>
/// <param name="InvalidOverrides">Manual overrides with negative indices.</param>
/// <param name="OverrideMismatchCount">Accepted overrides that differ from a present strict seed.</param>
/// <param name="SequenceAdjustedCount">Sequence adjustment count; zero in the current assignment path.</param>
/// <param name="AnchorAppliedCount">Applied anchor count; zero in the current assignment path.</param>
/// <param name="AnchorIgnoredCount">Ignored anchor count; zero in the current assignment path.</param>
/// <param name="RowSequenceAppliedCount">Applied row sequence count; zero in the current assignment path.</param>
/// <param name="RowSequenceFallbackCount">Fallback row sequence count; zero in the current assignment path.</param>
public sealed record CadOutputFwDiffIndexAssignmentResult(
    IReadOnlyDictionary<int, int> AssignedIndexByCadId,
    IReadOnlyDictionary<int, int> CadIcIndexByCadId,
    IReadOnlyList<int> SequenceAdjustedCadIds,
    IReadOnlyList<string> ConflictSamples,
    IReadOnlyList<string> UnmatchedSamples,
    int OverrideAssignedCount,
    int AutoAssignedCount,
    int AutoConflictCount,
    int AutoUnmatchedCount,
    int DuplicateOverrides,
    int InvalidOverrides,
    int OverrideMismatchCount,
    int SequenceAdjustedCount,
    int AnchorAppliedCount,
    int AnchorIgnoredCount,
    int RowSequenceAppliedCount,
    int RowSequenceFallbackCount)
{
    /// <summary>Assignments rejected because another CAD pad kept the same IC and diff index; empty when none were rejected.</summary>
    public IReadOnlyList<CadOutputFwDiffConflict> Conflicts { get; init; } = Array.Empty<CadOutputFwDiffConflict>();

    /// <summary>CAD pad IDs projected from the rejected assignments.</summary>
    public IReadOnlyList<int> ConflictCadPadIds => Conflicts.Select(static conflict => conflict.CadPadId).ToArray();
}
