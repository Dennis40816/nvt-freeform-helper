// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchWorkspaceViewModel
{
    private NotchPreviewCollection _notchCanvasPreviewItems = NotchPreviewCollection.CreateEmpty();

    internal NotchPreviewCollection NotchCanvasPreviewItems
    {
        get => _notchCanvasPreviewItems;
        set
        {
            if (ReferenceEquals(_notchCanvasPreviewItems.Items, value.Items))
            {
                return;
            }

            OnPropertyChanging();
            _notchCanvasPreviewItems = value;
            _previewOperations.ItemsChanged(value);
            OnPropertyChanged();
        }
    }

    internal void RefreshNotchCanvasPreview(bool showStatus)
    {
        if (!_previewOperations.ReadShowPreview())
        {
            ClearNotchCanvasPreview();
            return;
        }

        if (!_previewOperations.ReadHasGrid())
        {
            ClearNotchCanvasPreview();
            if (showStatus) _previewOperations.SetStatus("Notch 2.2 preview: build grid first.");
            return;
        }

        var selectedCadIds = GetSelectedCadIdsForPreview();
        if (selectedCadIds.Count == 0)
        {
            ClearNotchCanvasPreview();
            if (showStatus) _previewOperations.SetStatus("Notch 2.2 preview: select at least one CAD pad.");
            return;
        }

        if (!_previewOperations.EnsureWorkflowStep(showStatus))
        {
            ClearNotchCanvasPreview();
            return;
        }

        var execution = _previewOperations.ReadExecution();
        var preview = execution.Run(() => BuildSelectedCadNotchPreviewItems(selectedCadIds));
        if (!execution.CanPublish(preview)) return;
        // Status reads the projected snapshot, independently of collection publication callbacks.
        var items = preview.Value.Items.ToList();
        if (items.Count == 0)
        {
            ClearNotchCanvasPreview();
            if (!execution.TryComplete(preview)) return;
            if (showStatus)
            {
                _previewOperations.SetStatus("Notch 2.2 preview: selected CAD has no effective To Full result.");
                _previewOperations.CompleteWorkflowStep();
            }
            return;
        }

        NotchCanvasPreviewItems = preview.Value;
        _previewOperations.InvalidateCanvas();
        if (!execution.TryComplete(preview)) return;

        if (showStatus)
        {
            var enabledCount = items.Count(static item => item.IsToFullEnabled);
            var disabledCount = items.Count - enabledCount;
            var scopeText = items.Count == 1
                ? $"CAD {items[0].CadPadId}"
                : $"{items.Count} selected CAD pads";
            var toFullState = disabledCount == 0
                ? "Expand to empty effective ON"
                : $"Expand to empty mixed ({enabledCount} ON, {disabledCount} OFF)";
            _previewOperations.SetStatus($"Notch 2.2 preview updated: {scopeText}, {toFullState}.");
            _previewOperations.CompleteWorkflowStep();
        }
    }

    private List<int> GetSelectedCadIdsForPreview()
    {
        var selection = _previewOperations.ReadSelection();
        if (selection.SelectedCadIds.Count == 0)
        {
            return [];
        }

        var orderedIds = new List<int>();
        foreach (var cadPadId in selection.CadPadIds)
        {
            if (selection.SelectedCadIds.Contains(cadPadId))
            {
                orderedIds.Add(cadPadId);
            }
        }

        return orderedIds.Count > 0
            ? orderedIds
            : selection.SelectedCadIds.OrderBy(static id => id).ToList();
    }

    private NotchPreviewCollection BuildSelectedCadNotchPreviewItems(IReadOnlyList<int> selectedCadIds)
    {
        var items = NotchPreviewCollection.CreateEmpty();
        foreach (var input in _previewOperations.ResolveSelectedCad(selectedCadIds))
        {
            var resolved = input.Resolved;
            var compensation = resolved.Compensation;
            if (!compensation.IsToFullEnabled)
            {
                continue;
            }

            items.Add(
                cadPadId: input.CadPadId,
                toRegularRatio: compensation.ToRegularRatio,
                toFullRatio: compensation.ToFullRatio,
                isToFullEnabled: compensation.IsToFullEnabled,
                toFullSeedPolygons: resolved.Stage1SeedPolygons,
                toFullCandidatePolygons: resolved.Stage2CandidatePolygons,
                toFullPolygons: compensation.ToFullPolygons,
                toFullFinalOutlinePolygons: resolved.Stage3FinalOutlinePolygons);
        }

        return items;
    }

    internal void ClearNotchCanvasPreview()
    {
        if (NotchCanvasPreviewItems.Items.Count == 0)
        {
            return;
        }

        NotchCanvasPreviewItems = NotchPreviewCollection.CreateEmpty();
        _previewOperations.InvalidateCanvas();
    }
}
