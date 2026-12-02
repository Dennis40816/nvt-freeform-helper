// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Notch;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.Tests.TestInfrastructure;

internal static class NotchExportSelectionTestData
{
    private static readonly int[] _legacyRowPayload = [20, 1, 2];

    public static NotchExportSelectionFilterState CreateFilter(string query = "")
    {
        return new NotchExportSelectionFilterState(
            SelectedVersion: null,
            NotchExportRowDisplayMode.AllRows,
            "All",
            NotchExportSortMode.RowId,
            query,
            ShowSelectedOnly: false,
            new Dictionary<NotchExportColumnFilterField, HashSet<string>>());
    }

    public static NotchTableRow CreateNoOpRow()
    {
        return new NotchTableRow(0, 8, 100, 200,
            new NotchV22Node(8, 100, 65535, 0, 65535, 0, 0), "noop");
    }

    public static NotchTableRow CreateLinkedRow(
        int combinePercent = 95, int ratioPercent = 5, int? cadPadId = 201, string comment = "linked-a")
    {
        return new NotchTableRow(0, 9, 101, cadPadId,
            new NotchV22Node(9, combinePercent, 10, ratioPercent, 65535, 0, 0), comment);
    }

    public static NotchTableRow CreateLegacyRow(int regularPadIndex = 120)
    {
        return new NotchTableRow(NotchAlgorithmVersion.V21, 1, 20, regularPadIndex, 400, _legacyRowPayload, "legacy");
    }

    public static NotchTable BuildColumnFilterProjectionTable()
    {
        return new NotchTable(new[]
        {
            CreateNoOpRow(),
            CreateLinkedRow(),
            new NotchTableRow(0, 10, 102, 202,
                new NotchV22Node(10, 90, 11, 10, 65535, 0, 0), "linked-b"),
        });
    }

    public static List<NotchExportRowItemViewModel> BuildLinkedRows(bool includeLegacy = false)
    {
        var rows = new List<NotchTableRow>
        {
            CreateNoOpRow(),
            CreateLinkedRow(),
            new NotchTableRow(1, 18, 110, 300,
                new NotchV22Node(18, 90, 19, 10, 65535, 0, 0), "linked-b"),
        };
        if (includeLegacy)
        {
            rows.Add(CreateLegacyRow());
        }

        return CreateRowItems(new NotchTable(rows));
    }

    public static List<NotchExportRowItemViewModel> CreateRowItems(NotchTable table)
    {
        return table.Rows.Select((row, index) => new NotchExportRowItemViewModel(index, row)).ToList();
    }

    public static NotchExportRowItemViewModel[] CreateProjectionRows(
        NotchTableRow legacyRow, string centerComment, string orphanComment, NotchTableRow? additionalRow = null)
    {
        var rows = new List<NotchTableRow>
        {
            new(1, 30, 100, 210, new NotchV22Node(30, 80, 31, 10, 32, 10, 0), "edge transfer"),
            new(0, 20, 101, 211, new NotchV22Node(20, 95, 21, 5, 65535, 0, 0), centerComment),
            new(1, 31, 102, null, new NotchV22Node(31, 90, 32, 10, 65535, 0, 0), orphanComment),
            legacyRow,
            new(0, 22, 104, 213, new NotchV22Node(22, 100, 65535, 0, 65535, 0, 0), "keep anchor"),
        };
        if (additionalRow is not null)
        {
            rows.Add(additionalRow);
        }

        return rows.Select(static (row, index) => new NotchExportRowItemViewModel(index, row)).ToArray();
    }
}
