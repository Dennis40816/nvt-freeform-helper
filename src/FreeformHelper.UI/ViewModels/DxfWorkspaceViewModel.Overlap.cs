// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
    private int _overlapInputRevision;

    internal void ResetDxfOverlap()
    {
        _overlapInputRevision++;
        DxfOverlapResult = DxfOverlapResult.CreateNotRun();
    }

    /// <summary>
    /// Performs a quality check on the loaded DXF data to detect duplicate and overlapping pads.
    /// Updates UI properties with a summary of findings and detailed issues.
    /// </summary>
    internal async Task CheckDxfQualityAsync(bool isLoaded, IReadOnlyList<CadPad> pads, DxfOverlapOperations operations)
    {
        if (!isLoaded)
        {
            SetDxfOverlapEmptyResult("DXF check: no DXF loaded.");
            operations.SetStatus(DxfOverlapSummary);
            operations.Logger.Debug(CultureInfo.InvariantCulture, "DXF overlap check skipped: no DXF loaded.");
            return;
        }
        if (pads.Count == 0)
        {
            SetDxfOverlapEmptyResult("DXF check: no CAD output pads (all layers off).");
            operations.SetStatus(DxfOverlapSummary);
            operations.Logger.Debug(CultureInfo.InvariantCulture, "DXF overlap check skipped: no CAD output pads.");
            return;
        }

        // The input can change while the spinner opens or while the analyzer runs.
        var revision = _overlapInputRevision;
        await operations.RunProgressAsync(
            operationName: "DXF overlap check",
            setBusy: busy => IsCheckingDxfOverlap = busy,
            setProgress: progress => DxfOverlapProgress = progress,
            onStart: () =>
            {
                if (revision != _overlapInputRevision) return;
                DxfOverlapResult = DxfOverlapResult with { Summary = "DXF check: running..." };
                operations.SetStatus(DxfOverlapSummary);
                operations.Logger.Info(CultureInfo.InvariantCulture, "DXF overlap check started (visible pads={0}).", pads.Count);
            },
            operationAsync: reportProgress => CheckOverlapAsync(pads, revision, operations, reportProgress),
            onError: ex =>
            {
                SetDxfOverlapEmptyResult("DXF check failed.");
                operations.SetStatusError("DXF overlap check failed", ex);
                operations.Logger.Error(ex, "DXF overlap check failed.");
            });
    }

    private async Task CheckOverlapAsync(
        IReadOnlyList<CadPad> pads, int revision, DxfOverlapOperations operations, Action<double> reportProgress)
    {
        var cad = new CadPadSet(pads);
        var report = await Task.Run(() =>
            Application.Services.DxfOverlapAnalyzer.Analyze(
                cad,
                maxSamples: 300,
                reportProgress: reportProgress));

        if (revision != _overlapInputRevision) return;

        var highlightedIds = report.SampleIssues
            .SelectMany(issue => new[] { issue.PadAId, issue.PadBId })
            .Distinct()
            .OrderBy(id => id)
            .ToList();
        DxfOverlapResult = new DxfOverlapResult(
            DxfOverlapSummary,
            new ObservableCollection<string>(report.SampleIssues.Select(issue => issue.BuildMessage())),
            new ObservableCollection<int>(highlightedIds),
            highlightedIds);

        if (!report.HasIssues)
        {
            DxfOverlapResult = DxfOverlapResult with { Summary = "DXF check: no overlaps detected." };
            operations.SetStatus(DxfOverlapSummary);
            operations.Logger.Info(CultureInfo.InvariantCulture, "DXF check: no overlaps detected (pads={0}).", report.PadCount);
            return;
        }

        DxfOverlapResult = DxfOverlapResult with { Summary = $"DXF warnings: {report.Summary}." };
        operations.SetStatus(DxfOverlapSummary);
        operations.Logger.Warn(CultureInfo.InvariantCulture, "DXF quality warnings: {0}", report.Summary);
        foreach (var issue in report.SampleIssues)
        {
            operations.Logger.Warn(CultureInfo.InvariantCulture, "DXF issue: {0}", issue.BuildMessage());
        }
    }

    internal void SelectDxfOverlapPads(DxfOverlapOperations operations)
    {
        var ids = DxfOverlapHighlightedCadIds.Count > 0
            ? DxfOverlapHighlightedCadIds.ToList()
            : DxfOverlapResult.LastCadIds.ToList();

        if (ids.Count == 0)
        {
            operations.SetStatus("DXF check: no overlap result.");
            return;
        }

        if (DxfOverlapHighlightedCadIds.Count == 0)
        {
            DxfOverlapResult = DxfOverlapResult with { HighlightedCadIds = new ObservableCollection<int>(ids) };
        }

        operations.SelectPads(ids);
        operations.SetStatus($"DXF check: highlight + select ({ids.Count} pads).");
        operations.Logger.Debug(CultureInfo.InvariantCulture, "DXF overlap highlight + select applied (count={0}).", ids.Count);
    }

    internal void ClearDxfOverlapHighlights(DxfOverlapOperations operations)
    {
        operations.ClearSelection();
        DxfOverlapResult = DxfOverlapResult with { HighlightedCadIds = new ObservableCollection<int>() };
        operations.SetStatus("DXF check: highlight cleared.");
        operations.Logger.Debug(CultureInfo.InvariantCulture, "DXF overlap highlight + selection cleared.");
    }

    internal async Task ShowDxfOverlapDetailsAsync(DxfOverlapOperations operations)
    {
        if (OpenDxfOverlapReportAsync is null)
        {
            operations.SetStatus("DXF overlap details: view handler not wired.");
            operations.Logger.Warn(CultureInfo.InvariantCulture, "DXF overlap details requested but view handler is not wired.");
            return;
        }

        var detailLines = DxfOverlapIssues.ToList();
        if (detailLines.Count == 0)
        {
            detailLines = new List<string> { "No overlap issues." };
        }

        operations.Logger.Debug(CultureInfo.InvariantCulture, "DXF overlap details opened (issues={0}).", detailLines.Count);
        await OpenDxfOverlapReportAsync(new DxfOverlapReportViewModel(DxfOverlapSummary, detailLines));
    }

    private void SetDxfOverlapEmptyResult(string summary)
    {
        DxfOverlapResult = DxfOverlapResult.CreateNotRun() with { Summary = summary };
    }
}
