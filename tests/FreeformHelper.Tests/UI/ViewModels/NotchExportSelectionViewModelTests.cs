using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;

namespace FreeformHelper.Tests;

public sealed partial class NotchExportSelectionViewModelTests
{

    private static NotchTable BuildSampleTable()
    {
        var row0Values = new[] { 21, 1, 2 };
        var row1Values = new[] { 30, 3, 4 };
        var row2Values = new[] { 21, 5, 6 };
        var rows = new[]
        {
            new NotchTableRow(NotchAlgorithmVersion.V21, 0, 10, 100, 200, row0Values, "r0"),
            new NotchTableRow(NotchAlgorithmVersion.V22, 0, 11, 101, 201, row1Values, "r1"),
            new NotchTableRow(NotchAlgorithmVersion.V21, 1, 12, 102, 202, row2Values, "r2"),
        };
        return new NotchTable(rows);
    }

    private static NotchTable BuildTransferOnlyFilterTable()
    {
        return new NotchTable(new[]
        {
            NotchExportSelectionTestData.CreateNoOpRow(),
            NotchExportSelectionTestData.CreateLinkedRow(combinePercent: 100, ratioPercent: 25, comment: "transfer"),
        });
    }

    private static NotchTable BuildCadStatusFilterTable()
    {
        return new NotchTable(new[]
        {
            new NotchTableRow(
                icIndex: 0,
                diffIndex: 12,
                regularPadIndex: 200,
                cadPadId: 300,
                v22Node: new NotchV22Node(
                    AnchorDiffIndex: 12,
                    CombinePercent: 90,
                    TargetDiffIndex1: 13,
                    TargetRatioPercent1: 10,
                    TargetDiffIndex2: 65535,
                    TargetRatioPercent2: 0,
                    Flags: 0),
                comment: "linked"),
            new NotchTableRow(
                icIndex: 0,
                diffIndex: 13,
                regularPadIndex: 201,
                cadPadId: null,
                v22Node: new NotchV22Node(
                    AnchorDiffIndex: 13,
                    CombinePercent: 90,
                    TargetDiffIndex1: 14,
                    TargetRatioPercent1: 10,
                    TargetDiffIndex2: 65535,
                    TargetRatioPercent2: 0,
                    Flags: 0),
                comment: "no cad"),
        });
    }

    private static NotchTable BuildColumnFilterProjectionTable() =>
        NotchExportSelectionTestData.BuildColumnFilterProjectionTable();
}
