// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchValidationProjectionContractTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuildBucket_RawAndTypedPayloads_ClampFlowsButKeepSelfAndIcBoundaries(bool typed)
    {
        var node = new NotchV22Node(10, 400, 10, 150, 11, -140, 511);
        var source = typed
            ? new NotchTableRow(0, 10, 0, 100, node, "source")
            : new NotchTableRow(NotchAlgorithmVersion.V22, 0, 10, 0, 100,
                [10, 400, 10, 150, 11, -140, 511, 77], "source");
        var table = new NotchTable(
        [
            source,
            new NotchTableRow(1, 20, 1, 101, new NotchV22Node(20, 100, 10, 30, 99, 0, 0), "other IC"),
            new NotchTableRow(0, 30, 2, 102, new NotchV22Node(30, 100, 10, -25, 99, 0, 0), "incoming"),
        ]);
        var regular = TestGeometryFactory.CreateLinearRegularGrid([10]).Pads[0];

        var bucket = NotchValidationUseCase.BuildBucket(table, 99);
        var report = NotchValidationUseCase.BuildRegularReportFromBucket(0, regular, bucket);

        Assert.Equal((0, 0, 10), (report.RegularPadId, report.IcIndex, report.DiffIndex));
        Assert.Same(source, Assert.Single(report.DirectRows).Row);
        Assert.Equal([0, 2], bucket.IncomingRowsByIcDiff[(0, 10)].Select(row => row.SourceRegularPadId));
        Assert.Equal(1, Assert.Single(bucket.IncomingRowsByIcDiff[(1, 10)]).SourceRegularPadId);
        Assert.Equal((2, -25d), (Assert.Single(report.IncomingRows).SourceRegularPadId,
            report.IncomingRows[0].RatioPercent));
        Assert.Equal([10, 11], report.OutgoingRows.Select(row => row.TargetDiffIndex));
        Assert.Equal([100d, -100d], report.OutgoingRows.Select(row => row.RatioPercent));
        Assert.All(report.OutgoingRows, row =>
        {
            Assert.True(double.IsNaN(row.EffectiveArea));
            Assert.Same(source, row.SourceRow.Row);
            Assert.Equal((100, 10, 0, 1), (row.SourceCadPadId, row.SourceDiffIndex,
                row.TargetIcIndex, row.SourceRow.RowNumber));
        });
    }

    [Fact]
    public void BuildTrace_DuplicateTargetsAndTypedPrecedence_PreserveEveryDirectFieldAndRawPayload()
    {
        using var culture = TestCulture.UseEnUs();
        var source = new NotchTableRow(0, 10, 0, 100,
            new NotchV22Node(10, 400, 11, 150, 99, -140, 511), "  source note  ");
        source.Values[3] = 999;
        var grid = TestGeometryFactory.CreateLinearRegularGrid([10, 11, 11]);
        var bucket = NotchValidationUseCase.BuildBucket(new NotchTable([source]), 99);
        var report = NotchValidationUseCase.BuildRegularReportFromBucket(0, grid.Pads[0], bucket);

        var trace = NotchValidationTraceService.BuildTrace(report, grid.Pads.Reverse().ToArray(), 99);

        var direct = Assert.Single(trace.DirectRows);
        var expected = new NotchValidationTraceRow(
            KindText: "DIRECT", RowNumber: 1, Version: NotchAlgorithmVersion.V22, IcIndex: 0,
            SourceDiffIndex: 10, TargetDiffIndex: 10, SourceRegularPadId: 0, TargetRegularPadId: 0,
            CadPadId: 100, RatioPercent: null, EffectiveArea: null,
            SourceText: "IC1/diff10", TargetText: "IC1/diff10", NoteText: "REG 0, CAD 100",
            ValuesText: "10, 400, 11, 999, 99, -140, 511", CommentText: "source note",
            Values: [10, 400, 11, 999, 99, -140, 511],
            V22: new NotchValidationTraceV22Node("typed", 10, 400, 11, 150, 99, -140, 511,
                [new(1, 11, 150, false), new(2, 99, -140, true)]),
            IsDirect: true, IsIncoming: false, IsOutgoing: false);
        Assert.Equivalent(expected, direct, strict: true);
        var outgoing = Assert.Single(trace.OutgoingRows);
        Assert.Equivalent(expected with
        {
            KindText = "OUT",
            TargetDiffIndex = 11,
            TargetRegularPadId = 1,
            RatioPercent = 100,
            TargetText = "IC1/diff11",
            NoteText = "REG 0 -> diff 11",
            IsDirect = false,
            IsOutgoing = true,
        }, outgoing, strict: true);
        Assert.Empty(trace.IncomingRows);
        Assert.Equal([direct, outgoing], trace.AllRows);
        source.Values[0] = -1;
        Assert.Equal(10, direct.Values[0]);
        Assert.Equal(10, outgoing.Values[0]);
    }

    [Fact]
    public void BuildTrace_TableOrderAndLegacyPayload_KeepGroupOrderAndSortOnlyMergedRows()
    {
        using var culture = TestCulture.UseEnUs();
        var grid = TestGeometryFactory.CreateLinearRegularGrid([10, 20]);
        var table = new NotchTable(
        [
            new NotchTableRow(NotchAlgorithmVersion.V21, 1, 30, 0, null, [1, 2, 3], "  v21  "),
            new NotchTableRow(NotchAlgorithmVersion.V22, 0, 10, 0, 100,
                [10, 400, 20, -150, 99, 0, 511, 77], "  legacy  "),
            new NotchTableRow(0, 20, 1, 101, new NotchV22Node(20, 100, 10, 25, 99, 0, 0), "in"),
        ]);
        var report = NotchValidationUseCase.BuildRegularReportFromBucket(0, grid.Pads[0],
            NotchValidationUseCase.BuildBucket(table, 99));

        var trace = NotchValidationTraceService.BuildTrace(report, grid.Pads, 99);

        Assert.Equal([1, 2], trace.DirectRows.Select(row => row.RowNumber));
        Assert.Equal([2, 1, 3, 2], trace.AllRows.Select(row => row.RowNumber));
        Assert.Equal(["DIRECT", "DIRECT", "IN", "OUT"], trace.AllRows.Select(row => row.KindText));
        var v21 = trace.DirectRows[0];
        Assert.Equal((NotchAlgorithmVersion.V21, -1, "IC2/diff30", "REG 0, CAD 0", "1, 2, 3", "v21"),
            (v21.Version, v21.CadPadId, v21.SourceText, v21.NoteText, v21.ValuesText, v21.CommentText));
        Assert.Null(v21.V22);
        var legacy = trace.DirectRows[1];
        Assert.Equal("10, 400, 20, -150, 99, 0, 511, 77", legacy.ValuesText);
        Assert.Equivalent(new NotchValidationTraceV22Node("legacy-values", 10, 400, 20, -150, 99, 0, 511,
            [new(1, 20, -150, false), new(2, 99, 0, true)]), legacy.V22, strict: true);
        var incoming = Assert.Single(trace.IncomingRows);
        Assert.Equal(("IN", 1, 0, 101, 25d, "IC1/diff20", "IC1/diff10", "REG 1 -> diff 10"),
            (incoming.KindText, incoming.SourceRegularPadId, incoming.TargetRegularPadId, incoming.CadPadId,
                incoming.RatioPercent, incoming.SourceText, incoming.TargetText, incoming.NoteText));
        Assert.True(incoming.IsIncoming);
        Assert.False(incoming.IsDirect);
        Assert.False(incoming.IsOutgoing);
        Assert.Equal(-100d, Assert.Single(trace.OutgoingRows).RatioPercent);
    }
}
