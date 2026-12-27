// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels.Selection;

/// <summary>Owns summary publication and the ordered selection workflow. Reads the accepted membership. UI thread only.</summary>
internal sealed class SelectionOwner
{
    private readonly SelectionInteractionPorts _interaction;
    private readonly SelectionManualPorts _manual;
    private readonly SelectionInspectorPorts _inspector;
    private readonly SelectionTimingRecorder _timings = new();
    private SelectionSummary _summaryResult = SelectionSummary.Initial;

    public SelectionOwner(
        SelectionInteractionPorts interaction,
        SelectionManualPorts manual,
        SelectionInspectorPorts inspector,
        SelectionLocator locator,
        SelectionPreviewRefreshOwner preview)
    {
        _interaction = interaction;
        _manual = manual;
        _inspector = inspector;
        RegularSelection = new(interaction.AcceptedRegularIndices);
        Locator = locator;
        Preview = preview;
    }

    public SelectionState RegularSelection { get; }
    public SelectionLocator Locator { get; }
    public SelectionPreviewRefreshOwner Preview { get; }

    // DXF edits use the complete selection. Workflow and inspector inputs only include sensor IDs.
    public IReadOnlySet<int> SelectedCadPadIds
    {
        get
        {
            IReadOnlySet<int> ids = _interaction.AcceptedCadIds;
            IReadOnlyDictionary<int, CadPad> referencePads = _interaction.ReadReferencePads();
            return ids.Any(referencePads.ContainsKey)
                ? ids.Where(id => !referencePads.ContainsKey(id)).ToHashSet()
                : ids;
        }
    }

    public IReadOnlyCollection<int> SelectedRegularPadIndices => RegularSelection.RegularIndices;
    public int SelectedPadCount => _interaction.AcceptedCadIds.Count + RegularSelection.RegularIndices.Count;

    public SelectionSummary SummaryResult
    {
        get => _summaryResult;
        set
        {
            if (_summaryResult == value)
            {
                return;
            }

            SelectionSummary previous = _summaryResult;
            _interaction.PropertyChanging("SelectionSummaryResult");
            _summaryResult = value;
            RaiseTextChanged(previous.CadSelectionText, value.CadSelectionText, nameof(value.CadSelectionText));
            RaiseTextChanged(previous.RegularSelectionText, value.RegularSelectionText, nameof(value.RegularSelectionText));
            RaiseTextChanged(previous.SelectionDetailText, value.SelectionDetailText, nameof(value.SelectionDetailText));
            _interaction.PropertyChanged("SelectionSummaryResult");
        }
    }

    public string QuickFocusQueryText
    {
        get => _interaction.ReadQuickFocusQuery();
        set
        {
            if (_interaction.ReadQuickFocusQuery() == value)
            {
                return;
            }

            _interaction.PropertyChanging(nameof(QuickFocusQueryText));
            _interaction.WriteQuickFocusQuery(value);
            _interaction.PropertyChanged(nameof(QuickFocusQueryText));
        }
    }

    public SelectionTimings GetLastSelectionTimings()
    {
        return _timings.Last;
    }

    public void ApplyCanvasSelection(IReadOnlyList<int> cadPadIds, IReadOnlyList<int> regularPadIndices)
    {
        _interaction.ApplyCanvasSelection(cadPadIds, regularPadIndices);
    }

    public void ClearSelection()
    {
        if (!_interaction.CanClearSelection())
        {
            return;
        }

        _interaction.ClearSelection();
    }

    public void PublishAcceptedSelection()
    {
        long selectionRevision = _inspector.NextSelectionRevision();
        Stopwatch selectionSw = Stopwatch.StartNew();
        long summaryStartMs = selectionSw.ElapsedMilliseconds;
        UpdateSelectedRangeSummary();
        long summaryDurationMs = selectionSw.ElapsedMilliseconds - summaryStartMs;

        _interaction.PropertyChanged(nameof(SelectedCadPadIds));
        _interaction.PropertyChanged(nameof(SelectedRegularPadIndices));
        _interaction.PropertyChanged("HasPadInspectorMultiSelection");
        _interaction.PropertyChanged("PadInspectorSelectionSummaryText");
        _interaction.PropertyChanged("HasNoPadInspectorSummary");
        _interaction.NotifyDxfEditActions();
        long inspectorStartMs = selectionSw.ElapsedMilliseconds;
        UpdateInspectorSnapshotFromSelection(selectionRevision);
        long inspectorDurationMs = selectionSw.ElapsedMilliseconds - inspectorStartMs;

        long notchPreviewDurationMs = 0;
        int previewSensorCount = _interaction.ReadGrid() is null ? 0 : SelectedCadPadIds.Count;
        if (previewSensorCount > 0)
        {
            long previewStartMs = selectionSw.ElapsedMilliseconds;
            if (previewSensorCount == 1)
            {
                Preview.Cancel();
                _interaction.RefreshPreview();
            }
            else
            {
                Preview.Queue();
            }

            notchPreviewDurationMs = selectionSw.ElapsedMilliseconds - previewStartMs;
        }
        else
        {
            Preview.Cancel();
            _interaction.ClearPreview();
        }

        long totalDurationMs = selectionSw.ElapsedMilliseconds;
        _timings.Record(summaryDurationMs, inspectorDurationMs, notchPreviewDurationMs, totalDurationMs);
        _interaction.LogTimings(_timings.Last);
    }

