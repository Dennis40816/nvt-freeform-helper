// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Services.CadEditing;

internal sealed partial class CadEditWorkflow
{
    internal void CombineSelectedCadPads()
    {
        var sourcePads = ResolveCombineSources();
        if (sourcePads is null) return;
        var undoSnapshot = document.CaptureUndo();
        var previous = publication.Capture();
        var unionResult = Application.Services.CadPadUnionService.Union(sourcePads.Select(p => p.Polygon));
        if (unionResult.OuterPolygons.Count == 0)
        {
            effects.SetStatus("DXF merge: failed to build merged shape.");
            _editLogger.Warn(CultureInfo.InvariantCulture, "DXF merge failed: union output empty.");
            return;
        }

        var combinedPads = AcceptCombinedPads(sourcePads, unionResult.OuterPolygons);

        publication.Relayered(previous);
        publication.Combined(previous);
        publication.Hidden(previous);
        document.InvalidateFilteredCad();
        RefreshAfterVisibilityEdit();

        effects.SetStatus($"DXF merge: merged {sourcePads.Count} pads into {combinedPads.Count}.");
        _editLogger.Info(CultureInfo.InvariantCulture, "DXF merge applied. source={0}, outputPads={1}, hiddenTotal={2}, combinedTotal={3}, holes={4}.",
            sourcePads.Count,
            combinedPads.Count,
            document.Edit.HiddenCadPadIds.Count,
            document.Combined.OutputCadIds.Count,
            unionResult.HolePathCount);
        effects.MarkUnsaved();
        effects.PushUndo(() => RestoreUndo(undoSnapshot), "DXF merge CAD pads");
    }

    private List<CadPad>? ResolveCombineSources()
    {
        if (!TryGetLoadedCad("DXF merge: import DXF first.", out var cad))
        {
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF merge skipped: no DXF loaded.");
            return null;
        }

        HashSet<int> selected = interaction.SelectedCadIds()
            .Where(id => !document.IsEffectivelyHidden(id))
            .ToHashSet();
        if (selected.Count < 2)
        {
            effects.SetStatus("DXF merge: select at least 2 CAD pads.");
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF merge skipped: less than 2 pads selected.");
            return null;
        }

        List<CadPad> sourcePads = cad.Pads.Where(pad => selected.Contains(pad.Id)).ToList();
        if (sourcePads.Count < 2)
        {
            effects.SetStatus("DXF merge: select at least 2 CAD output pads.");
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF merge skipped: less than 2 visible source pads.");
            return null;
        }

        if (sourcePads.Any(pad => layers.IsReferenceLayer(pad.Layer)) && sourcePads.Any(pad => !layers.IsReferenceLayer(pad.Layer)))
        {
            effects.SetStatus("DXF merge: reference pads cannot be merged with sensor pads.");
            return null;
        }

        return sourcePads;
    }

    internal void ClearCombinedCadPads()
    {
        if (document.Cad is null || document.Combined.OutputCadIds.Count == 0)
        {
            effects.SetStatus("DXF merge: no merged pad.");
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF merge clear skipped: no merged pads.");
            return;
        }

        var selectedGroupIds = interaction.SelectedCadIds()
            .Select(id => document.TryResolveCombinedGroupId(id, out var groupId) ? groupId : 0)
            .Where(static groupId => groupId > 0)
            .Distinct()
            .OrderBy(static groupId => groupId)
            .ToList();
        if (selectedGroupIds.Count == 0)
        {
            effects.SetStatus("DXF merge: select merged CAD pads first.");
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF merge clear skipped: no merged CAD pad selected.");
            return;
        }

        RestorePads([], selectedGroupIds, "DXF clear selected merged CAD pads", "DXF merge: cleared selected groups");
    }

    private List<CadPad> AcceptCombinedPads(List<CadPad> sourcePads, IReadOnlyList<Polygon2> polygons)
    {
        var groupId = document.Combined.NextGroupId++;
        var combinedPads = DxfCombinedGroupRules.CreatePads(
            sourcePads[0].Layer, polygons, groupId, document.Cad, document.Combined);

        var sourcePadIds = sourcePads.Select(static p => p.Id).Distinct().ToList();
        document.Combined.Groups[groupId] = new CombinedCadGroupState(
            sourcePadIds,
            combinedPads.Select(static pad => pad.Id).ToList());
        document.Cad = new CadPadSet(document.Cad!.Pads.Concat(combinedPads).ToList());
        foreach (var sourceId in sourcePadIds)
        {
            document.Edit.HiddenCadPadIds.Add(sourceId);
            document.Combined.GroupIdBySourceCadId[sourceId] = groupId;
        }
        return combinedPads;
    }

    private int RemoveCombinedGroups(List<int> groupIds, HashSet<int> outputIds, HashSet<int> sourceIds)
    {
        int restored = DxfCombinedGroupRules.RemoveGroupMembers(document.Combined, document.Edit.HiddenCadPadIds, outputIds, sourceIds);
        foreach (int groupId in groupIds)
        {
            document.Combined.Groups.Remove(groupId);
        }

        if (document.Combined.Groups.Count == 0)
        {
            document.Combined.NextGroupId = 1;
        }

        return restored;
    }
}
