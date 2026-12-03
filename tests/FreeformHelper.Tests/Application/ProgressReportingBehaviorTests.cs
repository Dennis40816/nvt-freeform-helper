using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class ProgressReportingBehaviorTests
{
    private static readonly double[] _emptyMatchProgress = [0.0, 1.0];
    private static readonly double[] _matchProgress = [0.0, 0.17, 0.34, 0.51, 0.68, 0.85, 0.88, 0.91, 0.94, 0.97, 1.0, 1.0];
    private static readonly double[] _mappingProgress = [0.0, 0.49, 0.60, 0.60, 0.80, 0.95, 1.0];
    private static readonly double[] _emptyMappingProgress = [0.0, 0.60, 0.80, 0.95, 0.99, 1.0];
    private static readonly double[] _overlapProgress = [0.0, 0.15, 0.40, 1.0, 1.0];

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Match_ReportsBothPhasesWithoutChangingLinksOrBestMatches(int count)
    {
        var (cad, grid) = CreateAlignedPads(count);
        var progress = new List<double>();

        var result = PadMatcher.Match(cad, grid, progress.Add);
        var matches = grid.Pads.Select(static pad => (pad.MatchedCadPadId, pad.MatchScore)).ToArray();
        var withoutProgress = PadMatcher.Match(cad, grid);

        Assert.Equal(count == 0 ? _emptyMatchProgress : _matchProgress, progress.Select(value => Math.Round(value, 6)));
        Assert.Equal(count, result.Links.Count);
        Assert.Equal(withoutProgress.Links, result.Links);
        Assert.Equal(withoutProgress.Telemetry, result.Telemetry);
        Assert.Equal(matches, grid.Pads.Select(static pad => (pad.MatchedCadPadId, pad.MatchScore)));
        Assert.All(grid.Pads, pad => Assert.Equal(100 + pad.Index, pad.MatchedCadPadId));
    }

    [Fact]
    public void Match_ReportsAtIntervalAndFinalItemInEachPhase()
    {
        var (cad, grid) = CreateAlignedPads(203);
        var progress = new List<double>();

        PadMatcher.Match(cad, grid, progress.Add);

        Assert.Equal(206, progress.Count);
        Assert.Equal(0.0, progress[0]);
        Assert.Equal(0.008374, progress[1], 6);
        Assert.Equal(0.845813, progress[101], 6);
        Assert.Equal(0.85, progress[102], 6);
        Assert.Equal(0.851478, progress[103], 6);
        Assert.Equal(1.0, progress[^2]);
        Assert.Equal(1.0, progress[^1]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Mapping_ReportsStageBoundariesAndIntervalWithoutChangingResult(int count)
    {
        var (cad, grid) = CreateAlignedPads(count);
        var settings = new IndexMappingSettings { CandidatePaddingCells = 0 };
        var progress = new List<double>();

        var result = DxfRegularMappingAnalyzer.Analyze(cad, grid, settings, reportProgress: progress.Add);
        var withoutProgress = DxfRegularMappingAnalyzer.Analyze(cad, grid, settings);

        Assert.Equal(count == 0 ? _emptyMappingProgress : _mappingProgress, progress.Select(value => Math.Round(value, 6)));
        Assert.Equal(count, result.Report.MappedCount);
        Assert.Equal(withoutProgress.Pairs, result.Pairs);
        Assert.Equal(withoutProgress.Report.Summary, result.Report.Summary);
        Assert.Equal(withoutProgress.Report.HasIssues, result.Report.HasIssues);
        Assert.Equal(withoutProgress.Report.Issues, result.Report.Issues);
    }

    [Fact]
    public void Overlap_ReportsDuplicateAndOverlapStagesWithoutChangingIssues()
    {
        var cad = new CadPadSet(
        [
            new CadPad(1, "A", "First", TestGeometryFactory.CreateRect(0, 0, 2, 2)),
            new CadPad(2, "B", "Second", TestGeometryFactory.CreateRect(0, 0, 2, 2)),
            new CadPad(3, "C", "First", TestGeometryFactory.CreateRect(1, 1, 3, 3)),
        ]);
        var progress = new List<double>();

        var report = DxfOverlapAnalyzer.Analyze(cad, reportProgress: progress.Add);
        var withoutProgress = DxfOverlapAnalyzer.Analyze(cad);

        Assert.Equal(_overlapProgress, progress.Select(value => Math.Round(value, 6)));
        Assert.Equal(1, report.DuplicateCrossLayerPairs);
        Assert.Equal(2, report.OverlapPairs);
        Assert.Equal(withoutProgress.Summary, report.Summary);
        Assert.Equal(
            withoutProgress.SampleIssues.Select(issue => (issue.Kind, issue.PadAId, issue.PadBId, issue.LayerA, issue.LayerB)),
            report.SampleIssues.Select(issue => (issue.Kind, issue.PadAId, issue.PadBId, issue.LayerA, issue.LayerB)));
    }

    [Theory]
    [InlineData(-1.0, 0.0)]
    [InlineData(0.0, 0.0)]
    [InlineData(0.4, 0.4)]
    [InlineData(1.0, 1.0)]
    [InlineData(2.0, 1.0)]
    public void Report_PublishesClampedValueSynchronously(double value, double expected)
    {
        var progress = new List<double>();

        ProgressReporting.Report(progress.Add, value);

        Assert.Equal(expected, Assert.Single(progress));
    }

    [Theory]
    [InlineData(1L, 5L, 2, false)]
    [InlineData(2L, 5L, 2, true)]
    [InlineData(4L, 5L, 2, true)]
    [InlineData(5L, 5L, 2, true)]
    [InlineData(6L, 5L, 2, true)]
    [InlineData(2147483648L, 2147483649L, 1024, true)]
    [InlineData(2147483649L, 2147483649L, 1024, true)]
    public void ReportIfDue_PublishesOnlyAtIntervalOrCompletion(long processed, long total, int interval, bool expected)
    {
        var progress = new List<double>();

        ProgressReporting.ReportIfDue(progress.Add, 0.4, processed, total, interval);

        Assert.Equal(expected ? 1 : 0, progress.Count);
        Assert.All(progress, value => Assert.Equal(0.4, value));
    }

    [Fact]
    public void Reporting_AllowsMissingCallbackAndPropagatesCallbackFailure()
    {
        ProgressReporting.Report(null, 0.4);
        ProgressReporting.ReportIfDue(null, 0.4, 2, 3, 2);
        var failure = new InvalidOperationException("Progress callback failed.");

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
            ProgressReporting.ReportIfDue(_ => throw failure, 0.4, 2, 3, 2)));
    }

    private static (CadPadSet Cad, RegularGrid Grid) CreateAlignedPads(int count)
    {
        var grid = TestGeometryFactory.CreateRegularGrid(1, count, diffIndexSelector: static (_, col) => col);
        var cad = new CadPadSet(grid.Pads.Select(pad => new CadPad(100 + pad.Index, $"Pad{pad.Index}", "Test", pad.Polygon)).ToArray());
        return (cad, grid);
    }
}
