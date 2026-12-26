using System.Globalization;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class CadOutputFwDiffIndexAssignmentService
{
    public static int CountUnassigned(IReadOnlyList<CadPad> pads, IReadOnlyDictionary<int, int> assignedByCadId) =>
        pads.Count(pad => !assignedByCadId.ContainsKey(pad.Id));

    /// <summary>Assigns firmware indices from ordered pads and their grid positions.</summary>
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
        var cadIcIndexByCadId = new Dictionary<int, int>();
        Dictionary<int, List<RowGroup>> rowsByIc = PrepareRows(orderedPads, grid, gridSettings, cadIcIndexByCadId);
        CadOutputFwDiffIndexAssignmentResult result = AssignGroups(
            rowsByIc, cadIcIndexByCadId, autoMode, strictDiffByCadId, manualOverrides);
        return deferConflictResolution
            ? result
            : ResolveConflicts(result, rowsByIc, manualOverrides, strictDiffByCadId, seedRegularCoverageByCadId);
    }

    /// <summary>Assigns prepared rows before any CSV repairs and conflict resolution.</summary>
    public static CadOutputFwDiffIndexAssignmentResult AssignGroups(
        Dictionary<int, List<RowGroup>> rowGroupsByIc,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        CadOutputFwDiffAutoMode autoMode,
        IReadOnlyDictionary<int, int?> strictDiffByCadId,
        IReadOnlyDictionary<int, int>? manualOverrides)
    {
        ArgumentNullException.ThrowIfNull(rowGroupsByIc);
        ArgumentNullException.ThrowIfNull(cadIcIndexByCadId);
        ArgumentNullException.ThrowIfNull(strictDiffByCadId);

        var assignedByCadId = new Dictionary<int, int>(cadIcIndexByCadId.Count);
        var conflictSamples = new List<string>(5);
        var unmatchedSamples = new List<string>(5);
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
            conflictSamples,
            unmatchedSamples,
            overrideAssignedCount,
            autoAssignedCount,
            autoConflictCount,
            autoUnmatchedCount,
            duplicateOverrides,
            invalidOverrides,
            overrideMismatchCount);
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
                        unmatchedSamples.Add($"IC{icIndex + 1}/R{rowGroup.RowIndex?.ToString(CultureInfo.CurrentCulture) ?? "?"}: CAD {pad.Id}");
                    }

                    continue;
                }

                var targetIndex = strictDiff.Value;
                if (autoMode == CadOutputFwDiffAutoMode.StrictUnique && !usedDiffs.Add(targetIndex))
                {
                    autoConflictCount++;
                    if (conflictSamples.Count < 5)
                    {
                        conflictSamples.Add($"IC{icIndex + 1}/R{rowGroup.RowIndex?.ToString(CultureInfo.CurrentCulture) ?? "?"}: CAD {pad.Id} -> diff {targetIndex}");
                    }

                    continue;
                }

                assignedByCadId[pad.Id] = targetIndex;
                autoAssignedCount++;
            }
        }
    }
}

public sealed record CadOutputFwDiffIndexAssignmentResult(
    IReadOnlyDictionary<int, int> AssignedIndexByCadId,
    IReadOnlyDictionary<int, int> CadIcIndexByCadId,
    IReadOnlyList<string> ConflictSamples,
    IReadOnlyList<string> UnmatchedSamples,
    int OverrideAssignedCount,
    int AutoAssignedCount,
    int AutoConflictCount,
    int AutoUnmatchedCount,
    int DuplicateOverrides,
    int InvalidOverrides,
    int OverrideMismatchCount)
{
    public IReadOnlyList<CadOutputFwDiffConflict> Conflicts { get; init; } = Array.Empty<CadOutputFwDiffConflict>();

    public IReadOnlyList<int> ConflictCadPadIds => Conflicts.Select(static conflict => conflict.CadPadId).ToArray();
}
