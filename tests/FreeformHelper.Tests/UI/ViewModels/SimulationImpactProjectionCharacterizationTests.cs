// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class SimulationImpactProjectionCharacterizationTests
{
    [Fact]
    public void ZeroSourceImpactIsOmittedWhileZeroTargetImpactIsRetained()
    {
        using var culture = TestCulture.UseEnUs();
        var vm = CreateWorkspace([10, 11],
            [new NotchTableRow(0, 10, 0, null, new NotchV22Node(10, 100, 11, 50, 65535, 0, 0), "zero transfer")]);
        vm.GlobalValue = 0;

        vm.SelectRegularPad(0);
        Assert.Empty(vm.SelectedImpactItems);
        Assert.Equal("-", vm.SelectedPercentChangeText);

        vm.SelectRegularPad(1);
        Assert.Equal(new NotchApplySimulationImpactItemViewModel(
            "Target receive", "From FW Diff Idx 10 at 50%", "CAD - · anchor REG 0", "0", "Rows: #1"),
            Assert.Single(vm.SelectedImpactItems));
    }

    [Fact]
    public void EqualMagnitudeImpactsKeepRoleAndActionOrderForEveryPadSharingTheDiff()
    {
        using var culture = TestCulture.UseEnUs();
        var vm = CreateWorkspace([10, 11, 12, 11, 11],
        [
            new NotchTableRow(0, 12, 2, null, new NotchV22Node(12, 100, 11, 30, 65535, 0, 0), "first incoming"),
            new NotchTableRow(0, 10, 0, 101, new NotchV22Node(10, 100, 11, 30, 65535, 0, 0), "second incoming"),
            new NotchTableRow(0, 11, 1, 102, new NotchV22Node(11, 100, 10, 10, 65535, 0, 0), "outgoing"),
        ]);
        vm.GlobalValue = 100;
        NotchApplySimulationImpactItemViewModel[] expected =
        [
            new("Anchor retain", "FW Diff Idx 11 keeps 90%", "Total 100% · CAD 102", "-30", "Rows: #3"),
            new("Target receive", "From FW Diff Idx 12 at 30%", "CAD - · anchor REG 2", "+30", "Rows: #1"),
            new("Target receive", "From FW Diff Idx 10 at 30%", "CAD 101 · anchor REG 0", "+30", "Rows: #2"),
        ];

        vm.SelectRegularPad(1);
        Assert.Equal(expected, vm.SelectedImpactItems);
        vm.SelectRegularPad(3);
        Assert.Equal(expected, vm.SelectedImpactItems);
        vm.SelectRegularPad(4);
        Assert.Equal(expected, vm.SelectedImpactItems);
    }

    [Fact]
    public void IncomingTransferFormatsPositivePercentWithThreeDecimalPlaces()
    {
        using var culture = TestCulture.UseEnUs();
        var vm = CreateWorkspace([10, 11],
            [new NotchTableRow(0, 10, 0, 101, new NotchV22Node(10, 100, 11, 1, 65535, 0, 0), "incoming")]);
        vm.GlobalValue = 100;
        vm.SelectRegularPad(1);
        vm.SelectedManualValue = 3;

        vm.ApplySelectedOverrideCommand.Execute(null);

        Assert.Equal("3", vm.SelectedBeforeText);
        Assert.Equal("4", vm.SelectedAfterText);
        Assert.Equal("+33.333%", vm.SelectedPercentChangeText);
    }

    private static SimulationWorkspaceViewModel CreateWorkspace(IReadOnlyList<int> diffs, NotchTableRow[] rows) =>
        SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateSession(
            TestGeometryFactory.CreateLinearRegularGrid(diffs), new NotchTable(rows)));
}
