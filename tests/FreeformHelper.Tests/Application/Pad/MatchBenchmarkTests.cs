using System.Text.Json;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class MatchBenchmarkTests
{
    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    private const string RunEnv = "FREEFORMHELPER_RUN_MATCH_BENCHMARK";
    private const string IterationsEnv = "FREEFORMHELPER_MATCH_BENCHMARK_ITERATIONS";
    private const string WarmupEnv = "FREEFORMHELPER_MATCH_BENCHMARK_WARMUP";
    private const string OutputEnv = "FREEFORMHELPER_MATCH_BENCHMARK_OUT";

    [Fact]
    public async Task MatchBenchmark_WhenEnabled()
    {
        if (!string.Equals(TestEnvironment.Get(RunEnv), "1", StringComparison.Ordinal))
        {
            return;
        }

        var iterations = GetPositiveInt(IterationsEnv, 5);
        var warmupIterations = GetNonNegativeInt(WarmupEnv, 1);
        var outputPath = TestEnvironment.Get(OutputEnv);
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            outputPath = Path.Combine(TestPaths.RepoRoot, "build", "perf", "match-benchmark.json");
        }
        else if (!Path.IsPathRooted(outputPath))
        {
            outputPath = Path.Combine(TestPaths.RepoRoot, outputPath);
        }

        var projectPath = Path.Combine(TestPaths.RepoRoot, "example", "BOE36.35", "project_3635.json");
        using var fixture = ExampleProjectFixture.Create(projectPath);
        var samples = new List<MatchBenchmarkSample>(warmupIterations + iterations);
        for (var run = 0; run < warmupIterations + iterations; run++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            var vm = new FreeformHelperViewModel
            {
                PickLoadProjectPathAsync = () => Task.FromResult<string?>(fixture.ProjectPath),
            };
            await vm.LoadProjectCommand.ExecuteAsync(null);
            var previousResult = vm.WorkflowDataForTests.LatestPadMatch;

            var wall = TimeProvider.System.GetTimestamp();
            await vm.MatchCommand.ExecuteAsync(null);
            var wallMs = TimeProvider.System.GetElapsedTime(wall).TotalMilliseconds;

            var match = vm.WorkflowDataForTests.LatestPadMatch;
            Assert.False(ReferenceEquals(previousResult, match), "Match command produced no new result.");
            Assert.True(match.CadToRegular.Count > 0 && match.Links.Count > 0, "Match command produced an empty result.");
            samples.Add(new MatchBenchmarkSample(
                run + 1,
                run < warmupIterations,
                wallMs,
                match.Telemetry.CadPadCount,
                match.CadToRegular.Count,
                match.RegularToCad.Count,
                match.Links.Count));
        }

        var measured = samples.Where(static sample => !sample.Warmup).ToArray();
        var result = new MatchBenchmarkResult(
            iterations,
            warmupIterations,
            samples,
            new MatchBenchmarkSummary(BuildStat(measured.Select(static sample => sample.WallMs))));

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        var json = JsonSerializer.Serialize(result, _jsonOptions);
        await TestFiles.WriteBenchmarkOutputAsync(outputPath, json, TestContext.Current.CancellationToken);
    }

    private static MatchBenchmarkStat BuildStat(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(static value => value).ToArray();
        var middle = sorted.Length / 2;
        var median = sorted.Length % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2 : sorted[middle];
        return new MatchBenchmarkStat(
            sorted.Length,
            sorted[0],
            median,
            Math.Round(sorted.Average(), 2),
            sorted[^1]);
    }

    private static int GetPositiveInt(string name, int fallback)
    {
        var value = GetNonNegativeInt(name, fallback);
        return value <= 0 ? fallback : value;
    }

    private static int GetNonNegativeInt(string name, int fallback)
    {
        return int.TryParse(TestEnvironment.Get(name), out var parsed) && parsed >= 0
            ? parsed
            : fallback;
    }

    private sealed record MatchBenchmarkResult(
        int Iterations,
        int WarmupIterations,
        IReadOnlyList<MatchBenchmarkSample> Samples,
        MatchBenchmarkSummary Summary);

    private sealed record MatchBenchmarkSample(
        int Run,
        bool Warmup,
        double WallMs,
        int CadPadCount,
        int MatchedCadPadCount,
        int MatchedRegularPadCount,
        int MatchLinkCount);

    private sealed record MatchBenchmarkSummary(MatchBenchmarkStat WallMs);

    private sealed record MatchBenchmarkStat(int Count, double Min, double P50, double Avg, double Max);
}
