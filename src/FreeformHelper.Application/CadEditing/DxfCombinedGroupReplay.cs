// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.CadEditing;

/// <summary>Replays saved merged groups in stable group-id order without recomputing their geometry.</summary>
public static class DxfCombinedGroupReplay
{
    /// <summary>Validates saved outputs and updates membership and allocators for accepted groups.</summary>
    public static DxfCombinedGroupReplayOutcome Apply(
        CadPadSet cad, CombinedCadState combined, IReadOnlyList<DxfCombinedGroupDefinition> groups,
        Action<DxfCombinedGroupReplayWarning> logWarning)
    {
        var pads = cad.Pads.ToList();
        var ids = pads.Select(static pad => pad.Id).ToHashSet();
        var replay = new DxfCombinedGroupReplayOutcome(cad);
        if (groups.Count == 0)
        {
            return replay;
        }

        var maxGroupId = 0;
        var nextPadId = combined.NextPadId;
        foreach (var entry in groups.Select(static (group, index) => (Group: group, Index: index))
            .OrderBy(static entry => entry.Group.GroupId))
        {
            var group = entry.Group;
            maxGroupId = Math.Max(maxGroupId, group.GroupId);
            if (group.SourceCadIds.Count == 0 || group.OutputPads.Count == 0)
            {
                replay.SkippedGroupIndexes.Add(entry.Index);
                continue;
            }

            var sourceIds = group.SourceCadIds.Distinct().OrderBy(static id => id).ToList();
            if (sourceIds.Any(id => !ids.Contains(id)))
            {
                logWarning(new(group.GroupId,
                    "DXF edit replay skipped merged group {0}: source pad missing in baseline."));
                replay.SkippedGroupIndexes.Add(entry.Index);
                continue;
            }

            if (!TryBuildOutputs(group, ids, ref nextPadId, logWarning, out var outputs))
            {
                replay.SkippedGroupIndexes.Add(entry.Index);
                continue;
            }

            var groupId = group.GroupId > 0 ? group.GroupId : combined.NextGroupId++;
            pads.AddRange(outputs);
            combined.Groups[groupId] = new CombinedCadGroupState(sourceIds, outputs.Select(static pad => pad.Id).ToList());
            foreach (var output in outputs)
            {
                combined.GroupIdByOutputCadId[output.Id] = groupId;
            }

            foreach (var sourceId in sourceIds)
            {
                replay.CombinedSourceCadIds.Add(sourceId);
                combined.GroupIdBySourceCadId[sourceId] = groupId;
            }

            maxGroupId = Math.Max(maxGroupId, groupId);
        }

        combined.NextGroupId = Math.Max(combined.NextGroupId, maxGroupId + 1);
        combined.NextPadId = nextPadId;
        replay.Cad = new CadPadSet(pads);
        return replay;
    }

    private static bool TryBuildOutputs(
        DxfCombinedGroupDefinition group, HashSet<int> ids, ref int nextPadId,
        Action<DxfCombinedGroupReplayWarning> logWarning, out List<CadPad> outputs)
    {
        outputs = new List<CadPad>(group.OutputPads.Count);
        foreach (var snapshot in group.OutputPads)
        {
            if (!TryReadOutput(snapshot, group.GroupId, ids, logWarning, out var pad))
            {
                foreach (var accepted in outputs)
                {
                    ids.Remove(accepted.Id);
                }

                // Keep the characterized allocator advance even when accepted outputs are rolled back.
                return false;
            }

            outputs.Add(pad);
            nextPadId = Math.Max(nextPadId, pad.Id + 1);
        }

        return outputs.Count > 0;
    }

    private static bool TryReadOutput(
        DxfCombinedPadDefinition snapshot, int groupId, HashSet<int> ids,
        Action<DxfCombinedGroupReplayWarning> logWarning, [NotNullWhen(true)] out CadPad? pad)
    {
        try
        {
            pad = new CadPad(snapshot.Id, snapshot.Name, snapshot.Layer, new Polygon2(snapshot.Vertices));
        }
        catch (ArgumentException ex)
        {
            logWarning(new(groupId,
                "DXF edit replay skipped merged group {0}: output pad snapshot invalid.", Exception: ex));
            pad = null;
            return false;
        }

        if (ids.Add(pad.Id))
        {
            return true;
        }

        logWarning(new(groupId, "DXF edit replay skipped merged group {0}: output pad id {1} conflicts.", pad.Id));
        return false;
    }
}

/// <summary>A saved group expressed without project-file or UI dependencies.</summary>
public sealed record DxfCombinedGroupDefinition(
    int GroupId, IReadOnlyList<int> SourceCadIds, IReadOnlyList<DxfCombinedPadDefinition> OutputPads);

/// <summary>Unvalidated saved output geometry; construction is deferred until its group is replayed.</summary>
public sealed record DxfCombinedPadDefinition(int Id, string Name, string Layer, IReadOnlyList<Point2> Vertices);

/// <summary>Accepted CAD and source ids, plus original input indexes of rejected groups.</summary>
public sealed class DxfCombinedGroupReplayOutcome(CadPadSet cad)
{
    /// <summary>The original pads plus outputs from accepted groups.</summary>
    public CadPadSet Cad { get; internal set; } = cad;

    /// <summary>Source pad IDs belonging to accepted groups; empty when no group was accepted.</summary>
    public HashSet<int> CombinedSourceCadIds { get; } = [];

    /// <summary>Zero-based positions in the input group list that were not replayed.</summary>
    public List<int> SkippedGroupIndexes { get; } = [];
}

/// <summary>A replay diagnostic, preserving the original log template, arguments and exception.</summary>
public sealed record DxfCombinedGroupReplayWarning(
    int GroupId, string MessageTemplate, int? OutputPadId = null, ArgumentException? Exception = null);