    public void UpdateSelectedRangeSummary()
    {
        SelectionSummary summary = SelectionSummaryUseCase.Compute(
            _interaction.ReadGrid(), SelectedCadPadIds, RegularSelection.RegularIndices);
        IReadOnlySet<int> selected = _interaction.AcceptedCadIds;
        int referenceCount = selected.Count - summary.CadCount;
        if (referenceCount > 0)
        {
            summary = summary with
            {
                ReferenceCount = referenceCount,
                ReferencePad = SelectedPadCount == 1 ? _interaction.ReadReferencePads()[selected.First()] : null,
            };
        }

        SummaryResult = summary;
        SetManualRangeInputs(summary.ManualRowsRange, summary.ManualColsRange);
        _manual.SetRangeError(summary.ManualRangeError);
        SetManualSizeInputs(summary.PendingWidth, summary.PendingHeight);
        _manual.SetWidthMixed(summary.WidthMixed);
        _manual.SetHeightMixed(summary.HeightMixed);
    }

    public void RefreshInspectorFromSelection()
    {
        long selectionRevision = _inspector.NextSelectionRevision();
        UpdateInspectorSnapshotFromSelection(selectionRevision);
    }

    private void UpdateInspectorSnapshotFromSelection(long selectionRevision)
    {
        if (_inspector.HasMultiSelection())
        {
            // Keep multi-selection updates lightweight during box drag.
            _inspector.CancelCad(true);
            _inspector.CancelRegular(true);
            _inspector.SetSnapshot(null);
            return;
        }

        IReadOnlySet<int> sensors = SelectedCadPadIds;
        if (sensors.Count == 1)
        {
            _inspector.CancelRegular(true);
            int cadId = sensors.First();
            _inspector.SetSnapshot(_inspector.BuildCad(cadId));
            _inspector.QueueCad(cadId, selectionRevision);
            return;
        }

        _inspector.CancelCad(true);
        if (RegularSelection.RegularIndices.Count == 1)
        {
            int selectedRegularIndex = RegularSelection.RegularIndices.First();
            RegularPad? primaryRegular = _interaction.ReadRegularPads().FirstOrDefault(pad => pad.Index == selectedRegularIndex);
            if (primaryRegular is not null)
            {
                _inspector.SetSnapshot(_inspector.BuildRegular(primaryRegular.RegularPadId));
                _inspector.QueueRegular(primaryRegular.RegularPadId, selectionRevision);
                return;
            }
        }

        _inspector.CancelRegular(true);
        _inspector.SetSnapshot(null);
    }

    private void SetManualRangeInputs(string rows, string cols)
    {
        (string Rows, string Cols) current = _manual.ReadRanges();
        if (current.Rows == rows && current.Cols == cols)
        {
            return;
        }

        using (_manual.SuppressManualSizing())
        {
            using (_manual.SuppressUndo())
            {
                _manual.SetRows(rows);
                _manual.SetCols(cols);
            }
        }

        _manual.UpdateRangeStatus();
    }

    private void SetManualSizeInputs(decimal width, decimal height)
    {
        (decimal Width, decimal Height) current = _manual.ReadSizes();
        if (current.Width == width && current.Height == height)
        {
            return;
        }

        using (_manual.SuppressManualSizing())
        {
            using (_manual.SuppressUndo())
            {
                _manual.SetWidth(width);
                _manual.SetHeight(height);
            }
        }

        _manual.SetWidthMixed(false);
        _manual.SetHeightMixed(false);
    }

    private void RaiseTextChanged(string oldValue, string newValue, string propertyName)
    {
        if (!EqualityComparer<string>.Default.Equals(oldValue, newValue))
        {
            _interaction.PropertyChanged(propertyName);
        }
    }
}
