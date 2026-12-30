// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.UI.CadEditing;
using NLog;

namespace FreeformHelper.UI.Services.CadEditing;

internal sealed partial class DxfEditWorkflow(
    CadDocumentSession document, CadEditWorkflow engine, CadEditPublication publication,
    CadEditLayers layers, CadEditEffects effects, DxfEditInteraction interaction) : IDxfEditActions
{
    // Preserve the logger category used by these actions before the ownership move.
    private static readonly Logger _logger = LogManager.GetLogger("FreeformHelper.UI.ViewModels.FreeformHelperViewModel");

    public void DeleteSelectedCadPads() => engine.DeleteSelectedCadPads();
    public void RestoreLastDeletedCadPads() => engine.RestoreLastDeletedCadPads();
    public void RestoreAllHiddenCadPads() => engine.RestoreAllHiddenCadPads();
    public void CombineSelectedCadPads() => engine.CombineSelectedCadPads();
    public void ClearCombinedCadPads() => engine.ClearCombinedCadPads();

    /// <summary>Applies one duplicate visibility change to the selected rows.</summary>
    public void ToggleDuplicateEntries(IReadOnlyList<int> cadPadIds, bool hide)
    {
        ArgumentNullException.ThrowIfNull(cadPadIds);
        engine.ToggleDuplicateEntries(cadPadIds, hide);
    }

    public void RestoreLayers(IReadOnlyCollection<int> cadPadIds) => engine.RestoreLayers(cadPadIds);
    public void RestoreGeometry(int cadPadId) => engine.RestoreGeometry(cadPadId);

    public void RotateSelectedCadPads()
    {
        if (!engine.TryGetLoadedCad("DXF rotate: import DXF first.", out var cad))
        {
            _logger.Debug(CultureInfo.InvariantCulture, "DXF rotate skipped: no DXF loaded.");
            return;
        }

        var rotationDegrees = DxfEditRules.NormalizeRotationDegrees((double)interaction.ReadInput().DxfEditRotationDegrees);
        if (Math.Abs(rotationDegrees) < 1e-9)
        {
            effects.SetStatus("DXF rotate: input a non-zero angle first.");
            return;
        }

        var selectedIds = GetRotationTargetCadIds();
        if (selectedIds.Count == 0)
        {
            effects.SetStatus(BuildRotateUnavailableStatus());
            _logger.Debug(CultureInfo.InvariantCulture, "DXF rotate skipped: no CAD pad resolved for scope {0}.", interaction.ReadInput().SelectedDxfEditRotationScopeOption.Value);
            return;
        }

        engine.Rotate(cad, selectedIds, rotationDegrees);
    }

    public HashSet<int> GetRotationTargetCadIds()
    {
        var cad = document.Cad;
        if (cad is null)
        {
            return new HashSet<int>();
        }

        var baselineCadIds = document.Edit.BaselineCad?.Pads.Select(static pad => pad.Id).ToHashSet() ?? new HashSet<int>();
        if (baselineCadIds.Count == 0)
        {
            return new HashSet<int>();
        }

        return interaction.ReadInput().SelectedDxfEditRotationScopeOption.Value switch
        {
            DxfEditRotationScope.TargetLayer =>
                DxfEditRules.ResolveRotationTargetLayerCadIds(cad, baselineCadIds, interaction.ReadInput().DxfEditRotationLayerName, document.IsEffectivelyHidden),
            _ =>
                DxfEditRules.ResolveRotationSelectedCadIds(interaction.SelectedCadIds(), baselineCadIds, document.IsEffectivelyHidden),
        };
    }

    private string BuildRotateUnavailableStatus()
    {
        return interaction.ReadInput().SelectedDxfEditRotationScopeOption.Value switch
        {
            DxfEditRotationScope.TargetLayer when string.IsNullOrWhiteSpace(DxfEditRules.NormalizeLayerName(interaction.ReadInput().DxfEditRotationLayerName))
                => "DXF rotate: select rotation layer first.",
            DxfEditRotationScope.TargetLayer
                => "DXF rotate: selected layer has no visible baseline CAD pads.",
            _ => "DXF rotate: select baseline CAD pads first.",
        };
    }

    public void MoveSelectedCadPadsToLayer()
    {
        var targetLayerName = DxfEditRules.NormalizeLayerName(interaction.ReadInput().DxfEditTargetLayerName);
        if (string.IsNullOrWhiteSpace(targetLayerName))
        {
            effects.SetStatus("DXF edit: select target layer first.");
            return;
        }

        MoveSelectedCadPadsToLayerCore(targetLayerName, operationName: "move to existing layer");
    }

    public void CreateLayerAndMoveSelectedCadPads()
    {
        var newLayerName = DxfEditRules.NormalizeLayerName(interaction.ReadInput().DxfEditNewLayerName);
        if (string.IsNullOrWhiteSpace(newLayerName))
        {
            effects.SetStatus("DXF edit: input new layer name first.");
            return;
        }

        var currentName = DxfEditRules.ProjectLayerName(layers.Renames(), newLayerName);
        if (!string.Equals(newLayerName, currentName, StringComparison.OrdinalIgnoreCase))
        {
            effects.SetStatus($"DXF edit: nothing changed. '{newLayerName}' is the original name of layer '{currentName}'.");
            return;
        }

        if (MoveSelectedCadPadsToLayerCore(newLayerName, operationName: "create layer and move"))
        {
            interaction.SetNewLayerName(string.Empty);
        }
    }

    private bool MoveSelectedCadPadsToLayerCore(string targetLayerName, string operationName)
    {
        if (!engine.TryGetLoadedCad("DXF edit: import DXF first.", out var cad))
        {
            _logger.Debug(CultureInfo.InvariantCulture, "DXF layer move skipped: no DXF loaded.");
            return false;
        }

        var selected = interaction.SelectedCadIds()
            .Where(id => !document.IsEffectivelyHidden(id))
            .ToHashSet();
        if (selected.Count == 0)
        {
            effects.SetStatus("DXF edit: select CAD pads first.");
            _logger.Debug(CultureInfo.InvariantCulture, "DXF layer move skipped: no CAD pad selected.");
            return false;
        }

        return engine.MoveToLayer(cad, selected, targetLayerName, operationName);
    }

    /// <summary>Restores the selected hides and merges together.</summary>
    public void RestoreHiddenOrMergedPads(IReadOnlyCollection<int> cadPadIds, bool fromHiddenRows)
    {
        ArgumentNullException.ThrowIfNull(cadPadIds);
        Dictionary<int, int> groups = fromHiddenRows
            ? document.Combined.GroupIdBySourceCadId
            : document.Combined.GroupIdByOutputCadId;
        List<int> groupIds = cadPadIds.Where(groups.ContainsKey).Select(id => groups[id]).Distinct().ToList();
        List<int> manualIds = fromHiddenRows
            ? DxfVisibilityRules.SelectRestorableHiddenCadPadIds(cadPadIds, document.Edit.HiddenCadPadIds, document.Combined)
            : [];
        string status = groupIds.Count switch
        {
            0 when manualIds.Count == 1 => $"DXF edit: restored CAD {manualIds[0]}.",
            0 => $"DXF edit: restored {manualIds.Count} CAD pad(s).",
            1 => $"DXF merge: cleared group {groupIds[0]}",
            _ => "DXF merge: cleared selected groups",
        };
        engine.RestorePads(manualIds, groupIds, groupIds.Count > 0 ? "DXF clear merged group" : "DXF restore hidden CAD pads", status);
    }
}
