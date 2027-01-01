// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.CadEditing;

namespace FreeformHelper.UI.Services.CadEditing;

internal sealed partial class DxfEditWorkflow
{
    public void ResetAllDxfEdits()
    {
        CadEditNotificationSnapshot previous = publication.Capture();
        if (!previous.HasAny)
        {
            effects.SetStatus("DXF edit: no hidden/merged/layer edits.");
            _logger.Debug(CultureInfo.InvariantCulture, "DXF edit reset-all skipped: nothing to reset.");
            return;
        }

        var undoSnapshot = document.CaptureUndo();
        CadLayerEditSelection selection = layers.CaptureSelection();
        HashSet<(int, Polygon2)> gridPads = layers.GridLayerPads().ToHashSet();
        var restored = document.Edit.HiddenCadPadIds.Count;
        var rehidden = previous.RestoredDuplicates;
        var removedCombined = document.Combined.OutputCadIds.Count;
        var restoredLayerMoves = document.EditDelta.Relayered;
        var restoredRotations = document.EditDelta.Rotated;
        ResetDocumentEdits(previous);
        engine.PublishLayerChange(selection, [], gridPads);
        effects.ClearSelection();

        var duplicates = rehidden > 0 ? $", duplicates hidden again ({rehidden})" : string.Empty;
        effects.SetStatus($"DXF edit: reset hidden ({restored}), merged ({removedCombined}), layer edits ({restoredLayerMoves}), rotated ({restoredRotations}){duplicates}.");
        _logger.Info(
            CultureInfo.InvariantCulture,
            "DXF edit reset all edits. hidden={0}, combined={1}, relayered={2}, rotated={3}, duplicatesRehidden={4}.",
            restored,
            removedCombined,
            restoredLayerMoves,
            restoredRotations,
            rehidden);
        effects.MarkUnsaved();
        effects.PushUndo(() => engine.RestoreUndo(undoSnapshot, selection), "DXF reset all edits");
    }

    private int RemoveCombinedPadsFromCadSet()
    {
        if (document.Cad is null || document.Combined.OutputCadIds.Count == 0)
        {
            return 0;
        }

        var removed = document.Combined.OutputCadIds.Count;
        document.Cad = new CadPadSet(document.Cad.Pads.Where(p => !document.Combined.OutputCadIds.Contains(p.Id)).ToList());
        document.Combined.ClearGroups();
        return removed;
    }

    private void ResetDocumentEdits(CadEditNotificationSnapshot previous)
    {
        if (document.Edit.BaselineCad is not null)
        {
            document.Cad = new CadPadSet(document.Edit.BaselineCad.Pads.ToList());
        }
        else
        {
            RemoveCombinedPadsFromCadSet();
        }

        document.Edit.HiddenCadPadIds.Clear();
        document.Edit.AutoHiddenDuplicateCadPadIds.UnionWith(document.Edit.DuplicateCadPadIdToCanonicalId.Keys);
        document.Edit.HiddenUndoStack.Clear();
        document.Combined.Clear();
        document.InvalidateFilteredCad();
        publication.Relayered(previous);
        publication.Rotated(previous);
        publication.Hidden(previous);
        publication.Combined(previous);
        publication.Duplicate(previous, true);
    }
}
