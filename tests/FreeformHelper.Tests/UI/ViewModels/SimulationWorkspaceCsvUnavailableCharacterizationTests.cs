using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>
/// Pins what the simulation workspace builds when the CSV source is selected but no compatible
/// CSV frame exists (issue #64). The source stays CSV, but the scenario is the manual baseline,
/// and it is supported, so the audit shows a result that does not come from any CSV data. These
/// tests describe the current result, not the wanted one. A fix that reports an explicit
/// unavailable CSV result changes the expected values here and must say so in its pull request.
/// </summary>
public sealed class SimulationWorkspaceCsvUnavailableCharacterizationTests
{

    [Fact]
    public void SelectingTheCsvSourceBeforeAnyImport_BuildsASupportedManualScenario()
    {
        var viewModel = CreateViewModel();

        viewModel.SelectedInputSourceOption = viewModel.SourceOptions.First(
            static option => option.Value == SimulationInputSourceMode.Csv);

        AssertManualScenarioUnderCsvSource(viewModel);
    }

    [Fact]
    public async Task ImportingOnlyIncompatibleCsv_BuildsASupportedManualScenario()
    {
        var incompatible = SimulationWorkspaceTestData.WriteIncompatibleFrameCsv();
        var viewModel = CreateViewModel();
        viewModel.PickOpenDiffCsvPathsAsync = () => Task.FromResult<IReadOnlyList<string>>(new[] { incompatible });

        await viewModel.ImportCsvAsync();

        Assert.Empty(viewModel.FrameOptions);
        AssertManualScenarioUnderCsvSource(viewModel);
    }

    private static void AssertManualScenarioUnderCsvSource(SimulationWorkspaceViewModel viewModel)
    {
        Assert.True(viewModel.IsCsvSource);
        Assert.False(viewModel.HasCsvData);
        var snapshot = Assert.IsType<SimulationScenarioSnapshot>(viewModel.GetSimulationScenarioSnapshot());
        Assert.Equal(SimulationScenarioKind.Manual, snapshot.Scenario.Kind);
        Assert.True(snapshot is { SimulationResult.IsSupported: true });
    }

    private static SimulationWorkspaceViewModel CreateViewModel() =>
        SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateSampleSessionWithoutCopper());
}
