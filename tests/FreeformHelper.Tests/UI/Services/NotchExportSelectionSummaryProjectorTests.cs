using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchExportSelectionSummaryProjectorTests
{

    [Fact]
    public void Build_ProjectsScopedCountsAndTexts()
    {
        var rows = BuildRows();
        rows[1].IsSelected = false;
        var visibleRows = new[] { rows[0], rows[1] };

        var snapshot = NotchExportSelectionSummaryProjector.Build(
            rows,
            (visibleRows.Length, visibleRows.Count(static row => row.IsSelected)),
            NotchAlgorithmVersion.V22,
            out NotchExportRowItemViewModel[] selectedRows);

        Assert.Same(rows[0], Assert.Single(selectedRows));
        Assert.Equal(2, snapshot.AllRowCount);
        Assert.Equal(2, snapshot.VisibleCount);
        Assert.Equal(1, snapshot.SelectedCount);
        Assert.Equal(2, snapshot.V22RowCount);
        Assert.Equal(1, snapshot.TransferRowCount);
        Assert.Equal(1, snapshot.WarningRowCount);
        Assert.Equal(0, snapshot.LegacyRowCount);
        Assert.Equal(1, snapshot.CadLinkedRowCount);
        Assert.Equal(1, snapshot.CadMissingRowCount);
        Assert.Equal("Selected 1/2 rows · shown 2.", snapshot.SummaryText);
        Assert.Equal("Export 1 rows", snapshot.ExportButtonText);
        Assert.True(snapshot.HasRows);
        Assert.True(snapshot.HasSelection);
    }

    [Fact]
    public void Build_NoSelection_UsesDefaultExportText()
    {
        var rows = BuildRows();
        foreach (var row in rows)
        {
            row.IsSelected = false;
        }

        var snapshot = NotchExportSelectionSummaryProjector.Build(
            rows,
            (0, 0),
            selectedVersion: null,
            out NotchExportRowItemViewModel[] selectedRows);

        Assert.Empty(selectedRows);
        Assert.Equal("Export selected", snapshot.ExportButtonText);
        Assert.False(snapshot.HasRows);
        Assert.False(snapshot.HasSelection);
    }

    private static List<NotchExportRowItemViewModel> BuildRows()
    {
        return NotchExportSelectionTestData.CreateRowItems(new NotchTable(new[]
        {
            NotchExportSelectionTestData.CreateNoOpRow(),
            NotchExportSelectionTestData.CreateLinkedRow(cadPadId: null, comment: "warn"),
            NotchExportSelectionTestData.CreateLegacyRow(),
        }));
    }
}
