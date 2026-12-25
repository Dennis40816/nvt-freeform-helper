// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.Application.Services;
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

    internal void RestoreUndo(CadEditUndoSnapshot snapshot)
    {
        var previous = publication.Capture();
        document.RestoreUndo(snapshot);
        publication.Relayered(previous);
        publication.Rotated(previous);
        effects.ClosePadInfo();
        effects.ClearSelection();
        publication.Combined(previous);
        publication.Hidden(previous);
        publication.Duplicate(previous, true);
        RestoreUndoLayers();
        effects.RebuildUnlessLayerFilterDoes();
        effects.MarkUnsaved();
    }

    private void RestoreUndoLayers()
    {
        if (document.Cad is not null && !layers.MatchesCurrentLayers(document.Cad))
        {
            var selection = layers.CaptureSelection();
            layers.PreserveDependentSelections();
            layers.Update(document.Cad);
            layers.RestoreSelection(selection, string.Empty);
        }
        else
        {
            effects.Filter();
        }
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

    internal void ApplyVisibleDuplicates(IEnumerable<int> ids)
    {
        if (document.ApplyVisibleDuplicates(ids))
        {
            publication.Duplicate(null, true);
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
        effects.Filter();
        effects.RebuildUnlessLayerFilterDoes();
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
        effects.RebuildUnlessLayerFilterDoes();
        effects.MarkUnsaved();
        effects.PushUndo(() =>
        {
            // Opening a different DXF replaces the map, even when the layer names coincide.
            if (ReferenceEquals(renames, layers.Renames())) RenameLayer(to, from);
        }, "DXF rename layer");
    }

    internal bool MoveToLayer(CadPadSet cad, HashSet<int> selectedIds, string targetLayer, string operationName)
    {
        var result = CadEditTransforms.MoveToLayer(cad, selectedIds, targetLayer);
        if (result.ChangedCount == 0)
        {
            effects.SetStatus($"DXF edit: selected pads are already in layer '{targetLayer}'.");
            return true;
        }

        if (RejectsMove(result.Cad))
        {
            return false;
        }

        var undo = document.CaptureUndo();
        var reference = layers.ReferencePads();
        AcceptLayerChange(result.Cad, targetLayer);
        RebuildIfReferenceChanged(reference);
        layers.SelectTargetLayer(targetLayer);
        publication.Relayered(null);
        effects.ClosePadInfo();
        effects.ClearSelection();
        effects.SetStatus($"DXF edit: moved {result.ChangedCount} CAD pad(s) to layer '{targetLayer}'.");
        _logger.Info(CultureInfo.InvariantCulture, "DXF layer move applied. op={0}, targetLayer={1}, changedPads={2}.",
            operationName, targetLayer, result.ChangedCount);
        effects.MarkUnsaved();
        effects.PushUndo(() => RestoreUndo(undo), "DXF move CAD pads to layer");
        return true;
    }

    // The rows of one action are accepted or rejected together, so only their combined result has to fit the reference layer.
    internal void RestoreLayers(IReadOnlyCollection<int> cadPadIds)
    {
        var baselines = cadPadIds.Select(id => document.Edit.BaselineCad?.Pads.FirstOrDefault(pad => pad.Id == id))
            .OfType<CadPad>().ToList();
        if (document.Cad is not { } cad || RejectsMove(baselines.Aggregate(cad,
            static (current, pad) => CadEditTransforms.MoveToLayer(current, [pad.Id], pad.Layer).Cad)))
        {
            return;
        }

        var reference = layers.ReferencePads();
        baselines.ForEach(RestoreLayer);
        RebuildIfReferenceChanged(reference);
    }

    private void RebuildIfReferenceChanged(IReadOnlyDictionary<int, CadPad> before)
    {
        var after = layers.ReferencePads();
        if (before.Count != after.Count || before.Keys.Any(id => !after.ContainsKey(id)))
        {
            effects.RebuildUnlessLayerFilterDoes();
        }
    }

    private void RestoreLayer(CadPad baseline)
    {
        var result = CadEditTransforms.MoveToLayer(document.Cad!, [baseline.Id], baseline.Layer);
        if (result.ChangedCount == 0)
        {
            return;
        }

        var undo = document.CaptureUndo();
        AcceptLayerChange(result.Cad, baseline.Layer);
        publication.Relayered(null);
        effects.ClosePadInfo();
        effects.ClearSelection();
        effects.SetStatus($"DXF edit: restored CAD {baseline.Id} to layer '{baseline.Layer}'.");
        _logger.Info(CultureInfo.InvariantCulture, "DXF layer restore applied. cadId={0}, layer={1}.", baseline.Id, baseline.Layer);
        effects.MarkUnsaved();
        effects.PushUndo(() => RestoreUndo(undo), "DXF restore CAD layer");
    }

    private bool RejectsMove(CadPadSet moved)
    {
        var reason = layers.DescribeBlockedMove(moved);
        if (reason is not null)
        {
            effects.SetStatus(reason);
        }

        return reason is not null;
    }

    private void AcceptLayerChange(CadPadSet cad, string visibleLayer)
    {
        var selection = layers.CaptureSelection();
        document.Cad = cad;
        document.InvalidateFilteredCad();
        layers.PreserveDependentSelections();
        layers.Update(cad);
        layers.RestoreSelection(selection, visibleLayer);
    }
}
