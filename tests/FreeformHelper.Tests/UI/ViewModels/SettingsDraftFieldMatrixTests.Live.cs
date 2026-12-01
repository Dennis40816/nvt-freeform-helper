// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed partial class SettingsDraftFieldMatrixTests
{
    [AvaloniaTheory]
    [MemberData(nameof(Fields))]
    public async Task Save_PreservesEachUneditedLiveFieldAndItsWorkflowEffectsAsync(string name)
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        var draft = owner.CreateSettingsWindowViewModel();
        var liveEdit = owner.CreateSettingsWindowViewModel();
        var opening = ReadLive(owner, name);
        Edit(liveEdit, owner, name);
        AssignDirect(owner, liveEdit, name);
        await owner.WaitForGridRebuildIdleAsync();
        var live = ReadLive(owner, name);
        Assert.NotEqual(opening, live);
        Assert.False(draft.IsEdited(DirtyName(name)));
        var probe = new SelectionLayerCanvasProbe();
        owner.CanvasHost = probe;
        var cad = owner.CadPads.Take(1).Select(static pad => pad.Id).ToArray();
        var regular = owner.RegularPads.Take(1).Select(static pad => pad.Index).ToArray();
        Assert.NotEmpty(cad);
        probe.SetSelection(cad, regular);
        owner.ApplyCanvasSelection(cad, regular);
        var before = CaptureEffects(owner, probe);
        var builds = 0;
        owner.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(owner.RegularPads)) builds++; };
        owner.HasUnsavedChanges = false;
        // A separate dirty field makes this a merge, rather than only an empty Save.
        if (name == nameof(draft.GlobalFontSizePercent)) draft.ImportBlockPolylines = !draft.ImportBlockPolylines;
        else draft.GlobalFontSizePercent = draft.GlobalFontSizePercent == 123m ? 124m : 123m;

        draft.SaveCommand.Execute(null);
        await owner.WaitForGridRebuildIdleAsync();

        Assert.Equal(live, ReadLive(owner, name));
        Assert.Equal(before, CaptureEffects(owner, probe));
        Assert.Equal(0, builds);
        Assert.True(owner.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task Save_WithoutChangesPreservesSeededResultsSelectionAndCleanFlagAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        var probe = SelectSignalPads(owner);
        var draft = owner.CreateSettingsWindowViewModel();
        var before = CaptureEffects(owner, probe);
        var builds = 0;
        owner.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(owner.RegularPads)) builds++; };

        draft.SaveCommand.Execute(null);
        await owner.WaitForGridRebuildIdleAsync();

        Assert.Equal(before, CaptureEffects(owner, probe));
        Assert.False(owner.HasUnsavedChanges);
        Assert.False(owner.CanUndo);
        Assert.Equal(0, builds);
        Assert.NotEmpty(owner.SelectedCadPadIds);
        Assert.NotEmpty(owner.SelectedRegularPadIndices);
    }
}
