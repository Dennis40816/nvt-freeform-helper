// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchModelTextCharacterizationTests
{
    [Theory]
    [InlineData(NotchCompensationModel.CurrentGain,
        "Allocation area: Expanded area; expanded target coverage determines each share.", "Expanded area")]
    [InlineData(NotchCompensationModel.ConservativeNoGain,
        "Allocation area: Overlap area; expansion provides support without increasing each share.", "Overlap area")]
    [InlineData(NotchCompensationModel.Disabled, "Allocation area: Off (baseline).", "Off (baseline)")]
    public void AllocationExplanationsRetainCurrentTextOnBothPaths(
        NotchCompensationModel model, string summary, string shortText)
    {
        using var scope = new SettingsDraftTestScope();
        var live = scope.Owner;
        var draft = live.CreateSettingsWindowViewModel();

        live.SelectedNotchCompensationModelOption = live.NotchCompensationModelOptions.First(option => option.Value == model);
        draft.SelectedNotchCompensationModelOption = live.SelectedNotchCompensationModelOption;

        Assert.Equal(summary, live.NotchAllocationModelSummary);
        Assert.Equal(summary, draft.NotchAllocationModelSummary);
        Assert.Equal(shortText, live.NotchAllocationModelShortText);
        Assert.Equal(shortText, draft.NotchAllocationModelShortText);
    }

    [Theory]
    [InlineData(NotchCompensationModel.CurrentGain, false, false,
        "Expanded area · Area restore OFF · Expand to empty OFF")]
    [InlineData(NotchCompensationModel.CurrentGain, false, true,
        "Expanded area · Area restore OFF · Expand to empty ON")]
    [InlineData(NotchCompensationModel.CurrentGain, true, false,
        "Expanded area · Area restore ON · Expand to empty OFF")]
    [InlineData(NotchCompensationModel.CurrentGain, true, true,
        "Expanded area · Area restore ON · Expand to empty ON")]
    [InlineData(NotchCompensationModel.ConservativeNoGain, false, false,
        "Overlap area · Area restore OFF · Expand to empty OFF")]
    [InlineData(NotchCompensationModel.ConservativeNoGain, false, true,
        "Overlap area · Area restore OFF · Expand to empty ON")]
    [InlineData(NotchCompensationModel.ConservativeNoGain, true, false,
        "Overlap area · Area restore ON · Expand to empty OFF")]
    [InlineData(NotchCompensationModel.ConservativeNoGain, true, true,
        "Overlap area · Area restore ON · Expand to empty ON")]
    [InlineData(NotchCompensationModel.Disabled, false, false,
        "Off (baseline) · Area restore OFF · Expand to empty OFF")]
    [InlineData(NotchCompensationModel.Disabled, false, true,
        "Off (baseline) · Area restore OFF · Expand to empty ON")]
    [InlineData(NotchCompensationModel.Disabled, true, false,
        "Off (baseline) · Area restore ON · Expand to empty OFF")]
    [InlineData(NotchCompensationModel.Disabled, true, true,
        "Off (baseline) · Area restore ON · Expand to empty ON")]
    public void EffectiveModelExplainsEveryModelAndSwitchCombinationOnBothPaths(
        NotchCompensationModel model, bool toRegular, bool toFull, string expected)
    {
        using var scope = new SettingsDraftTestScope();
        var live = scope.Owner;
        var draft = live.CreateSettingsWindowViewModel();

        live.SelectedNotchCompensationModelOption = live.NotchCompensationModelOptions.First(option => option.Value == model);
        draft.SelectedNotchCompensationModelOption = live.SelectedNotchCompensationModelOption;
        live.EnableToRegular = draft.EnableToRegular = toRegular;
        live.EnableToFull = draft.EnableToFull = toFull;

        Assert.Equal(expected, live.NotchEffectiveModelSummary);
        Assert.Equal(expected, draft.NotchEffectiveModelSummary);
    }

    [Theory]
    [InlineData(false, "Area restore: disabled for baseline comparison.", "OFF - baseline")]
    [InlineData(true,
        "Area restore: undo NF area flattening and restore area-proportional signal before redistribution.",
        "ON - restore area signal")]
    public void ToRegularExplanationsRetainCurrentTextOnBothPaths(bool enabled, string summary, string shortText)
    {
        using var scope = new SettingsDraftTestScope();
        var live = scope.Owner;
        var draft = live.CreateSettingsWindowViewModel();

        live.EnableToRegular = draft.EnableToRegular = enabled;

        Assert.Equal(summary, live.NotchToRegularSemanticSummary);
        Assert.Equal(summary, draft.NotchToRegularSemanticSummary);
        Assert.Equal(shortText, live.NotchToRegularShortText);
        Assert.Equal(shortText, draft.NotchToRegularShortText);
    }

    [Theory]
    [InlineData(false, "Expand to empty: disabled for baseline comparison.", "OFF - no expansion")]
    [InlineData(true, "Expand to empty: expands pads into reachable free area.", "ON - expand free area")]
    public void ToFullExplanationsRetainCurrentTextOnBothPaths(bool enabled, string summary, string shortText)
    {
        using var scope = new SettingsDraftTestScope();
        var live = scope.Owner;
        var draft = live.CreateSettingsWindowViewModel();

        live.EnableToFull = draft.EnableToFull = enabled;

        Assert.Equal(summary, live.NotchToFullSemanticSummary);
        Assert.Equal(summary, draft.NotchToFullSemanticSummary);
        Assert.Equal(shortText, live.NotchToFullShortText);
        Assert.Equal(shortText, draft.NotchToFullShortText);
    }

    [Theory]
    [InlineData(false, false, "Expand to empty rules: OFF (older check)")]
    [InlineData(false, true, "Expand to empty rules: OFF (older check)")]
    [InlineData(true, false, "Expand to empty rules: ON (reasons OFF)")]
    [InlineData(true, true, "Expand to empty rules: ON (reasons ON)")]
    public void RuleEngineExplainsEverySwitchCombinationOnBothPaths(bool enabled, bool trace, string expected)
    {
        using var scope = new SettingsDraftTestScope();
        var live = scope.Owner;
        var draft = live.CreateSettingsWindowViewModel();

        live.EnableToFullRuleEngine = draft.EnableToFullRuleEngine = enabled;
        live.EnableToFullRuleTrace = draft.EnableToFullRuleTrace = trace;

        Assert.Equal(expected, live.NotchToFullRuleEngineSummary);
        Assert.Equal(expected, draft.ToFullRuleEngineSummary);
    }

    [Theory]
    [InlineData(false, 137.56, "Expand limit: OFF; Stage3 uses raw Expand to empty reachable area.", "Expand limit OFF")]
    [InlineData(true, 100, "Expand limit: virtual Expand to empty area <= inside overlap x 100%.", "Expand limit 100%")]
    [InlineData(true, 137.56, "Expand limit: virtual Expand to empty area <= inside overlap x 137.6%.", "Expand limit 137.6%")]
    public void BoundaryCapExplanationsRetainCurrentFormattingOnBothPaths(
        bool enabled, double percent, string summary, string shortText)
    {
        using var culture = TestCulture.UseEnUs();
        using var scope = new SettingsDraftTestScope();
        var live = scope.Owner;
        var draft = live.CreateSettingsWindowViewModel();

        live.EnableBoundaryVirtualAreaCap = draft.EnableBoundaryVirtualAreaCap = enabled;
        live.BoundaryVirtualAreaCapPercent = draft.BoundaryVirtualAreaCapPercent = (decimal)percent;

        Assert.Equal(summary, live.NotchBoundaryVirtualAreaCapSummary);
        Assert.Equal(summary, draft.NotchBoundaryVirtualAreaCapSummary);
        Assert.Equal(shortText, live.NotchBoundaryVirtualAreaCapShortText);
        Assert.Equal(shortText, draft.NotchBoundaryVirtualAreaCapShortText);
    }

    [Theory]
    [InlineData(false, 137.56, "Target cap OFF")]
    [InlineData(true, 100, "Target cap 100%")]
    [InlineData(true, 137.56, "Target cap 137.6%")]
    public void TargetCapShortTextRetainsCurrentFormattingOnBothPaths(bool enabled, double percent, string expected)
    {
        using var culture = TestCulture.UseEnUs();
        using var scope = new SettingsDraftTestScope();
        var live = scope.Owner;
        var draft = live.CreateSettingsWindowViewModel();

        live.EnableTargetCoverageGuard = draft.EnableTargetCoverageGuard = enabled;
        live.TargetCoverageCapPercent = draft.TargetCoverageCapPercent = (decimal)percent;

        Assert.Equal(expected, live.NotchTargetCoverageGuardShortText);
        Assert.Equal(expected, draft.NotchTargetCoverageGuardShortText);
    }

    [Fact]
    public void UnsavedDraftUsesOwnValuesAndSameInputsGiveSameText()
    {
        using var culture = TestCulture.UseEnUs();
        using var scope = new SettingsDraftTestScope();
        var live = scope.Owner;
        live.EnableToRegular = true;
        live.EnableToFull = true;
        live.EnableBoundaryVirtualAreaCap = true;
        live.BoundaryVirtualAreaCapPercent = 100m;
        live.EnableTargetCoverageGuard = true;
        live.TargetCoverageCapPercent = 100m;
        live.EnableToFullRuleEngine = true;
        live.EnableToFullRuleTrace = false;
        var draft = live.CreateSettingsWindowViewModel();

        draft.SelectedNotchCompensationModelOption = draft.NotchCompensationModelOptions.First(
            option => option.Value == NotchCompensationModel.ConservativeNoGain);
        draft.EnableToRegular = false;
        draft.EnableToFull = false;
        draft.BoundaryVirtualAreaCapPercent = 137.56m;
        draft.TargetCoverageCapPercent = 122.56m;
        draft.EnableToFullRuleTrace = true;

        Assert.Equal("Expanded area · Area restore ON · Expand to empty ON", live.NotchEffectiveModelSummary);
        Assert.Equal("Overlap area · Area restore OFF · Expand to empty OFF", draft.NotchEffectiveModelSummary);
        Assert.Equal("Expand limit 100%", live.NotchBoundaryVirtualAreaCapShortText);
        Assert.Equal("Expand limit 137.6%", draft.NotchBoundaryVirtualAreaCapShortText);
        Assert.Equal("Target cap 100%", live.NotchTargetCoverageGuardShortText);
        Assert.Equal("Target cap 122.6%", draft.NotchTargetCoverageGuardShortText);
        Assert.Equal("Expand to empty rules: ON (reasons OFF)", live.NotchToFullRuleEngineSummary);
        Assert.Equal("Expand to empty rules: ON (reasons ON)", draft.ToFullRuleEngineSummary);

        live.SelectedNotchCompensationModelOption = draft.SelectedNotchCompensationModelOption;
        live.EnableToRegular = draft.EnableToRegular;
        live.EnableToFull = draft.EnableToFull;
        live.BoundaryVirtualAreaCapPercent = draft.BoundaryVirtualAreaCapPercent;
        live.TargetCoverageCapPercent = draft.TargetCoverageCapPercent;
        live.EnableToFullRuleTrace = draft.EnableToFullRuleTrace;

        Assert.Equal(live.NotchEffectiveModelSummary, draft.NotchEffectiveModelSummary);
        Assert.Equal(live.NotchAllocationModelSummary, draft.NotchAllocationModelSummary);
        Assert.Equal(live.NotchAllocationModelShortText, draft.NotchAllocationModelShortText);
        Assert.Equal(live.NotchToRegularSemanticSummary, draft.NotchToRegularSemanticSummary);
        Assert.Equal(live.NotchToRegularShortText, draft.NotchToRegularShortText);
        Assert.Equal(live.NotchToFullSemanticSummary, draft.NotchToFullSemanticSummary);
        Assert.Equal(live.NotchToFullShortText, draft.NotchToFullShortText);
        Assert.Equal(live.NotchBoundaryVirtualAreaCapSummary, draft.NotchBoundaryVirtualAreaCapSummary);
        Assert.Equal(live.NotchBoundaryVirtualAreaCapShortText, draft.NotchBoundaryVirtualAreaCapShortText);
        Assert.Equal(live.NotchTargetCoverageGuardShortText, draft.NotchTargetCoverageGuardShortText);
        Assert.Equal(live.NotchToFullRuleEngineSummary, draft.ToFullRuleEngineSummary);
    }
}
