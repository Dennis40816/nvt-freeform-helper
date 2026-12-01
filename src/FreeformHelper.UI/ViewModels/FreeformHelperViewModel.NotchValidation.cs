using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// Step 5 notch quick validation readers and root compatibility entries.
/// </summary>
public sealed partial class FreeformHelperViewModel
{
    private void UseSelectedRegularForNotchValidation() => NotchWorkspace.UseSelectedRegularForNotchValidation();

    private void AnalyzeNotchValidation() => NotchWorkspace.AnalyzeNotchValidation();

    private void ClearNotchValidation() => NotchWorkspace.ClearNotchValidation();

    private void ClearNotchValidationCollections() => NotchWorkspace.ClearNotchValidationCollections();

    private void FocusNotchValidationItem(NotchValidationDisplayItem item) => NotchWorkspace.FocusNotchValidationItem(item);

    private bool TryBuildNotchValidationTrace(int regularPadId, out NotchValidationTraceInput trace, out string failureMessage)
    {
        trace = default!;
        if (!TryGetNotchValidationReportForRegularPad(regularPadId, out var report, out var nullDiffValue,
                out _, out failureMessage))
        {
            return false;
        }

        var rows = NotchValidationTraceService.BuildTrace(report, RegularPads, nullDiffValue);
        trace = new NotchValidationTraceInput(report.RegularPadId, report.IcIndex, report.DiffIndex,
            report.DirectRows.Count, report.IncomingRows.Count, report.OutgoingRows.Count,
            rows.AllRows, rows.DirectRows, rows.IncomingRows, rows.OutgoingRows);
        return true;
    }

    private void InvalidateNotchValidationCache()
    {
        _notchValidationSession.Invalidate();
        ClearNotchValidationCollections();
    }

    public bool TryGetNotchValidationReportForRegularPad(
        int regularPadId,
        out NotchValidationReport report,
        out int nullDiffValue,
        out string failureCode,
        out string failureMessage)
    {
        _projectFile.Settings.ValidateOrThrow();
        report = default!;
        nullDiffValue = _projectFile.Settings.Notch.NullValue;
        failureCode = string.Empty;
        failureMessage = string.Empty;

        var success = _notchValidationSession.TryBuildReport(
            _grid,
            _notchCache.LastGeneratedTable,
            regularPadId,
            nullDiffValue,
            out var result);
        report = result.Report!;
        failureCode = result.FailureCode;
        failureMessage = result.FailureMessage;
        if (result.BucketResult is { WasRebuilt: true } bucketResult)
        {
            _logger.Info(CultureInfo.InvariantCulture, "Validation bucket rebuilt: tableRows={0}, null={1}, elapsed={2}ms.",
                _notchCache.LastGeneratedTable!.Rows.Count,
                nullDiffValue,
                bucketResult.ElapsedMilliseconds);
        }

        return success;
    }

    private int? GetPrimarySelectedRegularPadIdForNotchValidation()
    {
        if (_selection.RegularIndices.Count == 0)
        {
            return null;
        }

        foreach (var regularPad in RegularPads)
        {
            if (_selection.RegularIndices.Contains(regularPad.Index))
            {
                return regularPad.RegularPadId;
            }
        }

        return null;
    }
}
