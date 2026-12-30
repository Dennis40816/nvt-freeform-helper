using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchExportSelectionWorkspaceLinkServiceTests
{
    private static readonly int[] _linkedWorkspaceCadIds = [200, 201];
    private static readonly int[] _missingWorkspaceCadIds = [9999];

    [Fact]
    public void Build_WithLinkedRows_PrefersFirstLinkedRow()
    {
        var rows = BuildRows();
        var selectedBefore = rows[2];

        var snapshot = NotchExportSelectionWorkspaceLinkService.Build(
            rows,
            workspaceCadIds: _linkedWorkspaceCadIds,
            workspaceRegularIndices: Array.Empty<int>(),
            selectedRow: selectedBefore,
            counts: new NotchExportProjectionCounts());

        Assert.Equal(2, snapshot.LinkedRows.Count);
        Assert.Same(rows[0], snapshot.LinkedRows[0]);
        Assert.Same(rows[1], snapshot.LinkedRows[1]);
        Assert.Same(rows[0], snapshot.PreferredSelectedRow);
    }

    [Fact]
    public void Build_WithoutLinkedRows_KeepsCurrentSelectedRow()
    {
        var rows = BuildRows();
        var selectedBefore = rows[2];

        var snapshot = NotchExportSelectionWorkspaceLinkService.Build(
            rows,
            workspaceCadIds: _missingWorkspaceCadIds,
            workspaceRegularIndices: Array.Empty<int>(),
            selectedRow: selectedBefore,
            counts: new NotchExportProjectionCounts());

        Assert.Empty(snapshot.LinkedRows);
        Assert.Same(selectedBefore, snapshot.PreferredSelectedRow);
    }

    private static List<NotchExportRowItemViewModel> BuildRows() =>
        NotchExportSelectionTestData.BuildLinkedRows();
}
