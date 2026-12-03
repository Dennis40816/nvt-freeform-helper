// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.ObjectModel;

namespace FreeformHelper.Application.Services;

/// <summary>An output assignment rejected because another source kept its channel.</summary>
/// <param name="CadPadId">The rejected CAD pad ID.</param>
/// <param name="IcIndex">The zero-based IC index of the rejection.</param>
/// <param name="DiffIndex">The zero-based diff index within that IC.</param>
public sealed record CadOutputFwDiffConflict(int CadPadId, int IcIndex, int DiffIndex);

/// <summary>
/// An immutable output map carrying the assignment service's rejected sources.
/// Keep this map when taking generation snapshots so missing entries retain their reason.
/// </summary>
public sealed class CadOutputFwDiffIndexMap : ReadOnlyDictionary<int, int>
{
    private readonly HashSet<(int CadPadId, int IcIndex)> _rejectedSources;
    private readonly Dictionary<int, CadOutputFwDiffConflict> _conflictByCadId;

    /// <summary>Copies accepted output assignments and rejected sources into a read-only map.</summary>
    public CadOutputFwDiffIndexMap(
        IReadOnlyDictionary<int, int> assignments,
        IEnumerable<CadOutputFwDiffConflict> conflicts)
        : base(new Dictionary<int, int>(assignments))
    {
        Conflicts = Array.AsReadOnly(conflicts.ToArray());
        _rejectedSources = Conflicts.Select(static conflict => (conflict.CadPadId, conflict.IcIndex)).ToHashSet();
        _conflictByCadId = Conflicts.DistinctBy(static conflict => conflict.CadPadId)
            .ToDictionary(static conflict => conflict.CadPadId);
    }

    /// <summary>Rejected assignments retained for generation diagnostics.</summary>
    public IReadOnlyList<CadOutputFwDiffConflict> Conflicts { get; }

    /// <summary>Returns whether this map rejected the CAD source in the specified zero-based IC. Null or ordinary maps have no rejection metadata.</summary>
    public static bool IsRejectedSource(IReadOnlyDictionary<int, int>? map, int cadPadId, int icIndex) =>
        map is CadOutputFwDiffIndexMap assignmentMap && assignmentMap._rejectedSources.Contains((cadPadId, icIndex));

    /// <summary>Finds the assigned diff index, or the rejected original index when queried from a different IC. Returns false for a missing or locally rejected source; null maps contain no source.</summary>
    public static bool TryGetSourceDiff(IReadOnlyDictionary<int, int>? map, int cadPadId, int icIndex, out int diffIndex)
    {
        if (map is not null && map.TryGetValue(cadPadId, out diffIndex))
        {
            return true;
        }

        // A rejection is local to its IC. Other ICs retain the original output mapping.
        if (map is CadOutputFwDiffIndexMap assignmentMap &&
            assignmentMap._conflictByCadId.TryGetValue(cadPadId, out var conflict) && conflict.IcIndex != icIndex)
        {
            diffIndex = conflict.DiffIndex;
            return true;
        }

        diffIndex = default;
        return false;
    }
}
