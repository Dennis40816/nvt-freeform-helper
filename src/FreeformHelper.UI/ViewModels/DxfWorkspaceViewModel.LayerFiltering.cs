// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
    /// <summary>
    /// Gets or sets a value indicating whether CAD bounds should be recalculated from visible layers
    /// when layer filters change and on grid rebuilds.
    /// </summary>
    [ObservableProperty] private bool _recalcBoundsOnLayerFilter;

    private readonly DxfLayerOperations _layerOperations;

    internal DxfWorkspaceViewModel(DxfLayerOperations layerOperations) => _layerOperations = layerOperations;

    private CadDocumentSession Document => _layerOperations.Document;

    /// <summary>Gets the layer that supplies the Regular grid, or null when no layer does.</summary>
    internal string? ReferenceLayerName =>
        _layerOperations.ReadRegularSource().Mode == RegularSourceMode.FromDxfLayer ? SelectedRegularSourceLayerOption?.Name : null;

    /// <summary>Returns whether the layer supplies the Regular grid. Its pads are never CAD output pads.</summary>
    internal bool IsReferenceLayer(string layerName) =>
        !string.IsNullOrWhiteSpace(layerName) && string.Equals(layerName, ReferenceLayerName, StringComparison.OrdinalIgnoreCase);

    internal void FilterCadPadsByLayer()
    {
        if (Document.Cad is null)
        {
            _layerOperations.ClearCadPads();
            Document.InvalidateFilteredCad();
            var maps = IndexMapping.Assignment.Maps;
            maps.OutputFwDiffIndexByCadId.Clear();
            maps.AssignmentConflicts = Array.Empty<CadOutputFwDiffConflict>();
            maps.DisplayIndexByCadId.Clear();
            IndexMapping.Assignment.SetLatestCadOutputFwDiffAssignmentDecisions(new Dictionary<int, CadOutputFwDiffAssignmentDecision>());
            DxfEdit.RefreshDxfEditLayerOptions(Array.Empty<string>());
            InvalidateMatchAfterFilter();
            return;
        }

        try
        {
            ApplyRegularSourceLayerAutoHidePolicy(filterCadPads: false);
            IndexMapping.Assignment.UpdateCadOutputFwDiffIndexing(BuildVisibleCadPads(Document.Cad));
            InvalidateMatchAfterFilter();

            // If configured, trigger a grid rebuild when layer filters change (as bounds might change).
            // Suppress during bulk loads; callers will request an explicit rebuild.
            if (RecalcBoundsOnLayerFilter && !_layerOperations.Suppression.IsSettingsLoadingActive)
            {
                _layerOperations.RebuildGridWithoutFit();
            }
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            _layerOperations.SetStatusError("Layer filter failed", ex);
            _layerOperations.Logger.Error(ex, "Layer filter failed.");
        }
    }

    private void InvalidateMatchAfterFilter()
    {
        DxfEdit.SyncHiddenCadIdsToProject();
        _layerOperations.ClearPadMatchResult();
        if (!_layerOperations.Suppression.IsSettingsLoadingActive)
        {
            _layerOperations.ResetWorkflowFromMatch();
        }
    }

    private List<CadPad> BuildVisibleCadPads(CadPadSet cad)
    {
        var result = LayerFilterUseCase.Filter(
            cad, LayerToggles.Select(static toggle => (toggle.Name, toggle.IsSelected)).ToArray());
        return result.VisiblePads.Where(pad => !Document.IsEffectivelyHidden(pad.Id) && !IsReferenceLayer(pad.Layer)).ToList();
    }

    /// <summary>
    /// Builds a <see cref="CadPadSet"/> containing only the CAD pads from currently selected layers.
    /// </summary>
    /// <returns>The accepted filtered pads, or null if no CAD is loaded.</returns>
    internal CadPadSet? BuildFilteredCadPadSet()
    {
        if (Document.Cad is null)
        {
            return null;
        }

        if (Document.FilteredCad is null)
        {
            Document.PublishFilteredCad(new CadPadSet(BuildVisibleCadPads(Document.Cad)));
        }

        return Document.FilteredCad;
    }

    internal CadPadSet? BuildCadPadSetForBounds()
    {
        if (Document.Cad is null)
        {
            return null;
        }

        var boundLayer = SelectedBoundLayerOption?.Name;
        if (!string.IsNullOrWhiteSpace(boundLayer))
        {
            var pads = Document.Cad.Pads
                .Where(p => !Document.IsEffectivelyHidden(p.Id))
                .Where(p => string.Equals(p.Layer, boundLayer, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (pads.Count > 0)
            {
                return new CadPadSet(pads);
            }
        }

        if (RecalcBoundsOnLayerFilter)
        {
            return BuildFilteredCadPadSet();
        }

        if (Document.Edit.AutoHiddenDuplicateCadPadIds.Count == 0)
        {
            return Document.Cad;
        }

        return Document.BuildActiveCad();
    }

    internal bool ApplyRegularSourceLayerAutoHidePolicy(bool filterCadPads = true)
    {
        var shown = LayerToggles.Where(toggle => toggle.IsSelected && IsReferenceLayer(toggle.Name)).ToList();
        if (shown.Count == 0)
        {
            return false;
        }

        using (_layerOperations.Suppression.EnterLayerToggleChange())
        {
            shown.ForEach(static toggle => toggle.IsSelected = false);
        }

        _layerOperations.MarkUnsaved();
        if (filterCadPads)
        {
            FilterCadPadsByLayer();
        }

        DxfEdit.RefreshLayerCategoryRows();
        _layerOperations.Logger.Info(CultureInfo.InvariantCulture, "Auto-hidden regular source layer from CAD view: {0}", ReferenceLayerName);
        return true;
    }

    /// <summary>Explains why a pad move would break a correct reference layer, or returns null when it may go ahead.</summary>
    internal string? DescribeBlockedPadMove(CadPadSet moved)
    {
        if (ReferenceLayerName is null || ValidateRegularSource(Document.Cad).Source.State != DxfRegularSourceState.Ready)
        {
            return null;
        }

        var (after, x, y) = ValidateRegularSource(moved);
        return after.State == DxfRegularSourceState.Ready
            ? null
            : $"DXF edit: nothing changed. Regular source layer '{ReferenceLayerName}' needs {x * y} pads and would have {after.PadCount}.";
    }

    private (DxfRegularSourceValidation Source, int X, int Y) ValidateRegularSource(CadPadSet? cad)
    {
        var settings = _layerOperations.ReadRegularSource();
        var x = Math.Max(1, (int)Math.Round(settings.X));
        var y = Math.Max(1, (int)Math.Round(settings.Y));
        var cascade = Math.Max(1, (int)Math.Round(settings.Cascade));
        return (GridSourceRules.ValidateDxfLayer(
            cad, SelectedRegularSourceLayerOption?.Name, Document.BuildEffectiveHiddenIds(), x, y, cascade), x, y);
    }

    internal void RefreshDxfRegularSourceHint()
    {
        if (_layerOperations.ReadRegularSource().Mode != RegularSourceMode.FromDxfLayer)
        {
            DxfRegularSourceHint = string.Empty;
            return;
        }

        var layerName = SelectedRegularSourceLayerOption?.Name;
        var (source, x, y) = ValidateRegularSource(Document.Cad);
        DxfRegularSourceHint = source.State switch
        {
            DxfRegularSourceState.MissingDxf => "DXF regular source: load DXF first.",
            DxfRegularSourceState.MissingLayer => "DXF regular source: select a regular layer.",
            DxfRegularSourceState.NoVisiblePads => $"Regular layer '{layerName}' has no visible pads.",
            DxfRegularSourceState.CountMismatch => source.MismatchHint!,
            _ => $"Regular layer '{layerName}': pads={source.Pads!.Count}, matches X*Y={x}*{y}.",
        };
    }

    internal void InitializeLayerSelectionOptions()
    {
        using (_layerOperations.Suppression.EnterBoundLayerSelectionChange())
        {
            BoundLayerOptions.Add(new BoundLayerOption(null, "Auto (visible layers)"));
            SelectedBoundLayerOption = BoundLayerOptions[0];
        }
        using (_layerOperations.Suppression.EnterRegularSourceLayerSelectionChange())
        {
            RegularSourceLayerOptions.Add(new RegularSourceLayerOption(null, "Select layer"));
            SelectedRegularSourceLayerOption = RegularSourceLayerOptions[0];
        }
    }
}
