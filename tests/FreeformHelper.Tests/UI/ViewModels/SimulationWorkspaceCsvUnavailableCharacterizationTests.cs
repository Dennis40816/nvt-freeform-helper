using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Distinguishes an empty CSV source from an incompatible import.</summary>
public sealed class SimulationWorkspaceCsvUnavailableCharacterizationTests
{
    [Fact]
    public void SelectingTheCsvSourceBeforeAnyImport_BuildsASupportedManualScenario()
    {
        var viewModel = CreateViewModel();

        viewModel.SelectedInputSourceOption = viewModel.SourceOptions.First(
            static option => option.Value == SimulationInputSourceMode.Csv);

        var snapshot = AssertNoCompatibleFrames(viewModel);
        Assert.Equal(SimulationScenarioKind.Manual, snapshot.Scenario.Kind);
        Assert.True(snapshot.SimulationResult.IsSupported);
    }

    [Fact]
    public async Task ImportingOnlyIncompatibleCsv_LeavesSimulationAndExportWithoutAnAudit()
    {
        var incompatible = SimulationWorkspaceTestData.WriteIncompatibleFrameCsv();
        var viewModel = CreateViewModel();
        viewModel.PickOpenDiffCsvPathsAsync = () => Task.FromResult<IReadOnlyList<string>>([incompatible]);

        await viewModel.ImportCsvAsync();

        var snapshot = AssertNoCompatibleFrames(viewModel);
        var audit = viewModel.GetSimulationSafetyAuditSnapshot();
        var export = new NotchExportSelectionViewModel(snapshot.FilteredTable);
        export.AttachSimulationSafetyAudit(audit);

        Assert.False(audit.HasCells, export.SimulationSafetyExportBadgeText);
        Assert.False(export.IsSimulationSafetyClean);
        Assert.Equal("Simulation audit: not run", export.SimulationSafetyExportBadgeText);
        Assert.Equal(SimulationScenarioKind.Csv, snapshot.Scenario.Kind);
        Assert.False(snapshot.SimulationResult.IsSupported);
        Assert.Equal(0, snapshot.SimulationResult.ConsumedFrameCount);
        Assert.Equal("Simulation not run", viewModel.SimulationSafetyStatusText);
        Assert.Equal("No compatible frames", viewModel.FrameSummaryText);
        Assert.Equal(viewModel.FrameSummaryText, viewModel.SelectedFrameDisplayText);
    }

    private static SimulationScenarioSnapshot AssertNoCompatibleFrames(SimulationWorkspaceViewModel viewModel)
    {
        Assert.True(viewModel.IsCsvSource);
        Assert.False(viewModel.HasCsvData);
        Assert.Empty(viewModel.FrameOptions);
        return Assert.IsType<SimulationScenarioSnapshot>(viewModel.GetSimulationScenarioSnapshot());
    }

    private static SimulationWorkspaceViewModel CreateViewModel() =>
        SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateSampleSessionWithoutCopper());
}
