// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationCompleteFlowCharacterizationTests
{
    [Theory]
    [InlineData(100d, -50d, 10d, -40d, "NetFlow -40 · source -50 · target +10")]
    [InlineData(0d, 0d, 0d, 0d, "NetFlow 0 · source 0 · target 0")]
    public void BalancedDiffKeepsCompleteFlowIncludingZeroDeltaSourceLeg(
        double baseline, double sourceDelta, double targetDelta, double netFlow, string expectedText)
    {
        using var culture = TestCulture.UseEnUs();
        var vm = CreateWorkspace();
        vm.GlobalValue = baseline;

        vm.SelectRegularPad(0);

        Assert.Equal(expectedText, vm.SelectedNetFlowText);
        Assert.Equal("2 source/target leg(s) touch this selected FW diff.", vm.SelectedFlowLegSummaryText);
        Assert.Collection(vm.SelectedFlowLegs,
            leg => Assert.Equal(new SimulationSelectedFlowLegViewModel(
                "Source retain", "FW Diff 10 keeps 50%", "Total 100% · CAD 101",
                sourceDelta.ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture), "Rows: #1"), leg),
            leg => Assert.Equal(new SimulationSelectedFlowLegViewModel(
                "Target receive", "From FW Diff 11 at 10%", "Anchor REG 1 · CAD -",
                targetDelta.ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture), "Rows: #2"), leg));
        var snapshot = Assert.IsType<FreeformHelper.UI.Services.SimulationScenarioSnapshot>(vm.GetSimulationScenarioSnapshot());
        Assert.Equal(netFlow, snapshot.SimulationResult.Cells[0].DeltaValue);
        Assert.Empty(snapshot.SafetyAudit.NetFlowResiduals);
        Assert.Equal(0, snapshot.SafetyAudit.TotalNetFlowResidualCount);
        Assert.Equal(0d, snapshot.SafetyAudit.GlobalFlowAudit.ActionNetFlowTotal);
        var flow = snapshot.SafetyAudit.FlowByDiff[new NotchDiffKey(0, 10)];
        Assert.Equal((sourceDelta, targetDelta, netFlow), (flow.SourceDelta, flow.TargetDelta, flow.NetFlow));
    }

    [Fact]
    public void SelectedFlowWhenActionTargetsItsOwnSourceKeepsSourceBeforeTarget()
    {
        using var culture = TestCulture.UseEnUs();
        var table = new NotchTable(
        [
            new NotchTableRow(NotchAlgorithmVersion.V21, 0, 10, 0, 313,
                [10, 100, 100, 10, 2, 64, 65535, 0, 0], "self subtract"),
        ]);
        var vm = SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateSession(
            TestGeometryFactory.CreateLinearRegularGrid([10]), table));
        vm.GlobalValue = 100d;

        vm.SelectRegularPad(0);

        Assert.Equal("100", vm.SelectedAfterText);
        Assert.Equal("NetFlow 0 · source +50 · target -50", vm.SelectedNetFlowText);
        Assert.True(vm.HasSelectedFlowLegs);
        Assert.Equal("2 source/target leg(s) touch this selected FW diff.", vm.SelectedFlowLegSummaryText);
        Assert.Collection(vm.SelectedFlowLegs,
            leg => Assert.Equal(new SimulationSelectedFlowLegViewModel(
                "Source retain", "FW Diff 10 keeps 150%", "Total 100% · CAD 313", "+50", "Rows: #1"), leg),
            leg => Assert.Equal(new SimulationSelectedFlowLegViewModel(
                "Target receive", "From FW Diff 10 at -50%", "Anchor REG 0 · CAD 313", "-50", "Rows: #1"), leg));
    }

    [Fact]
    public void OverlayNotificationReadsFlowFromTheNewlyAcceptedResult()
    {
        using var culture = TestCulture.UseEnUs();
        var vm = CreateWorkspace();
        vm.GlobalValue = 100;
        vm.SelectRegularPad(0);
        var observed = new List<string>();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(vm.SimulationOverlayItems))
            {
                observed.Add(vm.SelectedNetFlowText);
            }
        };

        vm.GlobalValue = 200;

        Assert.NotEmpty(observed);
        Assert.All(observed, text => Assert.Equal("NetFlow -80 · source -100 · target +20", text));
    }

    private static SimulationWorkspaceViewModel CreateWorkspace()
    {
        var table = new NotchTable(
        [
            new NotchTableRow(0, 10, 0, 101, new NotchV22Node(10, 100, 11, 50, 65535, 0, 0), "outgoing"),
            new NotchTableRow(0, 11, 1, null, new NotchV22Node(11, 100, 10, 10, 65535, 0, 0), "incoming"),
        ]);
        return SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateSession(
            TestGeometryFactory.CreateLinearRegularGrid([10, 11]), table));
    }
}
