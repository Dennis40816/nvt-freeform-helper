using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchValidationTraceServiceTests
{
    [Fact]
    public void BuildTrace_TypedAndLegacyRows_KeepEquivalentTraceSemantics()
    {
        const int nullDiff = 65535;
        _ = new NotchValidationTraceService();

        var typedReport = BuildReport(BuildTypedTable(), regularPadId: 100, icIndex: 0, diffIndex: 10, nullDiff);
        var legacyReport = BuildReport(BuildLegacyTable(), regularPadId: 100, icIndex: 0, diffIndex: 10, nullDiff);
        var regularPads = BuildRegularPads();

        var typedTrace = NotchValidationTraceService.BuildTrace(typedReport, regularPads, nullDiff);
        var legacyTrace = NotchValidationTraceService.BuildTrace(legacyReport, regularPads, nullDiff);

        Assert.Equal(BuildSignature(legacyTrace), BuildSignature(typedTrace));
        Assert.Equal("typed", typedTrace.DirectRows[0].V22?.Source);
        Assert.Equal("legacy-values", legacyTrace.DirectRows[0].V22?.Source);
    }

    private static NotchValidationReport BuildReport(
        NotchTable table,
        int regularPadId,
        int icIndex,
        int diffIndex,
        int nullDiff)
    {
        var bucket = NotchValidationUseCase.BuildBucket(table, nullDiff);
        var regularPad = TestGeometryFactory.CreateRegularPad(regularPadId: regularPadId, row: 0, col: 0, minX: 0, minY: 0, maxX: 10, maxY: 10, icIndex: icIndex, diffIndex: diffIndex);
        return NotchValidationUseCase.BuildRegularReportFromBucket(regularPadId, regularPad, bucket);
    }

    private static RegularPad[] BuildRegularPads()
    {
        return new[]
        {
            TestGeometryFactory.CreateRegularPad(regularPadId: 100, row: 0, col: 0, minX: 0, minY: 0, maxX: 10, maxY: 10, icIndex: 0, diffIndex: 10),
            TestGeometryFactory.CreateRegularPad(regularPadId: 101, row: 0, col: 1, minX: 10, minY: 0, maxX: 20, maxY: 10, icIndex: 0, diffIndex: 12),
            TestGeometryFactory.CreateRegularPad(regularPadId: 102, row: 0, col: 2, minX: 20, minY: 0, maxX: 30, maxY: 10, icIndex: 0, diffIndex: 13),
        };
    }

    private static NotchTable BuildTypedTable()
    {
        const int nullDiff = 65535;
        return new NotchTable(new NotchTableRow[]
        {
            new(
                icIndex: 0,
                diffIndex: 10,
                regularPadIndex: 100,
                cadPadId: 4200,
                v22Node: new NotchV22Node(
                    AnchorDiffIndex: 10,
                    CombinePercent: 120,
                    TargetDiffIndex1: 12,
                    TargetRatioPercent1: 40,
                    TargetDiffIndex2: 13,
                    TargetRatioPercent2: -20,
                    Flags: 0),
                comment: "typed-main"),
            new(
                icIndex: 0,
                diffIndex: 12,
                regularPadIndex: 101,
                cadPadId: 4201,
                v22Node: new NotchV22Node(
                    AnchorDiffIndex: 12,
                    CombinePercent: 100,
                    TargetDiffIndex1: 10,
                    TargetRatioPercent1: 15,
                    TargetDiffIndex2: nullDiff,
                    TargetRatioPercent2: 0,
                    Flags: 0),
                comment: "typed-incoming"),
        });
    }

    private static NotchTable BuildLegacyTable()
    {
        const int nullDiff = 65535;
        return new NotchTable(new[]
        {
            new NotchTableRow(
                NotchAlgorithmVersion.V22,
                icIndex: 0,
                diffIndex: 10,
                regularPadIndex: 100,
                cadPadId: 4200,
                values: new[] { 10, 120, 12, 40, 13, -20, 0, 777 },
                comment: "legacy-main"),
            new NotchTableRow(
                NotchAlgorithmVersion.V22,
                icIndex: 0,
                diffIndex: 12,
                regularPadIndex: 101,
                cadPadId: 4201,
                values: new[] { 12, 100, 10, 15, nullDiff, 0, 0, 776 },
                comment: "legacy-incoming"),
        });
    }

    private static string BuildSignature(NotchValidationTraceSnapshot trace)
    {
        return string.Join(
            Environment.NewLine,
            trace.AllRows.Select(row =>
            {
                var ratio = row.RatioPercent?.ToString("0.####", CultureInfo.InvariantCulture) ?? "-";
                var area = row.EffectiveArea?.ToString("0.####", CultureInfo.InvariantCulture) ?? "-";
                var v22 = row.V22 is null
                    ? "-"
                    : $"{row.V22.AnchorDiffIndex}:{row.V22.CombinePercent}:{row.V22.TargetDiffIndex1}:{row.V22.TargetRatioPercent1}:{row.V22.TargetDiffIndex2}:{row.V22.TargetRatioPercent2}:{row.V22.Flags}";
                return string.Join(
                    "|",
                    row.KindText,
                    row.RowNumber,
                    row.IcIndex,
                    row.SourceDiffIndex,
                    row.TargetDiffIndex,
                    row.SourceRegularPadId,
                    row.TargetRegularPadId,
                    row.CadPadId,
                    ratio,
                    area,
                    row.NoteText,
                    v22);
            }));
    }
}
