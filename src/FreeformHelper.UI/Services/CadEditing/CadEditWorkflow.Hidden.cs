// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.CadEditing;

namespace FreeformHelper.UI.Services.CadEditing;

internal sealed partial class CadEditWorkflow
{
    internal void DeleteSelectedCadPads()
    {
        if (!TryGetLoadedCad("DXF edit: import DXF first.", out _))
        {
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF edit hide skipped: no DXF loaded.");
            return;
        }

        var selected = DxfVisibilityRules.SelectVisibleSelectedCadIds(interaction.SelectedCadIds(), document.IsEffectivelyHidden);
        if (selected.Count == 0)
        {
            effects.SetStatus("DXF edit: select CAD pads first.");
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF edit hide skipped: no CAD pad selected.");
            return;
        }

        var undoSnapshot = document.CaptureUndo();
        var previous = publication.Capture();
        foreach (var id in selected)
        {
            document.Edit.HiddenCadPadIds.Add(id);
        }

        document.Edit.HiddenUndoStack.Push(selected);
        publication.Hidden(previous);
        RefreshAfterVisibilityEdit();

        effects.SetStatus($"DXF edit: hid {selected.Count} CAD pad(s).");
        _editLogger.Info(CultureInfo.InvariantCulture, "DXF edit hid {0} pad(s). Hidden total={1}.", selected.Count, document.Edit.HiddenCadPadIds.Count);
        effects.MarkUnsaved();
        effects.PushUndo(() => RestoreUndo(undoSnapshot), "DXF hide CAD pads");
    }

    internal void RestoreLastDeletedCadPads()
    {
        if (!TryGetLoadedCad("DXF edit: import DXF first.", out _))
        {
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF edit restore-last skipped: no DXF loaded.");
            return;
        }

        while (document.Edit.HiddenUndoStack.TryPeek(out var batch))
        {
            List<int> ids = DxfVisibilityRules.SelectRestorableHiddenCadPadIds(
                batch, document.Edit.HiddenCadPadIds, document.Combined);
            if (ids.Count > 0)
            {
                RestorePads(ids, [], "DXF restore hidden CAD pads", $"DXF edit: restored {ids.Count} CAD pad(s).");
                return;
            }

            document.Edit.HiddenUndoStack.Pop();
        }

        effects.SetStatus("DXF edit: no deleted CAD pads to restore.");
        _editLogger.Debug(CultureInfo.InvariantCulture, "DXF edit restore-last skipped: no deleted CAD pads.");
    }

    internal void RestoreAllHiddenCadPads()
    {
        if (!TryGetLoadedCad("DXF edit: import DXF first.", out _))
        {
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF edit restore-hidden-all skipped: no DXF loaded.");
            return;
        }

        var hiddenCadIds = DxfVisibilityRules.SelectManualHiddenCadPadIds(document.Edit.HiddenCadPadIds, document.Combined);
        if (hiddenCadIds.Count == 0)
        {
            effects.SetStatus("DXF edit: no manual hidden CAD pads to restore.");
            _editLogger.Debug(CultureInfo.InvariantCulture, "DXF edit restore-hidden-all skipped: no manual hidden CAD pads.");
            return;
        }

        RestorePads(hiddenCadIds, [], "DXF restore all hidden CAD pads",
            $"DXF edit: restored all manual hidden CAD pads ({hiddenCadIds.Count}).");
    }

    internal void ToggleDuplicateEntries(IReadOnlyList<int> ids, bool autoHide)
    {
        if (document.Cad is not { } cad)
        {
            return;
        }

        HashSet<int> duplicates = document.Edit.AutoHiddenDuplicateCadPadIds;
        List<int> changed = DxfVisibilityRules.SelectChangedDuplicateCadPadIds(
            ids, document.Edit.DuplicateCadPadIdToCanonicalId, duplicates, autoHide);
        if (changed.Count == 0)
        {
            return;
        }

        HashSet<int> proposed = duplicates.ToHashSet();
        proposed.SymmetricExceptWith(changed);
        if (RejectsPadEdit(cad, document.BuildEffectiveHiddenIds(autoHidden: proposed)))
        {
            return;
        }

        CadEditUndoSnapshot undo = document.CaptureUndo();
        CadEditNotificationSnapshot previous = publication.Capture();
        duplicates.SymmetricExceptWith(changed);
        document.InvalidateFilteredCad();
        publication.Duplicate(previous, true);
        string status = autoHide
            ? $"DXF duplicate: auto-hidden {changed.Count} CAD pad(s) again."
            : $"DXF duplicate: restored {changed.Count} CAD pad(s).";
        FinishRestore(undo, autoHide ? "DXF rehide duplicate CAD pad" : "DXF restore duplicate CAD pad", status);
    }

    internal void RestorePads(List<int> manualIds, List<int> groupIds, string undoLabel, string status)
    {
        if (document.Cad is not { } cad || (manualIds.Count == 0 && groupIds.Count == 0))
        {
            return;
        }

        (HashSet<int> outputs, HashSet<int> sources) = DxfCombinedGroupRules.CollectGroupMemberIds(document.Combined, groupIds);
        if (outputs.Any(id => document.Combined.GroupIdBySourceCadId.TryGetValue(id, out int consumer) && !groupIds.Contains(consumer)))
        {
            effects.SetStatus("DXF merge: clear the merge that uses this group's output first.");
            return;
        }

        manualIds.RemoveAll(outputs.Contains);
        CadPadSet proposed = outputs.Count == 0 ? cad : new CadPadSet(cad.Pads.Where(pad => !outputs.Contains(pad.Id)).ToList());
        if (RejectsPadEdit(proposed, document.BuildEffectiveHiddenIds(manualIds.Concat(sources))))
        {
            return;
        }

        CadEditUndoSnapshot undo = document.CaptureUndo();
        CadEditNotificationSnapshot previous = publication.Capture();
        document.Cad = proposed;
        document.Edit.HiddenCadPadIds.ExceptWith(manualIds);
        document.RemoveHiddenIdsFromUndoBatches(manualIds.Concat(outputs).ToHashSet());
        document.InvalidateFilteredCad();
        if (groupIds.Count > 0)
        {
            int restored = manualIds.Count + RemoveCombinedGroups(groupIds, outputs, sources);
            publication.Relayered(previous);
            publication.Rotated(previous);
            publication.Combined(previous);
            status += $": groups={groupIds.Count}, merged={outputs.Count}, restored={restored}.";
        }

        publication.Hidden(previous);
        FinishRestore(undo, undoLabel, status);
    }

    private void FinishRestore(CadEditUndoSnapshot undo, string undoLabel, string status)
    {
        RefreshAfterVisibilityEdit();
        effects.SetStatus(status);
        _editLogger.Info(CultureInfo.InvariantCulture, "{0} Hidden total={1}, auto-hidden={2}.",
            status, document.Edit.HiddenCadPadIds.Count, document.Edit.AutoHiddenDuplicateCadPadIds.Count);
        effects.MarkUnsaved();
        effects.PushUndo(() => RestoreUndo(undo), undoLabel);
    }

    private void RefreshAfterVisibilityEdit()
    {
        effects.ClosePadInfo();
        effects.ClearSelection();
        effects.FilterAndRebuild();
    }

    internal bool TryGetLoadedCad(string missingStatus, out CadPadSet cad)
    {
        cad = document.Cad!;
        if (cad is not null) return true;
        effects.SetStatus(missingStatus);
        return false;
    }
}
