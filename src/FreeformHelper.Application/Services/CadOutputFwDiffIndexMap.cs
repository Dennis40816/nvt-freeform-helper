// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.ObjectModel;

namespace FreeformHelper.Application.Services;

public sealed record CadOutputFwDiffConflict(int CadPadId, int IcIndex, int DiffIndex);

/// <summary>
/// An immutable output map carrying the assignment service's rejected sources.
/// Keep this map when taking generation snapshots so missing entries retain their reason.
/// </summary>
public sealed class CadOutputFwDiffIndexMap : ReadOnlyDictionary<int, int>
{
    private readonly HashSet<(int CadPadId, int IcIndex)> _rejectedSources;
    private readonly Dictionary<int, CadOutputFwDiffConflict> _conflictByCadId;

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

    public IReadOnlyList<CadOutputFwDiffConflict> Conflicts { get; }

    public static bool IsRejectedSource(IReadOnlyDictionary<int, int>? map, int cadPadId, int icIndex) =>
        map is CadOutputFwDiffIndexMap assignmentMap && assignmentMap._rejectedSources.Contains((cadPadId, icIndex));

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
