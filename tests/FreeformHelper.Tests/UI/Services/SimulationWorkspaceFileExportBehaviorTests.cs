// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationWorkspaceFileExportBehaviorTests
{
    private static async Task<bool> WriteTextAsync(string path, string content)
    {
        await TextExportWriter.WriteAsync(path, content, includeBom: true, TestContext.Current.CancellationToken);
        return true;
    }

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task JsonCommandThroughTextWriterSavesCurrentCopperReplayRowsAndSummaryAsync()
    {
        using var culture = TestCulture.UseEnUs();
        var viewModel = CreateWorkspace();
        string path = TestFiles.NewTempFilePath("copper-path-replay-", ".json");
        viewModel.RequestSaveTextFileAsync = request => WriteTextAsync(path, request.Content);
        viewModel.ReplayCopperPath(new Point2(0.5d, 0.5d), new Point2(1.5d, 0.5d), stepCount: 2);
        var result = viewModel.ReplayCopperPath(new Point2(1.5d, 0.5d), new Point2(0.5d, 0.5d), stepCount: 3);
        var expected = CopperPillarPathReplayArtifactService.BuildSnapshot(result);
        Assert.NotEmpty(viewModel.CopperPathReplayRows);

        await viewModel.ExportCopperPathReplayJsonCommand.ExecuteAsync(null);

        Assert.True(File.Exists(path));
        var saved = JsonSerializer.Deserialize<CopperPillarPathReplayArtifactSnapshot>(TestFiles.ReadContent(path), _jsonOptions);
        Assert.NotNull(saved);
        Assert.Equal(expected.StepCount, saved.StepCount);
        Assert.Equal(expected.TotalEmsViolationCount, saved.TotalEmsViolationCount);
        Assert.Equal(expected.TotalNetFlowResidualCount, saved.TotalNetFlowResidualCount);
        Assert.Equal(expected.TotalTargetCoverageRiskCount, saved.TotalTargetCoverageRiskCount);
        Assert.Equal(expected.WorstStepIndex, saved.WorstStepIndex);
        Assert.Equal(viewModel.CopperPathReplayRows.Count, saved.Rows.Count);
        for (int index = 0; index < saved.Rows.Count; index++)
        {
            var row = viewModel.CopperPathReplayRows[index];
            // Compare the persisted fields; HasGlobalFlowResidual is explicitly excluded from the JSON contract.
            Assert.Equal(row with { HasGlobalFlowResidual = false }, saved.Rows[index]);
        }

        Assert.Contains("Exported JSON", viewModel.StatusText, StringComparison.Ordinal);
    }

    private static SimulationWorkspaceViewModel CreateWorkspace()
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([10, 11]);
        var viewModel = SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateCopperSession(
            grid, SimulationWorkspaceTestData.CreateSampleTable(), sourceRevision: 0));
        viewModel.CopperDiameter = 0.5d;
        viewModel.CopperPeakValue = 400d;
        viewModel.CopperBaselineValue = 0d;
        return viewModel;
    }
}
