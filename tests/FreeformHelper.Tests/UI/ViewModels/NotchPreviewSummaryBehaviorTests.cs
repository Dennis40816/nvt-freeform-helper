// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Settings;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchPreviewSummaryBehaviorTests
{
    [Theory]
    [InlineData(
        NotchCompensationModel.CurrentGain, "Expanded area", true,
        "Allocation area: Expanded area; expanded target coverage determines each share.",
        "Expanded area")]
    [InlineData(
        NotchCompensationModel.ConservativeNoGain, "Overlap area", true,
        "Allocation area: Overlap area; expansion provides support without increasing each share.",
        "Overlap area")]
    [InlineData(
        NotchCompensationModel.Disabled, "Off (baseline)", false,
        "Allocation area: Off (baseline).", "Off (baseline)")]
    public void CompensationModelSelection_DescribesAllocationAndEffectiveSwitches(
        NotchCompensationModel model, string display, bool enabled, string allocationSummary, string allocationShortText)
    {
        using var culture = TestCulture.UseEnUs();
        var vm = new FreeformHelperViewModel { NotchPreviewAutoPlayEnabled = false };

        vm.SelectedNotchCompensationModelOption = vm.NotchCompensationModelOptions.Single(option => option.Value == model);

        Assert.Equal(enabled, vm.EnableToRegular);
        Assert.Equal(enabled, vm.EnableToFull);
        Assert.Equal(allocationSummary, vm.NotchAllocationModelSummary);
        Assert.Equal(allocationShortText, vm.NotchAllocationModelShortText);
        var state = enabled ? "ON" : "OFF";
        Assert.Equal($"{display} · Area restore {state} · Expand to empty {state}", vm.NotchEffectiveModelSummary);
        Assert.Equal($"Area restore {state}", vm.NotchToRegularStateText);
        Assert.Equal($"Expand to empty {state}", vm.NotchToFullStateText);
        Assert.Equal(enabled ? "ON - restore area signal" : "OFF - baseline", vm.NotchToRegularShortText);
        Assert.Equal(enabled ? "ON - expand free area" : "OFF - no expansion", vm.NotchToFullShortText);
        Assert.Equal(
            enabled
                ? "Area restore: undo NF area flattening and restore area-proportional signal before redistribution."
                : "Area restore: disabled for baseline comparison.",
            vm.NotchToRegularSemanticSummary);
        Assert.Equal(
            enabled
                ? "Expand to empty: expands pads into reachable free area."
                : "Expand to empty: disabled for baseline comparison.",
            vm.NotchToFullSemanticSummary);
    }

    [Fact]
    public void ToFullSafetyDetails_TogglingCapsAndExpansion_ReportsCurrentSettings()
    {
        using var culture = TestCulture.UseEnUs();
        var vm = new FreeformHelperViewModel
        {
            NotchPreviewAutoPlayEnabled = false,
            BoundaryVirtualAreaCapPercent = 137.5m,
            TargetCoverageCapPercent = 122.5m,
            EnableBoundaryVirtualAreaCap = false,
            EnableTargetCoverageGuard = false,
            IsStep3ToFullDetailsExpanded = false,
        };

        Assert.Equal("Expand limit: OFF; Stage3 uses raw Expand to empty reachable area.", vm.NotchBoundaryVirtualAreaCapSummary);
        Assert.Equal("Expand limit OFF", vm.NotchBoundaryVirtualAreaCapShortText);
        Assert.Equal("Target cap OFF", vm.NotchTargetCoverageGuardShortText);
        Assert.Equal("Show Expand to empty details", vm.Step3ToFullDetailsToggleText);

        vm.EnableBoundaryVirtualAreaCap = true;
        vm.EnableTargetCoverageGuard = true;
        vm.IsStep3ToFullDetailsExpanded = true;

        Assert.Equal("Expand limit: virtual Expand to empty area <= inside overlap x 137.5%.", vm.NotchBoundaryVirtualAreaCapSummary);
        Assert.Equal("Expand limit 137.5%", vm.NotchBoundaryVirtualAreaCapShortText);
        Assert.Equal("Target cap 122.5%", vm.NotchTargetCoverageGuardShortText);
        Assert.Equal("Hide Expand to empty details", vm.Step3ToFullDetailsToggleText);
    }

    [Theory]
    [InlineData(false, false, "To Full rule engine: OFF (legacy gate path)")]
    [InlineData(false, true, "To Full rule engine: OFF (legacy gate path)")]
    [InlineData(true, true, "To Full rule engine: ON (trace ON)")]
    public void RuleEngineSummary_ReportsLegacyModeOrEnabledTrace(bool enabled, bool trace, string expected)
    {
        var vm = new FreeformHelperViewModel
        {
            NotchPreviewAutoPlayEnabled = false,
            EnableToFullRuleEngine = enabled,
            EnableToFullRuleTrace = trace,
        };

        Assert.Equal(expected, vm.NotchToFullRuleEngineSummary);
    }
}
