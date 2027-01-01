// Copyright (c) 2026 Dennis Liu. All rights reserved.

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

    internal IReadOnlyDictionary<int, CadPad> ReferencePads { get; private set; } = new Dictionary<int, CadPad>();

    public IReadOnlyDictionary<int, CadPad>? VisibleReferencePads =>
        LayerToggles.Any(static row => row.IsReference && row.IsSelected) ? ReferencePads : null;

    internal void RefilterForRegularSource()
    {
        // The settings plan already schedules a rebuild with fit.
        if (Document.Cad is not null && (ReferenceLayerName is not null || LayerToggles.Any(static row => row.IsReference)))
        {
            FilterCadPads(rebuildBounds: false);
        }

        NotifyCadLayerAggregateStateChanged();
    }

    internal void FilterCadPadsByLayer() => FilterCadPads(RecalcBoundsOnLayerFilter);

    internal void FilterCadPads(bool rebuildBounds)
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
            DxfEdit.ClearDxfEditLayerOptions();
            InvalidateMatchAfterFilter();
            return;
        }

        try
        {
            var visiblePads = BuildVisibleCadPads(Document.Cad);
            // The canvas draws both lists together, so a pad that left the reference layer must leave that list first.
            if (visiblePads.Any(pad => ReferencePads.ContainsKey(pad.Id)))
            {
                RefreshDxfRegularSourceHint();
            }

            // The indices read the match, so drop the old match before they are rebuilt.
            _layerOperations.ClearPadMatchResult();
            IndexMapping.Assignment.UpdateCadOutputFwDiffIndexing(visiblePads);
            InvalidateMatchAfterFilter();

            // If configured, trigger a grid rebuild when layer filters change (as bounds might change).
            // Suppress during bulk loads; callers will request an explicit rebuild.
            if (rebuildBounds && !_layerOperations.Suppression.IsSettingsLoadingActive)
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
        ResetDxfOverlap();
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

    /// <summary>Explains why a pad edit would break a correct reference layer, or returns null when it may go ahead.</summary>
    internal string? DescribeBlockedPadEdit(CadPadSet proposed, IReadOnlySet<int>? proposedHidden)
    {
        if (ReferenceLayerName is null || ValidateRegularSource(Document.Cad).Source.State != DxfRegularSourceState.Ready)
        {
            return null;
        }

        var (after, x, y) = ValidateRegularSource(proposed, proposedHidden);
        return after.State == DxfRegularSourceState.Ready
            ? null
            : $"DXF edit: nothing changed. Reference layer '{ReferenceLayerName}' needs {x * y} pads and would have {after.PadCount}.";
    }

    private (DxfRegularSourceValidation Source, int X, int Y) ValidateRegularSource(CadPadSet? cad, IReadOnlySet<int>? proposedHidden = null)
    {
        var settings = _layerOperations.ReadRegularSource();
        var x = Math.Max(1, (int)Math.Round(settings.X));
        var y = Math.Max(1, (int)Math.Round(settings.Y));
        var cascade = Math.Max(1, (int)Math.Round(settings.Cascade));
        return (GridSourceRules.ValidateDxfLayer(
            cad, SelectedRegularSourceLayerOption?.Name, proposedHidden ?? Document.BuildEffectiveHiddenIds(), x, y, cascade), x, y);
    }

    internal void RefreshDxfRegularSourceHint()
    {
        if (_layerOperations.ReadRegularSource().Mode != RegularSourceMode.FromDxfLayer)
        {
            PublishReferencePads(null, null);
            DxfRegularSourceHint = string.Empty;
            return;
        }

        var layerName = SelectedRegularSourceLayerOption?.Name;
        var (source, x, y) = ValidateRegularSource(Document.Cad);
        var warning = source.State is DxfRegularSourceState.CountMismatch or DxfRegularSourceState.NoVisiblePads
            ? $"Needs {x * y} pads, has {source.PadCount}"
            : null;
        PublishReferencePads(source.Pads, warning);
        DxfRegularSourceHint = source.State switch
        {
            DxfRegularSourceState.MissingDxf => "DXF regular source: load DXF first.",
            DxfRegularSourceState.MissingLayer => "DXF regular source: select a reference layer.",
            DxfRegularSourceState.NoVisiblePads => $"Reference layer '{layerName}' has no visible pads.",
            DxfRegularSourceState.CountMismatch => source.MismatchHint!,
            _ => $"Reference layer '{layerName}': pads={source.Pads!.Count}, matches X*Y={x}*{y}.",
        };
    }

    private void PublishReferencePads(IReadOnlyList<CadPad>? pads, string? warning)
    {
        ReferencePads = (pads ?? []).ToDictionary(static pad => pad.Id);
        foreach (var row in LayerToggles)
        {
            row.IsReference = IsReferenceLayer(row.Name);
            row.ReferenceWarning = row.IsReference ? warning : null;
        }

        OnPropertyChanged(nameof(VisibleReferencePads));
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
