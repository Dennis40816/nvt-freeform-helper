// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.UseCases.ProjectLoad;
using NLog;

namespace FreeformHelper.UI.Services.CadEditing;

// UI-thread project replay. Baseline installation remains before this ordered edit replay.
internal sealed class CadEditReplay(
    CadDocumentSession document, CadEditWorkflow workflow, CadEditPublication publication)
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    internal DxfCombinedGroupReplayResult Apply(PersistedDxfEditProjectState state, string? cadFallbackWarning = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        var previous = publication.Capture();
        if (document.Cad is null)
        {
            return ClearWithoutCad(state, previous);
        }

        workflow.ClearRuntime(resetBaseline: false, previous);
        ApplyLayerOverrides(state.CadLayerOverrides);
        ApplyGeometryOverrides(state.CadGeometryOverrides);
        var replay = ReplayGroups(state.CombinedCadGroups);
        replay.CadFallbackWarning = cadFallbackWarning;
        document.Edit.UnrestoredCombinedGroups = [.. replay.SkippedGroups];
        // A merge hides every source. After a resave, missing sources stay in the group but leave the hidden set.
        var skippedSources = replay.SkippedGroups
            .Where(group => group.SourceCadIds.All(state.HiddenCadPadIds.Contains))
            .SelectMany(static group => group.SourceCadIds);
        workflow.SetHiddenPads(state.HiddenCadPadIds.Except(skippedSources).Concat(replay.CombinedSourceCadIds), previous);
        workflow.ApplyVisibleDuplicates(state.VisibleDuplicateCadPadIds);
        document.Edit.HiddenUndoStack.Clear();
        document.InvalidateFilteredCad();
        publication.Relayered(previous);
        publication.Rotated(previous);
        publication.Combined(previous);
        return replay;
    }

    private DxfCombinedGroupReplayResult ClearWithoutCad(PersistedDxfEditProjectState state, CadEditNotificationSnapshot previous)
    {
        workflow.ClearRuntime(resetBaseline: false, previous);
        document.ClearAutoHiddenDuplicates();
        publication.Relayered(previous);
        publication.Rotated(previous);
        publication.Hidden(previous);
        publication.Combined(previous);
        publication.Duplicate(previous, false);
        var replay = new DxfCombinedGroupReplayResult();
        replay.SkippedGroups.AddRange(state.CombinedCadGroups);
        document.Edit.UnrestoredCombinedGroups = [.. state.CombinedCadGroups];
        return replay;
    }

    internal DxfCombinedGroupReplayResult KeepWithoutCad(ProjectFile file, string? reason = null)
    {
        var replay = ClearWithoutCad(DxfEditStateCapture.CaptureProjectState(file), publication.Capture());
        var path = string.IsNullOrWhiteSpace(file.LastDxfPath) ? string.Empty : $": {file.LastDxfPath}";
        if (reason is not null || path.Length > 0)
        {
            reason ??= "The DXF file was not found";
            replay.CadFallbackWarning = $"Warning: {reason}{path}. The saved DXF edits are kept in the project.";
        }

        return replay;
    }

    private void ApplyLayerOverrides(Dictionary<int, string> overrides)
    {
        if (document.Cad is not null && overrides.Count > 0)
        {
            document.Cad = CadEditTransforms.ApplyLayerOverrides(document.Cad, overrides);
        }
    }

    private void ApplyGeometryOverrides(Dictionary<int, ProjectCadGeometrySnapshot> overrides)
    {
        if (document.Cad is null || overrides.Count == 0)
        {
            return;
        }

        document.Cad = CadEditTransforms.ApplyGeometryOverrides(document.Cad, id =>
            overrides.TryGetValue(id, out var geometry) && geometry.Vertices.Count >= 3 ? geometry.ToPolygon() : null);
    }

    private DxfCombinedGroupReplayResult ReplayGroups(List<ProjectDxfCombinedCadGroup> groups)
    {
        var replay = new DxfCombinedGroupReplayResult();
        if (document.Cad is null || groups.Count == 0)
        {
            return replay;
        }

        var definitions = groups.Select(static group => group is null ? null! : new DxfCombinedGroupDefinition(
            group.GroupId, group.SourceCadIds,
            group.OutputPads.Select(static pad => pad is null ? null! : new DxfCombinedPadDefinition(
                pad.Id, pad.Name, pad.Layer, pad.Vertices)).ToList())).ToList();
        var outcome = DxfCombinedGroupReplay.Apply(document.Cad, document.Combined, definitions, LogReplayWarning);
        replay.CombinedSourceCadIds.UnionWith(outcome.CombinedSourceCadIds);
        replay.SkippedGroups.AddRange(outcome.SkippedGroupIndexes.Select(index => groups[index]));
        document.Cad = outcome.Cad;
        return replay;
    }

    private static void LogReplayWarning(DxfCombinedGroupReplayWarning warning)
    {
        if (warning.Exception is not null)
        {
            _logger.Warn(warning.Exception, warning.MessageTemplate, warning.GroupId);
        }
        else if (warning.OutputPadId is int outputPadId)
        {
            _logger.Warn(CultureInfo.InvariantCulture, warning.MessageTemplate, warning.GroupId, outputPadId);
        }
        else
        {
            _logger.Warn(CultureInfo.InvariantCulture, warning.MessageTemplate, warning.GroupId);
        }
    }
}
