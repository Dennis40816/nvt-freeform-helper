// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SettingsVersionGuardTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void InteractiveSelectionRequiresOneVersion(bool v21, bool v22, bool accepted) =>
        Assert.Equal(accepted, NotchSettings.HasEnabledVersion(v21, v22));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DraftAndLiveRejectLastOffAndAllowEnablingTheOtherVersion(bool keepV21)
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        var draft = owner.CreateSettingsWindowViewModel();
        draft.EnableV21 = keepV21;
        draft.EnableV22 = !keepV21;
        Assert.Equal((!keepV21, keepV21), (draft.CanToggleV21, draft.CanToggleV22));
        draft.EnableV21 = false;
        draft.EnableV22 = false;
        Assert.Equal((keepV21, !keepV21), (draft.EnableV21, draft.EnableV22));
        draft.SaveCommand.Execute(null);
        owner.EnableV21 = false;
        owner.EnableV22 = false;
        Assert.Equal((keepV21, !keepV21), (owner.EnableV21, owner.EnableV22));
        Assert.Equal("Keep at least one export version enabled.", owner.StatusText);
        draft = owner.CreateSettingsWindowViewModel();
        draft.EnableV21 = true;
        draft.EnableV22 = true;
        Assert.True(draft.CanToggleV21);
        Assert.True(draft.CanToggleV22);
        draft.SaveCommand.Execute(null);
        Assert.True(owner.EnableV21);
        Assert.True(owner.EnableV22);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveSwapsSingleVersionsWithoutPublishingAnIntermediatePair(bool startV21)
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        owner.EnableV21 = startV21;
        owner.EnableV22 = !startV21;
        var draft = owner.CreateSettingsWindowViewModel();
        draft.EnableV21 = true;
        draft.EnableV22 = true;
        draft.EnableV21 = !startV21;
        draft.EnableV22 = startV21;
        var pairs = new List<(bool V21, bool V22)>();
        owner.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(owner.EnableV21) or nameof(owner.EnableV22))
                pairs.Add((owner.EnableV21, owner.EnableV22));
        };

        draft.SaveCommand.Execute(null);

        Assert.Equal((!startV21, startV21), (owner.EnableV21, owner.EnableV22));
        Assert.Equal(2, pairs.Count);
        Assert.All(pairs, pair => Assert.Equal((!startV21, startV21), pair));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConcurrentLastOffRejectsTheWholeSaveAndKeepsTheWindowOpen(bool draftDisablesV21)
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        var draft = owner.CreateSettingsWindowViewModel();
        var originalNull = owner.NullValue;
        var closed = false;
        draft.RequestClose += () => closed = true;
        draft.EnableV21 = !draftDisablesV21;
        draft.EnableV22 = draftDisablesV21;
        draft.NullValue = 42m;
        owner.EnableV21 = draftDisablesV21;
        owner.EnableV22 = !draftDisablesV21;

        draft.SaveCommand.Execute(null);

        Assert.False(closed);
        Assert.Equal(originalNull, owner.NullValue);
        Assert.Equal((draftDisablesV21, !draftDisablesV21), (owner.EnableV21, owner.EnableV22));
        Assert.Equal("Keep at least one export version enabled.", owner.StatusText);
        owner.UndoCommand.Execute(null);
        Assert.True(owner.EnableV21);
        Assert.True(owner.EnableV22);
        draft.SaveCommand.Execute(null);
        Assert.True(closed);
        Assert.Equal(42m, owner.NullValue);
    }
}
