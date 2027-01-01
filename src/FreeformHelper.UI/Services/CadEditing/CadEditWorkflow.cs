// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.CadEditing;
using NLog;

namespace FreeformHelper.UI.Services.CadEditing;

// UI-thread orchestration. The ports retain presentation order without owning presentation state.
internal sealed partial class CadEditWorkflow(
    CadDocumentSession document, CadEditPublication publication, CadEditLayers layers, CadEditEffects effects, DxfEditInteraction interaction)
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
    private static readonly Logger _editLogger = LogManager.GetLogger("FreeformHelper.UI.ViewModels.FreeformHelperViewModel");

    internal void RestoreUndo(CadEditUndoSnapshot snapshot, CadLayerEditSelection? layerSelection = null)
    {
        var previous = publication.Capture();
        HashSet<(int, Polygon2)>? gridPads = layerSelection is null ? null : layers.GridLayerPads().ToHashSet();
        document.RestoreUndo(snapshot);
        publication.Relayered(previous);
        publication.Rotated(previous);
        effects.ClosePadInfo();
        effects.ClearSelection();
        publication.Combined(previous);
        publication.Hidden(previous);
        publication.Duplicate(previous, true);
        if (layerSelection is not null || (document.Cad is not null && !layers.MatchesCurrentLayers(document.Cad)))
        {
            PublishLayerChange(layerSelection ?? layers.CaptureSelection(), [], gridPads);
        }
        else
        {
            effects.FilterAndRebuild();
        }

        effects.MarkUnsaved();
    }

    internal void ClearRuntime(bool resetBaseline, CadEditNotificationSnapshot previous)
    {
        document.ClearRuntimeEdits();
        if (resetBaseline)
        {
            ResetBaseline(document.Cad, previous);
        }
    }

    internal void ResetBaseline(CadPadSet? cad, CadEditNotificationSnapshot previous)
    {
        document.ResetBaseline(cad);
        publication.Relayered(previous);
        publication.Rotated(previous);
    }

    internal void SetHiddenPads(IEnumerable<int> ids, CadEditNotificationSnapshot? previous = null)
    {
        previous ??= publication.Capture();
        document.SetHiddenPads(ids);
        publication.Hidden(previous);
        publication.Combined(previous);
        if (document.Cad is not null)
        {
            _logger.Debug(CultureInfo.InvariantCulture, "DXF hidden pads set from project. Hidden total={0}.", document.Edit.HiddenCadPadIds.Count);
        }
    }

    internal void ResetHiddenPads(CadEditNotificationSnapshot previous)
    {
        ClearRuntime(resetBaseline: true, previous);
        document.ClearAutoHiddenDuplicates();
        publication.Hidden(previous);
        publication.Combined(previous);
        _logger.Debug(CultureInfo.InvariantCulture, "DXF hidden pads reset.");
    }

    internal void SetAutoHiddenDuplicates(CadPadExactDuplicateSanitizationResult sanitization)
    {
        document.SetAutoHiddenDuplicates(sanitization);
        if (document.Edit.AutoHiddenDuplicateCadPadIds.Count > 0)
        {
            _logger.Debug(
                CultureInfo.InvariantCulture,
                "DXF duplicate pads auto-hidden. total={0}, ids={1}.",
                document.Edit.AutoHiddenDuplicateCadPadIds.Count,
                string.Join(", ", document.Edit.AutoHiddenDuplicateCadPadIds.OrderBy(static id => id)));
        }
    }

    internal void ApplyVisibleDuplicates(IEnumerable<int> ids, CadEditNotificationSnapshot previous)
    {
        if (document.ApplyVisibleDuplicates(ids))
        {
            publication.Duplicate(previous, true);
        }
    }

    internal void Rotate(CadPadSet cad, HashSet<int> selectedIds, double rotationDegrees)
    {
        var undo = document.CaptureUndo();
        var result = CadPadRotationService.Rotate(cad, selectedIds, rotationDegrees);
        if (result.ChangedCount == 0)
        {
            effects.SetStatus("DXF rotate: no CAD pad rotated.");
            return;
        }

        AcceptGeometry(result.Cad);
        effects.SetStatus($"DXF rotate: rotated {result.ChangedCount} CAD pad(s) by {result.AppliedDegrees:0.###}°.");
        _logger.Info(CultureInfo.InvariantCulture, "DXF rotate applied. changedPads={0}, degrees={1:0.###}.",
            result.ChangedCount, result.AppliedDegrees);
        effects.MarkUnsaved();
        effects.PushUndo(() => RestoreUndo(undo), "DXF rotate CAD pads");
    }

    internal void RestoreGeometry(int cadPadId)
    {
        var baseline = document.Edit.BaselineCad?.Pads.FirstOrDefault(pad => pad.Id == cadPadId);
        if (document.Cad is null || baseline is null)
        {
            return;
        }

        var result = CadEditTransforms.RestoreGeometry(document.Cad, baseline);
        if (result.ChangedCount == 0)
        {
            return;
        }

        var undo = document.CaptureUndo();
        AcceptGeometry(result.Cad);
        effects.SetStatus($"DXF edit: restored CAD {cadPadId} geometry.");
        _logger.Info(CultureInfo.InvariantCulture, "DXF geometry restore applied. cadId={0}.", cadPadId);
        effects.MarkUnsaved();
        effects.PushUndo(() => RestoreUndo(undo), "DXF restore CAD geometry");
    }

    private void AcceptGeometry(CadPadSet cad)
    {
        document.Cad = cad;
        document.InvalidateFilteredCad();
        publication.Relayered(null);
        publication.Rotated(null);
        effects.ClosePadInfo();
        effects.ClearSelection();
        effects.FilterAndRebuild();
    }

    internal void RenameLayer(string from, string to)
    {
        var renames = layers.Renames();
        var original = DxfEditRules.OriginalLayerName(renames, from);
        if (original == to) renames.Remove(original);
        else renames[original] = to;

        // Both sides of the moved-pad comparison use the same project names.
        var change = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [from] = to };
        document.Cad = CadEditTransforms.ApplyLayerRenames(document.Cad!, change);
        document.Edit.BaselineCad = CadEditTransforms.ApplyLayerRenames(document.Edit.BaselineCad!, change);
        foreach (var pad in document.Edit.UnrestoredCombinedGroups.SelectMany(group => group.OutputPads))
        {
            pad.Layer = DxfEditRules.ProjectLayerName(change, pad.Layer);
        }

        document.InvalidateFilteredCad();
        layers.PublishRename(from, to);
        effects.ClosePadInfo();
        effects.ClearSelection();
        effects.Rebuild();
        effects.MarkUnsaved();
        effects.PushUndo(() => RenameLayer(to, from), "DXF rename layer");
    }

    internal bool MoveToLayer(CadPadSet cad, HashSet<int> selectedIds, string targetLayer, string operationName)
    {
        var result = CadEditTransforms.MoveToLayer(cad, selectedIds, targetLayer);
        if (result.ChangedCount == 0)
        {
            effects.SetStatus($"DXF edit: selected pads are already in layer '{targetLayer}'.");
            return true;
        }

        if (RejectsPadEdit(result.Cad))
        {
            return false;
        }

        Action undo = AcceptLayerChange(result.Cad, [targetLayer]);
        layers.SelectTargetLayer(targetLayer);
        publication.Relayered(null);
        effects.ClosePadInfo();
        effects.ClearSelection();
        effects.SetStatus($"DXF edit: moved {result.ChangedCount} CAD pad(s) to layer '{targetLayer}'.");
        _logger.Info(CultureInfo.InvariantCulture, "DXF layer move applied. op={0}, targetLayer={1}, changedPads={2}.",
            operationName, targetLayer, result.ChangedCount);
        effects.MarkUnsaved();
        effects.PushUndo(undo, "DXF move CAD pads to layer");
        return true;
    }

    // The rows of one action are accepted or rejected together, so only their combined result has to fit the reference layer.
    internal void RestoreLayers(IReadOnlyCollection<int> cadPadIds)
    {
        if (document.Cad is not { } cad || document.Edit.BaselineCad is not { } baseline)
        {
            return;
        }

        HashSet<int> ids = cadPadIds.ToHashSet();
        ids.IntersectWith(CadEditDeltaRules.EnumerateRelayeredPads(cad, baseline).Select(static pad => pad.Id));
        Dictionary<int, string> originals = baseline.Pads.Where(pad => ids.Contains(pad.Id))
            .ToDictionary(static pad => pad.Id, static pad => pad.Layer);
        CadPadSet restored = CadEditTransforms.ApplyLayerOverrides(cad, originals);
        if (ReferenceEquals(cad, restored) || RejectsPadEdit(restored))
        {
            return;
        }

        Action undo = AcceptLayerChange(restored, originals.Values);
        publication.Relayered(null);
        effects.ClosePadInfo();
        effects.ClearSelection();
        effects.SetStatus(originals.Count == 1
            ? $"DXF edit: restored CAD {originals.Keys.First()} to layer '{originals.Values.First()}'."
            : $"DXF edit: restored original layers for {originals.Count} CAD pads.");
        _logger.Info(CultureInfo.InvariantCulture, "DXF layer restore applied. pads={0}.", originals.Count);
        effects.MarkUnsaved();
        effects.PushUndo(undo, "DXF restore CAD layer");
    }

    private bool RejectsPadEdit(CadPadSet proposed, IReadOnlySet<int>? proposedHidden = null)
    {
        string? reason = layers.DescribeBlockedEdit(proposed, proposedHidden);
        if (reason is not null)
        {
            effects.SetStatus(reason);
        }

        return reason is not null;
    }

    private Action AcceptLayerChange(CadPadSet cad, IEnumerable<string> visibleLayers)
    {
        var undo = document.CaptureUndo();
        HashSet<(int, Polygon2)> gridPads = layers.GridLayerPads().ToHashSet();
        CadLayerEditSelection selection = layers.CaptureSelection();
        document.Cad = cad;
        document.InvalidateFilteredCad();
        PublishLayerChange(selection, visibleLayers.ToHashSet(StringComparer.OrdinalIgnoreCase), gridPads);
        return () => RestoreUndo(undo, selection);
    }

    internal void PublishLayerChange(CadLayerEditSelection selection, HashSet<string> visibleLayers, HashSet<(int, Polygon2)>? gridPads)
    {
        layers.Update(document.Cad!, selection);
        layers.RestoreSelection(selection.Visibility, visibleLayers);
        if (gridPads is null || !gridPads.SetEquals(layers.GridLayerPads()))
        {
            effects.Rebuild();
        }
    }
}
