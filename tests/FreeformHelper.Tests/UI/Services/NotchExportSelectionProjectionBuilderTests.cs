using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchExportSelectionProjectionBuilderTests
{
    private static readonly int[] _workspaceCadIds = [200, 201, 202];
    private static readonly int[] _cadOutputFwDiffIndices = [8, 9];
    private static readonly string[] _expectedDiffFilterValues = ["10", "9"];
    private static readonly string[] _expectedStatusFilterValues = ["Linked"];

    [Fact]
    public void Build_ProjectsVisibleRowsGroupsAndWorkspaceLinks_FromSingleScope()
    {
        var rows = BuildProjectionRows();
        rows[2].IsSelected = false;
        var filterState = new NotchExportSelectionFilterState(
            NotchAlgorithmVersion.V22,
            NotchExportRowDisplayMode.AllRows,
            "All",
            NotchExportSortMode.DiffAscending,
            string.Empty,
            ShowSelectedOnly: true,
            new Dictionary<NotchExportColumnFilterField, HashSet<string>>
            {
                [NotchExportColumnFilterField.Status] = new HashSet<string>(StringComparer.Ordinal)
                {
                    "Linked",
                    "No-op",
                },
            });

        var snapshot = NotchExportSelectionProjectionBuilder.Build(
            rows,
            filterState,
            _workspaceCadIds,
            Array.Empty<int>());

        Assert.Equal(_cadOutputFwDiffIndices, snapshot.VisibleRows.Select(row => row.Row.DiffIndex).ToArray());
        Assert.Single(snapshot.IcGroups);
        Assert.Equal(_cadOutputFwDiffIndices, snapshot.IcGroups[0].Rows.Select(row => row.Row.DiffIndex).ToArray());
        Assert.Equal(_cadOutputFwDiffIndices, snapshot.WorkspaceLinkedRows.Select(row => row.Row.DiffIndex).ToArray());
        Assert.True(snapshot.FilterViewState.HasSelectionFilterChip);
        Assert.True(snapshot.FilterViewState.HasHeaderFilterChip);
        Assert.Equal(2, snapshot.VisibleRows.Count);
    }

    [Fact]
    public void BuildColumnFilterValues_ExcludeTargetFieldFilter_ButKeepSharedScope()
    {
        var rows = BuildProjectionRows();
        var filterState = new NotchExportSelectionFilterState(
            NotchAlgorithmVersion.V22,
            NotchExportRowDisplayMode.AllRows,
            "All",
            NotchExportSortMode.RowId,
            string.Empty,
            ShowSelectedOnly: false,
            new Dictionary<NotchExportColumnFilterField, HashSet<string>>
            {
                [NotchExportColumnFilterField.Status] = new HashSet<string>(StringComparer.Ordinal)
                {
                    "Linked",
                },
                [NotchExportColumnFilterField.Diff] = new HashSet<string>(StringComparer.Ordinal)
                {
                    "9",
                },
            });

        var diffValues = NotchExportSelectionProjectionBuilder.BuildColumnFilterValues(
            rows,
            filterState,
            NotchExportColumnFilterField.Diff);
        var statusValues = NotchExportSelectionProjectionBuilder.BuildColumnFilterValues(
            rows,
            filterState,
            NotchExportColumnFilterField.Status);

        Assert.Equal(_expectedDiffFilterValues, diffValues);
        Assert.Equal(_expectedStatusFilterValues, statusValues);
    }

    private static List<NotchExportRowItemViewModel> BuildProjectionRows()
    {
        var rows = NotchExportSelectionTestData.BuildColumnFilterProjectionTable().Rows
            .Append(NotchExportSelectionTestData.CreateLegacyRow(regularPadIndex: 300)).ToArray();
        return NotchExportSelectionTestData.CreateRowItems(new NotchTable(rows));
    }
}
