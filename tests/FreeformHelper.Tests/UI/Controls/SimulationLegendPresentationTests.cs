// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views.WorkspaceSections;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SimulationLegendPresentationTests
{
    [AvaloniaTheory]
    [InlineData("positive", "0", "40", "AUTO scale:")]
    [InlineData("negative", "-40", "0", "AUTO scale:")]
    [InlineData("signed", "-20", "+80", "AUTO scale:")]
    [InlineData("delta", "-40", "+40", "AUTO scale:")]
    [InlineData("th", "0", "TH 10", "TH mode:")]
    [InlineData("th-signed", "-10", "+10", "TH signed scale:")]
    [InlineData("th-zero", "0", "TH 0", "TH 0:")]
    [InlineData("empty", "0", "0", "AUTO scale:")]
    public async Task ScreenAndQueryUseTheCanvasEndpointsAndMeaningAsync(string scenario, string start, string end, string meaningPrefix)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var vm = CreateWorkspace(scenario);
        shell.Simulation.CurrentWorkspace = vm;
        var view = new SimulationWorkspaceViewOptionsView { DataContext = vm };
        var window = new Window { Width = 900, Height = 300, Content = view };
        try
        {
            window.Show();
            HeadlessUiPump.Drain(window);
            var response = await new RuntimeQueryUseCase(shell).ExecuteAsync(new RuntimeQueryRequest(
                RuntimeQueryProtocol.Version, "simulation", new Dictionary<string, string>()));
            Assert.True(response.Ok, response.Error?.Message);
            var query = JsonSerializer.SerializeToElement(response.Data).GetProperty("workspace").GetProperty("legend");
            Assert.Equal(start, vm.ColorLegendStartText);
            Assert.Equal(end, vm.ColorLegendEndText);
            Assert.StartsWith(meaningPrefix, vm.ColorLegendMeaningText, StringComparison.Ordinal);
            Assert.DoesNotContain("percentile", vm.ColorLegendMeaningText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("lower diff trends blue", vm.ColorLegendMeaningText, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(vm.ColorLegendStartText, query.GetProperty("start").GetString());
            Assert.Equal(vm.ShowLegendCenterLabel ? vm.ColorLegendCenterText : null, query.GetProperty("center").GetString());
            Assert.Equal(vm.ColorLegendEndText, query.GetProperty("end").GetString());
            Assert.Equal(vm.ColorLegendMeaningText, query.GetProperty("meaning").GetString());
            var host = view.GetVisualDescendants().OfType<StackPanel>()
                .Single(panel => (ToolTip.GetTip(panel) as TextBlock)?.Text == vm.ColorLegendMeaningText);
            Assert.True(host.IsEffectivelyVisible);
            Assert.Contains(host.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == start);
            Assert.Contains(host.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == end);
            var band = Assert.Single(host.GetVisualDescendants().OfType<SimulationColorLegend>());
            Assert.Equal(vm.ColorLegendRange, band.Range);
            Assert.Equal(!vm.IsSignedCanvasView, band.IsBeforeAfterView);
            Assert.Equal(vm.IsThresholdMode, band.IsThresholdMode);
            ToolTip.SetIsOpen(host, true);
            HeadlessUiPump.Drain(window);
            Assert.True(ToolTip.GetIsOpen(host));
        }
        finally
        {
            window.Close();
        }
    }

    private static SimulationWorkspaceViewModel CreateWorkspace(string scenario)
    {
        double[] values = scenario switch
        {
            "negative" => [-40, -10],
            "signed" or "delta" or "th-signed" => [-20, 0, 80],
            "empty" => [],
            _ => [10, 20, 40],
        };
        var indices = Enumerable.Range(10, values.Length).ToArray();
        var grid = TestGeometryFactory.CreateLinearRegularGrid(indices);
        var table = new NotchTable(indices.Select((diff, id) => new NotchTableRow(
            0, diff, id, 100 + id, new NotchV22Node(diff, 50, 65535, 0, 65535, 0, 0), "synthetic")).ToArray());
        var vm = SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateSession(grid, table));
        vm.SetCanvasViewMode(scenario == "delta" ? NotchApplySimulationCanvasViewMode.Delta : NotchApplySimulationCanvasViewMode.Before);
        vm.SelectedCanvasColorOption = vm.CanvasColorOptions.First(option => option.Value ==
            (scenario.StartsWith("th", StringComparison.Ordinal) ? NotchApplySimulationCanvasColorMode.Threshold : NotchApplySimulationCanvasColorMode.Auto));
        vm.ColorThresholdValue = scenario == "th-zero" ? 0 : 10;
        for (var id = 0; id < values.Length; id++)
        {
            vm.SelectRegularPad(id);
            vm.SelectedManualValue = values[id];
            vm.ApplySelectedOverrideCommand.Execute(null);
        }
        return vm;
    }
}
