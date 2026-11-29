// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SettingsDraftMergeContractTests
{
    [Fact]
    public void Save_RevertedFieldPreservesLaterLiveEdit()
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        owner.TargetCoverageCapPercent = 128m;
        var draft = owner.CreateSettingsWindowViewModel();
        draft.TargetCoverageCapPercent = 50m;
        draft.TargetCoverageCapPercent = 128m;
        owner.TargetCoverageCapPercent = 77m;

        draft.SaveCommand.Execute(null);

        Assert.Equal(77m, owner.CreateSettingsWindowViewModel().TargetCoverageCapPercent);
    }

    [AvaloniaFact]
    public async Task Save_PerIcLeavesMergeByIcAndAxisAsync()
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        owner.CascadeNum = 2m;
        owner.CascadeIcSettings[0].XChannels = 2m;
        owner.CascadeIcSettings[0].YChannels = 3m;
        owner.CascadeIcSettings[1].XChannels = 4m;
        owner.CascadeIcSettings[1].YChannels = 5m;
        await owner.WaitForGridRebuildIdleAsync();
        var draft = owner.CreateSettingsWindowViewModel();
        draft.CascadeIcSettings[0].XChannels = 7m;
        owner.CascadeIcSettings[0].YChannels = 11m;
        owner.CascadeIcSettings[1].XChannels = 13m;
        await owner.WaitForGridRebuildIdleAsync();

        draft.SaveCommand.Execute(null);
        await owner.WaitForGridRebuildIdleAsync();
        var reopened = owner.CreateSettingsWindowViewModel();

        Assert.Equal((7m, 11m), (reopened.CascadeIcSettings[0].XChannels, reopened.CascadeIcSettings[0].YChannels));
        Assert.Equal((13m, 5m), (reopened.CascadeIcSettings[1].XChannels, reopened.CascadeIcSettings[1].YChannels));
        Assert.Equal((20m, 11m), (reopened.XChannels, reopened.YChannels));
    }

    [Fact]
    public void Save_NormalizedPixelRevertPreservesLiveCountAndDirtyAxisWins()
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        owner.ActiveAreaPixelsX = 1200m;
        owner.ActiveAreaPixelsY = 600m;
        var draft = owner.CreateSettingsWindowViewModel();
        draft.ActiveAreaPixels.PixelsX = 1800m;
        draft.ActiveAreaPixels.PixelsX = 1200.4m;
        draft.ActiveAreaPixels.PixelsY = 900m;
        Assert.False(draft.IsEdited(nameof(FreeformHelperViewModel.ActiveAreaPixelsX)));
        owner.ActiveAreaPixelsX = 2400m;
        owner.ActiveAreaPixelsY = 300m;

        draft.SaveCommand.Execute(null);

        Assert.Equal((2400m, 900m), (owner.ActiveAreaPixelsX, owner.ActiveAreaPixelsY));
    }

    [Fact]
    public void Save_OptionWithOpeningCanonicalValuePreservesLiveSelection()
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        var draft = owner.CreateSettingsWindowViewModel();
        var opening = draft.SelectedScanOrderOption;
        var live = draft.ScanOrderOptions.First(option => option.Value != opening.Value);
        draft.SelectedScanOrderOption = live;
        draft.SelectedScanOrderOption = new(opening.Value, "Temporary display");
        owner.SelectedScanOrderOption = live;

        draft.SaveCommand.Execute(null);

        Assert.Equal(live, owner.SelectedScanOrderOption);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Save_PerIcConflictAndRevertPreserveIndependentLeavesAsync(bool shrinkDraft)
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        owner.CascadeNum = 2m;
        owner.CascadeIcSettings[0].XChannels = 2m;
        owner.CascadeIcSettings[0].YChannels = 3m;
        owner.CascadeIcSettings[1].XChannels = 4m;
        owner.CascadeIcSettings[1].YChannels = 5m;
        await owner.WaitForGridRebuildIdleAsync();
        var draft = owner.CreateSettingsWindowViewModel();
        draft.CascadeIcSettings[0].XChannels = 7m;
        draft.CascadeIcSettings[0].YChannels = 8m;
        draft.CascadeIcSettings[0].YChannels = 3m;
        if (shrinkDraft) draft.CascadeNum = 1m;
        owner.CascadeIcSettings[0].XChannels = 9m;
        owner.CascadeIcSettings[0].YChannels = 11m;
        if (!shrinkDraft) owner.CascadeNum = 3m;
        await owner.WaitForGridRebuildIdleAsync();

        draft.SaveCommand.Execute(null);
        await owner.WaitForGridRebuildIdleAsync();
        var reopened = owner.CreateSettingsWindowViewModel();

        Assert.Equal((7m, 11m), (reopened.CascadeIcSettings[0].XChannels, reopened.CascadeIcSettings[0].YChannels));
        Assert.Equal(shrinkDraft ? 1m : 3m, reopened.CascadeNum);
        Assert.Equal(shrinkDraft ? 7m : 15m, reopened.XChannels);
        Assert.Equal(11m, reopened.YChannels);
    }

}
