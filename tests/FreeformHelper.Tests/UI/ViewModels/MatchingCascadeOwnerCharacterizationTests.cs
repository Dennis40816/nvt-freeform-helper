// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.TestInfrastructure.FreeformHelperViewModelPrivateAccess;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class MatchingCascadeOwnerCharacterizationTests
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChannelEditRecordsUndoBeforeMutationAndWritesProjectBeforePublishingTotals(bool xAxis)
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        var row = Assert.Single(owner.CascadeIcSettings);
        var original = xAxis ? row.XChannels : row.YChannels;
        var next = original + 1m;
        Assert.False(owner.CanUndo);
        var trace = ObserveEdit(owner, row, xAxis);

        SetChannel(row, xAxis, next);

        Assert.Equal(
        [
            new("undo", original, original, (int)original, true),
            new("channel-changing", original, original, (int)original, true),
            new("row-changing", original, original, (int)original, true),
            new("global-changing", next, original, (int)next, true),
            new("global-changed", next, next, (int)next, true),
            new("row-changed", next, next, (int)next, true),
        ], trace);
        Assert.Same(row, Assert.Single(owner.CascadeIcSettings));
        trace.Clear();

        SetChannel(row, xAxis, next);

        Assert.Empty(trace);
        owner.Undo();
        Assert.Equal(original, xAxis ? row.XChannels : row.YChannels);
        Assert.Equal(original, xAxis ? owner.XChannels : owner.YChannels);
        Assert.Same(row, Assert.Single(owner.CascadeIcSettings));
        Assert.False(owner.CanUndo);
        Assert.Equal(xAxis ? "Undo: IC 1 XChannels" : "Undo: IC 1 YChannels", owner.StatusText);
    }

    [AvaloniaFact]
    public void CountChangePublishesReplacementBeforeWritingProjectAndPublishingXThenY()
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        SeedTwoIcRows(owner);
        var originalRows = owner.CascadeIcSettings;
        var trace = ObserveLayout(owner);

        owner.CascadeNum = 1m;

        Assert.Equal(
        [
            new("changed:CanUndo", 2, 5m, 5m, "2,3", "3,5"),
            new("changing:CascadeNum", 2, 5m, 5m, "2,3", "3,5"),
            new("changed:CascadeNum", 2, 5m, 5m, "2,3", "3,5"),
            new("changing:CascadeIcSettings", 2, 5m, 5m, "2,3", "3,5"),
            new("changed:CascadeIcSettings", 1, 5m, 5m, "2,3", "3,5"),
            new("changing:XChannels", 1, 5m, 5m, "2", "3"),
            new("changed:XChannels", 1, 2m, 5m, "2", "3"),
            new("changing:YChannels", 1, 2m, 5m, "2", "3"),
            new("changed:YChannels", 1, 2m, 3m, "2", "3"),
        ], trace);
        Assert.NotSame(originalRows, owner.CascadeIcSettings);
        Assert.NotSame(originalRows[0], owner.CascadeIcSettings[0]);
        trace.Clear();

        owner.CascadeIcSettings = owner.CascadeIcSettings;

        Assert.Empty(trace);
    }

    [AvaloniaFact]
    public void RepeatedRebuildsDetachRetiredRowsAndKeepCurrentRowsSubscribed()
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        SeedTwoIcRows(owner);
        var originalRows = owner.CascadeIcSettings;
        owner.CascadeNum = 1m;
        var intermediateRows = owner.CascadeIcSettings;
        owner.CascadeNum = 2m;
        var currentRows = owner.CascadeIcSettings;
        var trace = ObserveLayout(owner);

        originalRows[0].XChannels = 19m;
        originalRows[1].YChannels = 23m;
        intermediateRows[0].XChannels = 29m;
        intermediateRows[0].YChannels = 31m;

        Assert.Empty(trace);
        Assert.Equal((4m, 3m), (owner.XChannels, owner.YChannels));
        Assert.Equal<int>([2, 2], ProjectFile(owner).Settings.Grid.PerIcXChannels);
        Assert.Equal<int>([3, 3], ProjectFile(owner).Settings.Grid.PerIcYChannels);

        currentRows[0].XChannels = 7m;

        Assert.Equal(9m, owner.XChannels);
        Assert.Same(currentRows, owner.CascadeIcSettings);
        Assert.Equal<int>([7, 2], ProjectFile(owner).Settings.Grid.PerIcXChannels);
        Assert.Single(trace, item => item.Event == "changed:CanUndo");
        owner.Undo();
        Assert.Equal(2m, currentRows[0].XChannels);
        Assert.Equal(4m, owner.XChannels);
        Assert.Equal("Undo: IC 1 XChannels", owner.StatusText);
    }

    [AvaloniaFact]
    public async Task ProjectRoundTripRestoresPerIcRowsAndTotalsWithoutUndo()
    {
        using var files = new ProjectLoadCharacterizationScope();
        var saved = await files.CreateSavedCadAsync("cascade.json");
        SeedTwoIcRows(saved);
        await saved.WaitForGridRebuildIdleAsync();
        Assert.True(await saved.SaveProjectAsync(), saved.StatusText);
        var loaded = files.CreateViewModel();
        var previousRows = loaded.CascadeIcSettings;

        var result = await loaded.LoadProjectFromPathAsync(files.PathFor("cascade.json"));

        Assert.True(result.IsLoaded, result.Message);
        Assert.NotSame(previousRows, loaded.CascadeIcSettings);
        Assert.Equal((2m, 5m, 5m), (loaded.CascadeNum, loaded.XChannels, loaded.YChannels));
        Assert.Equal([(1, 2m, 3m), (2, 3m, 5m)],
            loaded.CascadeIcSettings.Select(static row => (row.IcIndex, row.XChannels, row.YChannels)));
        Assert.False(loaded.CanUndo);
        Assert.False(loaded.HasUnsavedChanges);
        var trace = ObserveLayout(loaded);

        previousRows[0].XChannels = 37m;
        previousRows[0].YChannels = 41m;

        Assert.Empty(trace);
        Assert.False(loaded.CanUndo);
        Assert.False(loaded.HasUnsavedChanges);
        Assert.Equal<int>([2, 3], ProjectFile(loaded).Settings.Grid.PerIcXChannels);
        Assert.Equal<int>([3, 5], ProjectFile(loaded).Settings.Grid.PerIcYChannels);
    }

    private static void SeedTwoIcRows(FreeformHelperViewModel owner)
    {
        owner.CascadeNum = 2m;
        owner.CascadeIcSettings[0].XChannels = 2m;
        owner.CascadeIcSettings[0].YChannels = 3m;
        owner.CascadeIcSettings[1].XChannels = 3m;
        owner.CascadeIcSettings[1].YChannels = 5m;
    }

    private static void SetChannel(CascadeIcSetting row, bool xAxis, decimal value)
    {
        if (xAxis) row.XChannels = value;
        else row.YChannels = value;
    }

    private static List<EditObservation> ObserveEdit(FreeformHelperViewModel owner, CascadeIcSetting row, bool xAxis)
    {
        var trace = new List<EditObservation>();
        var name = xAxis ? nameof(row.XChannels) : nameof(row.YChannels);
        owner.PropertyChanged += (sender, args) =>
        {
            Assert.Same(owner, sender);
            if (args.PropertyName == nameof(owner.CanUndo)) Capture("undo");
            if (args.PropertyName == name) Capture("global-changed");
        };
        owner.PropertyChanging += (sender, args) =>
        {
            Assert.Same(owner, sender);
            if (args.PropertyName == name) Capture("global-changing");
        };
        row.ChannelChanging += (_, args) => { if (args.PropertyName == name) Capture("channel-changing"); };
        row.PropertyChanging += (_, args) => { if (args.PropertyName == name) Capture("row-changing"); };
        row.PropertyChanged += (_, args) => { if (args.PropertyName == name) Capture("row-changed"); };
        return trace;

        void Capture(string phase)
        {
            var grid = ProjectFile(owner).Settings.Grid;
            trace.Add(new(phase, xAxis ? row.XChannels : row.YChannels, xAxis ? owner.XChannels : owner.YChannels,
                Assert.Single(xAxis ? grid.PerIcXChannels : grid.PerIcYChannels), owner.CanUndo));
        }
    }

    private static List<LayoutObservation> ObserveLayout(FreeformHelperViewModel owner)
    {
        var trace = new List<LayoutObservation>();
        owner.PropertyChanging += (sender, args) => Capture(sender, "changing", args.PropertyName);
        owner.PropertyChanged += (sender, args) => Capture(sender, "changed", args.PropertyName);
        return trace;

        void Capture(object? sender, string phase, string? name)
        {
            Assert.Same(owner, sender);
            if (name is not (nameof(owner.CanUndo) or nameof(owner.CascadeNum) or nameof(owner.CascadeIcSettings) or
                nameof(owner.XChannels) or nameof(owner.YChannels))) return;
            var grid = ProjectFile(owner).Settings.Grid;
            trace.Add(new(phase + ":" + name, owner.CascadeIcSettings.Count, owner.XChannels, owner.YChannels,
                string.Join(",", grid.PerIcXChannels), string.Join(",", grid.PerIcYChannels)));
        }
    }

    private sealed record EditObservation(string Event, decimal Row, decimal Total, int Project, bool CanUndo);

    private sealed record LayoutObservation(string Event, int Rows, decimal X, decimal Y, string ProjectX, string ProjectY);
}
