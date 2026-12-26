using System.Globalization;
using FreeformHelper.Domain.Notch;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Services;

public readonly record struct NotchExportSelectionSummarySnapshot(
    int AllRowCount,
    int VisibleCount,
    int SelectedCount,
    int V22RowCount,
    int TransferRowCount,
    int WarningRowCount,
    int LegacyRowCount,
    int CadLinkedRowCount,
    int CadMissingRowCount,
    string DistributionText,
    string ExportButtonText,
    bool HasSelection,
    int VisibleSelectedCount)
{
    /// <summary>Gets whether the current filters leave any rows visible.</summary>
    public bool HasRows => VisibleCount > 0;

    /// <summary>Gets the selected and visible counts in the current version scope.</summary>
    public string SummaryText => $"Selected {SelectedCount}/{AllRowCount} rows · shown {VisibleCount}.";

    /// <summary>Gets the selected rows outside the visible groups.</summary>
    public int HiddenSelectedRowCount => SelectedCount - VisibleSelectedCount;

    public bool HasHiddenSelectedRows => HiddenSelectedRowCount > 0;

    public string HiddenSelectedRowsHintText => HiddenSelectedRowCount switch
    {
        0 => string.Empty,
        1 => "1 hidden row is exported too",
        _ => $"{HiddenSelectedRowCount.ToString(CultureInfo.InvariantCulture)} hidden rows are exported too",
    };
}

public static class NotchExportSelectionSummaryProjector
{
    /// <summary>Summarizes the current scope and returns all selected export rows, including hidden rows.</summary>
    public static NotchExportSelectionSummarySnapshot Build(
        IReadOnlyList<NotchExportRowItemViewModel> allRows,
        (int Count, int Selected) visible,
        NotchAlgorithmVersion? selectedVersion,
        out NotchExportRowItemViewModel[] selectedRows)
    {
        ArgumentNullException.ThrowIfNull(allRows);
        NotchExportRowItemViewModel[] scopedRows = allRows
            .Where(row => NotchExportSelectionProjectionBuilder.MatchesSelectedVersion(row, selectedVersion))
            .ToArray();
        selectedRows = scopedRows
            .Where(row => NotchExportSelectionProjectionBuilder.IsSelectedForExport(row, selectedVersion))
            .ToArray();
        int allRowCount = scopedRows.Length;
        var selectedCount = selectedRows.Length;
        var v22RowCount = scopedRows.Count(static row => row.Row.Version == NotchAlgorithmVersion.V22);
        var transferRowCount = scopedRows.Count(static row => row.IsTransferRow);
        var warningRowCount = scopedRows.Count(static row => row.IsStatusWarning);
        var legacyRowCount = scopedRows.Count(static row => row.IsStatusLegacy);
        var cadLinkedRowCount = scopedRows.Count(static row => row.Row.CadPadId.HasValue);
        var cadMissingRowCount = allRowCount - cadLinkedRowCount;

        var distributionText =
            $"v2.2 {v22RowCount} · warning {warningRowCount} · legacy {legacyRowCount} · CAD linked {cadLinkedRowCount} · no CAD {cadMissingRowCount}";
        var hasSelection = selectedCount > 0;
        var exportButtonText = hasSelection ? $"Export {selectedCount} rows" : "Export selected";

        return new NotchExportSelectionSummarySnapshot(
            AllRowCount: allRowCount,
            VisibleCount: visible.Count,
            SelectedCount: selectedCount,
            V22RowCount: v22RowCount,
            TransferRowCount: transferRowCount,
            WarningRowCount: warningRowCount,
            LegacyRowCount: legacyRowCount,
            CadLinkedRowCount: cadLinkedRowCount,
            CadMissingRowCount: cadMissingRowCount,
            DistributionText: distributionText,
            ExportButtonText: exportButtonText,
            HasSelection: hasSelection,
            VisibleSelectedCount: visible.Selected);
    }
}
