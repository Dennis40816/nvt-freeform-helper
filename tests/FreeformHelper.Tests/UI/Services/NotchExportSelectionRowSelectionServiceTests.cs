using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchExportSelectionRowSelectionServiceTests
{

    [Fact]
    public void SelectVisibleOnly_KeepsOnlyVisibleRowsSelected()
    {
        var allRows = BuildRows();
        var visibleRows = new[] { allRows[1], allRows[3] };

        NotchExportSelectionRowSelectionService.SelectVisibleOnly(allRows, visibleRows);

        Assert.False(allRows[0].IsSelected);
        Assert.True(allRows[1].IsSelected);
        Assert.False(allRows[2].IsSelected);
        Assert.True(allRows[3].IsSelected);
    }

    [Fact]
    public void SetGroupSelection_AppliesSelectionFlagToGroupRows()
    {
        var rows = BuildRows();
        rows[0].IsSelected = false;
        rows[1].IsSelected = false;

        NotchExportSelectionRowSelectionService.SetGroupSelection(rows.Take(2).ToArray(), selected: true);

        Assert.True(rows[0].IsSelected);
        Assert.True(rows[1].IsSelected);
        Assert.True(rows[2].IsSelected);
        Assert.True(rows[3].IsSelected);
    }

    [Fact]
    public void SetWorkspaceLinkedRowsSelected_OnlyTouchesWorkspaceRows()
    {
        var rows = BuildRows();
        var linkedRows = new[] { rows[0], rows[2] };

        NotchExportSelectionRowSelectionService.SetWorkspaceLinkedRowsSelected(linkedRows, selected: false);

        Assert.False(rows[0].IsSelected);
        Assert.True(rows[1].IsSelected);
        Assert.False(rows[2].IsSelected);
        Assert.True(rows[3].IsSelected);
    }

    private static List<NotchExportRowItemViewModel> BuildRows() =>
        NotchExportSelectionTestData.BuildLinkedRows(includeLegacy: true);
}
