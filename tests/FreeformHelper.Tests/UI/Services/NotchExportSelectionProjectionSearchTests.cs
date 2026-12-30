// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchExportSelectionProjectionSearchTests
{
    [Fact]
    public void FieldSearchParsesOnceAndBuildsTextOnlyForSurvivingMixedTerms()
    {
        NotchExportRowItemViewModel[] rows = Enumerable.Range(0, 30_000)
            .Select(static id => new NotchExportRowItemViewModel(id,
                NotchExportSelectionTestData.CreateLinkedRow(cadPadId: id, comment: "edge transfer"))).ToArray();

        NotchExportSelectionProjectionSnapshot field = Build(rows, "cad=123");
        NotchExportSelectionProjectionSnapshot mixed = Build(rows, "C=123 \"edge transfer\"");

        Assert.Same(rows[123], Assert.Single(field.VisibleRows));
        Assert.Equal(field.VisibleRows, mixed.VisibleRows);
        Assert.Equal(1, field.Counts.Parses);
        Assert.Equal(rows.Length, field.Counts.Candidates);
        Assert.Equal(0, field.Counts.SearchTexts);
        Assert.Equal(1, mixed.Counts.Parses);
        Assert.Equal(rows.Length, mixed.Counts.Candidates);
        Assert.Equal(1, mixed.Counts.SearchTexts);
    }

    [Fact]
    public void PreviewPublishesOnceAndReusesVersionCountsWhenOnlySearchChanges()
    {
        var table = new NotchTable(Enumerable.Range(0, 30_000).Select(static id =>
            new NotchTableRow(id / 10_000, id, id, id, new NotchV22Node(id, 95, id + 1, 5, 65535, 0, 0),
                id % 2 == 0 ? "edge transfer" : "center transfer")).ToArray());
        int callbacks = 0;
        var vm = new NotchExportSelectionViewModel(table, _ => callbacks++);
        vm.ApplyWorkspaceSelection([10_001, 1, 0], [20_001]);
        Assert.Equal([0, 1, 10_001, 20_001], vm.WorkspaceLinkedRows.Select(static row => row.RowIndex));
        Assert.Equal(30_000, vm.Rows.Count);
        Assert.Equal(0, vm.ProjectionCounts.Sorts);
        Assert.Equal(1, vm.RowPublications);
        Assert.Equal(1, vm.SummaryBuilds);
        Assert.Equal(3, vm.IcGroups.Count);
        Assert.All(vm.IcGroups, static group => Assert.Equal(1, group.CountUpdates));
        string distribution = vm.DistributionText;
        int publications = 0;
        var selectionChanges = new List<string>();
        vm.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(vm.Rows))
            {
                publications++;
            }
            else if (change.PropertyName == nameof(vm.SelectedCount))
            {
                selectionChanges.Add("parent");
            }
        };
        int assignments = vm.PreviewFlagWrites;

        vm.SearchKeyword = "center";

        Assert.Equal(1, publications);
        Assert.Equal(2, vm.RowPublications);
        Assert.Equal(0, vm.ProjectionCounts.Sorts);
        Assert.Equal(1, vm.SummaryBuilds);
        Assert.Equal(distribution, vm.DistributionText);
        Assert.Equal(15_000, vm.Rows.Count);
        Assert.Equal(15_000, vm.HiddenSelectedRowCount);
        Assert.Equal([1, 10_001, 20_001], vm.WorkspaceLinkedRows.Select(static row => row.RowIndex));
        Assert.Equal(3, vm.IcGroups.Count);
        Assert.All(vm.IcGroups, static group => Assert.Equal(1, group.CountUpdates));
        Assert.Same(vm.Rows[0], vm.SelectedRow);
        Assert.Equal(assignments + 2, vm.PreviewFlagWrites);
        Assert.Equal(0, callbacks);
        Assert.Equal(table.Rows, vm.BuildSelectedTable().Rows);

        NotchExportIcGroupViewModel group = vm.IcGroups[0];
        group.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(group.SelectedCount))
            {
                selectionChanges.Add("group");
                Assert.Equal(29_999, vm.SelectedCount);
                Assert.Equal("Selected 29999/30000 rows · shown 15000.", vm.SummaryText);
            }
        };

        vm.Rows[0].IsSelected = false;
        Assert.Equal(["parent", "group"], selectionChanges);
        Assert.Equal(15_000, vm.HiddenSelectedRowCount);
        vm.SearchKeyword = string.Empty;
        Assert.Equal(0, vm.HiddenSelectedRowCount);
    }

    [Fact]
    public void DiffSortKeepsLinkedRowsInRowIdOrder()
    {
        NotchExportSelectionFilterState filter = CreateFilter("transfer") with { SortMode = NotchExportSortMode.DiffAscending };
        NotchExportSelectionProjectionSnapshot snapshot = NotchExportSelectionProjectionBuilder.Build(
            CreateRows(), filter, [210, 211], []);

        Assert.Equal([1, 0], snapshot.VisibleRows.Where(static row => row.Row.CadPadId is 210 or 211)
            .Select(static row => row.RowIndex));
        Assert.Equal([0, 1], snapshot.WorkspaceLinkedRows.Select(static row => row.RowIndex));
        Assert.Equal(2, snapshot.Counts.Sorts);
    }

    [Fact]
    public void Build_EmptyQuotedSearchKeepsVersionModeAndSelectionScope()
    {
        using var culture = TestCulture.UseEnUs();
        var rows = CreateRows();
        rows[1].IsSelected = false;
        var filter = CreateFilter("\"\"") with
        {
            SelectedVersion = NotchAlgorithmVersion.V22,
            RowDisplayMode = NotchExportRowDisplayMode.TransferOnly,
            RowDisplayModeLabel = "Transfer only",
            ShowSelectedOnly = true,
        };

        var snapshot = NotchExportSelectionProjectionBuilder.Build(rows, filter, [210], [102]);

        Assert.Equal([0, 2], snapshot.VisibleRows.Select(static row => row.RowIndex));
        Assert.Equal(snapshot.VisibleRows, snapshot.WorkspaceLinkedRows);
        Assert.Equal(1, Assert.Single(snapshot.IcGroups).IcIndex);
        Assert.Equal(snapshot.VisibleRows, snapshot.IcGroups[0].Rows);
        Assert.Equal("Search: \"\"", snapshot.FilterViewState.SearchFilterChipText);
        Assert.True(snapshot.FilterViewState.HasSearchFilterChip);
        Assert.Equal(2, snapshot.VisibleRows.Count);
        Assert.False(rows[1].IsSelected);
    }

    [Fact]
    public void Build_FieldAliasesResolveDisplayedIdentitiesAndPayloadValues()
    {
        using var culture = TestCulture.UseEnUs();
        var rows = CreateRows();
        (string Query, int[] ExpectedRows)[] cases =
        [
            ("#=1", [0]),
            ("id=4", [3]),
            ("d=3", []),
            ("regular=10", []),
            ("r=101", [1]),
            ("st=\"linked mapping\"", [0, 1]),
            ("ver=2.1", [3]),
            ("version=2.2", [0, 1, 2, 4]),
            ("anchor=30", [0]),
            ("match=80%", [0]),
            ("combine=80%", [0]),
            ("combine=-", [3]),
            ("target1=31", [0]),
            ("target2=32", [0]),
            ("text=\"edge transfer\"", [0]),
            ("comment=\"edge transfer\"", [0]),
            ("target1=999", []),
            ("target2=999", []),
            ("combine=81%", []),
        ];

        foreach (var (query, expectedRows) in cases)
        {
            var snapshot = Build(rows, query);

            Assert.Equal(expectedRows, snapshot.VisibleRows.Select(static row => row.RowIndex));
        }
    }

    [Fact]
    public void Build_CadSearchSupportsNullAndDashAliasesAndNumericIdentities()
    {
        using var culture = TestCulture.UseEnUs();
        var rows = CreateRows();
        (string Query, int ExpectedRow)[] cases =
        [
            ("cad=NuLl", 2),
            ("c=-", 2),
            ("c=211", 1),
        ];

        foreach (var (query, expectedRow) in cases)
        {
            var snapshot = Build(rows, query);

            Assert.Same(rows[expectedRow], Assert.Single(snapshot.VisibleRows));
        }
    }

    [Fact]
    public void Build_NumericSearchUsesWholeNumbersAndRejectsNonNumericOperands()
    {
        using var culture = TestCulture.UseEnUs();
        var rows = CreateRows();
        (string Query, int[] ExpectedRows)[] cases =
        [
            ("diff=3", []),
            ("diff=030", [0]),
            ("diff=30x", []),
        ];

        foreach (var (query, expectedRows) in cases)
        {
            var snapshot = Build(rows, query);

            Assert.Equal(expectedRows, snapshot.VisibleRows.Select(static row => row.RowIndex));
        }
    }

    [Fact]
    public void Build_UnknownSearchFieldsMatchTheirValueAgainstTheRowTokens()
    {
        using var culture = TestCulture.UseEnUs();
        var rows = CreateRows();
        (string Query, int[] ExpectedRows)[] cases =
        [
            ("label=\"EDGE TRANSFER\"", [0]),
            ("label=210", [0]),
            ("label=missing", []),
        ];

        foreach (var (query, expectedRows) in cases)
        {
            var snapshot = Build(rows, query);

            Assert.Equal(expectedRows, snapshot.VisibleRows.Select(static row => row.RowIndex));
        }
    }

    [Fact]
    public void Build_IncompleteFieldTermsAreSearchedLiterally()
    {
        using var culture = TestCulture.UseEnUs();
        var rows = CreateRows();
        string[] queries = ["note=", "=raw", "\" =raw\"", "\"note= \""];

        foreach (var query in queries)
        {
            var snapshot = Build(rows, query);

            Assert.Same(rows[1], Assert.Single(snapshot.VisibleRows));
        }
    }

    [Fact]
    public void Build_StatusSearch_QuotedValueWithSpacedDash_MatchesTheNoCadRow()
    {
        using var culture = TestCulture.UseEnUs();
        var rows = CreateRows();

        var noCad = Build(rows, "status=\"No - CAD\"");

        Assert.Same(rows[2], Assert.Single(noCad.VisibleRows));
    }

    private static NotchExportSelectionFilterState CreateFilter(string query) =>
        NotchExportSelectionTestData.CreateFilter(query);

    private static NotchExportSelectionProjectionSnapshot Build(
        IReadOnlyList<NotchExportRowItemViewModel> rows,
        string query)
    {
        return NotchExportSelectionProjectionBuilder.Build(rows, CreateFilter(query), Array.Empty<int>(), Array.Empty<int>());
    }

    private static NotchExportRowItemViewModel[] CreateRows()
    {
        return NotchExportSelectionTestData.CreateProjectionRows(
            new NotchTableRow(NotchAlgorithmVersion.V21, 0, 20, 103, 212,
                [20, 128, 65535, 0, 0, 65535, 0, 0, 0], "R=99% legacy transfer"),
            centerComment: "center transfer note= =raw marker", orphanComment: "orphan transfer raw marker");
    }
}
