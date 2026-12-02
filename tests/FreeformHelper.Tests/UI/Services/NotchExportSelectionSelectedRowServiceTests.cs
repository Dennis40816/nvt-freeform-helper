using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchExportSelectionSelectedRowServiceTests
{
    [Fact]
    public void ResolveProjectedSelectedRow_PrefersWorkspaceLinkedFirst()
    {
        var rows = BuildRows();
        var selected = NotchExportSelectionSelectedRowService.ResolveProjectedSelectedRow(
            selectedBefore: rows[2],
            visibleRows: rows,
            workspaceLinkedRows: new[] { rows[1], rows[2] });

        Assert.Same(rows[1], selected);
    }

    [Fact]
    public void ResolveProjectedSelectedRow_KeepsSelectedWhenStillVisible()
    {
        var rows = BuildRows();
        var selected = NotchExportSelectionSelectedRowService.ResolveProjectedSelectedRow(
            selectedBefore: rows[2],
            visibleRows: rows,
            workspaceLinkedRows: Array.Empty<NotchExportRowItemViewModel>());

        Assert.Same(rows[2], selected);
    }

    [Fact]
    public void ResolveProjectedSelectedRow_FallsBackToFirstVisible()
    {
        var rows = BuildRows();
        var visible = new[] { rows[1], rows[2] };
        var selected = NotchExportSelectionSelectedRowService.ResolveProjectedSelectedRow(
            selectedBefore: rows[0],
            visibleRows: visible,
            workspaceLinkedRows: Array.Empty<NotchExportRowItemViewModel>());

        Assert.Same(rows[1], selected);
    }

    [Fact]
    public void ShouldAutoSelectRowFromSelectionToggle_OnlyWhenNoCurrentSelectionAndVisible()
    {
        var rows = BuildRows();
        var shouldAutoSelect = NotchExportSelectionSelectedRowService.ShouldAutoSelectRowFromSelectionToggle(
            currentSelectedRow: null,
            changedRow: rows[0],
            visibleRows: rows);

        Assert.True(shouldAutoSelect);

        var noAutoSelectWithCurrent = NotchExportSelectionSelectedRowService.ShouldAutoSelectRowFromSelectionToggle(
            currentSelectedRow: rows[1],
            changedRow: rows[0],
            visibleRows: rows);
        Assert.False(noAutoSelectWithCurrent);

        var noAutoSelectWhenHidden = NotchExportSelectionSelectedRowService.ShouldAutoSelectRowFromSelectionToggle(
            currentSelectedRow: null,
            changedRow: rows[0],
            visibleRows: new[] { rows[1], rows[2] });
        Assert.False(noAutoSelectWhenHidden);
    }

    private static List<NotchExportRowItemViewModel> BuildRows() =>
        NotchExportSelectionTestData.BuildLinkedRows();
}
