// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchValidationStateCharacterizationTests
{
    [AvaloniaTheory]
    [InlineData("Items", "HasNotchValidationItems", "IsNotchValidationItemsEmpty")]
    [InlineData("DirectItems", "HasNotchValidationDirectItems", "IsNotchValidationDirectEmpty")]
    [InlineData("IncomingItems", "HasNotchValidationIncomingItems", "IsNotchValidationIncomingEmpty")]
    [InlineData("OutgoingItems", "HasNotchValidationOutgoingItems", "IsNotchValidationOutgoingEmpty")]
    public async Task CollectionReplacement_RootEventsSeeOldThenNewWithoutCountDirtyOrUndo(
        string group, string hasName, string emptyName)
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        await vm.WaitForGridRebuildIdleAsync();
        var (read, write, hasRows, isEmpty) = AccessGroup(vm, group);
        ObservableCollection<NotchValidationDisplayItem> original = [CreateItem()];
        write(original);
        vm.HasUnsavedChanges = false;
        while (FreeformHelperViewModelPrivateAccess.UndoService(vm).TryPop(out _))
        {
        }
        Assert.False(vm.CanUndo);
        var events = new List<string?>();
        var name = "NotchValidation" + group;
        ObservableCollection<NotchValidationDisplayItem> replacement = [];
        vm.PropertyChanging += (sender, args) =>
        {
            Assert.Same(vm, sender);
            Assert.Equal(name, args.PropertyName);
            Assert.Same(original, read());
            Assert.True(hasRows());
            Assert.False(isEmpty());
            events.Add("changing:" + args.PropertyName);
        };
        vm.PropertyChanged += (sender, args) =>
        {
            Assert.Same(vm, sender);
            Assert.Same(replacement, read());
            Assert.False(hasRows());
            Assert.True(isEmpty());
            events.Add(args.PropertyName);
        };

        write(replacement);

        string[] expected = group == "Items"
            ? ["changing:" + name, hasName, nameof(vm.ValidationTraceHint), emptyName, name]
            : ["changing:" + name, hasName, emptyName, name];
        Assert.Equal(expected, events);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
        events.Clear();
        write(replacement);
        Assert.Empty(events);
    }

    [AvaloniaFact]
    public async Task ScalarReplacement_RootEventsSeeOldThenNewAndSameValuesAreSilent()
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        await vm.WaitForGridRebuildIdleAsync();
        vm.NotchValidationRegularPadId = 9;
        vm.NotchValidationSummaryText = "Previous summary";
        vm.HasUnsavedChanges = false;
        while (FreeformHelperViewModelPrivateAccess.UndoService(vm).TryPop(out _))
        {
        }
        Assert.False(vm.CanUndo);
        var events = new List<string?>();
        vm.PropertyChanging += (sender, args) =>
        {
            Assert.Same(vm, sender);
            if (args.PropertyName == nameof(vm.NotchValidationRegularPadId))
                Assert.Equal(9, vm.NotchValidationRegularPadId);
            else Assert.Equal("Previous summary", vm.NotchValidationSummaryText);
            events.Add("changing:" + args.PropertyName);
        };
        vm.PropertyChanged += (sender, args) =>
        {
            Assert.Same(vm, sender);
            if (args.PropertyName == nameof(vm.NotchValidationRegularPadId))
                Assert.Equal(12.5m, vm.NotchValidationRegularPadId);
            else Assert.Equal("Replacement summary", vm.NotchValidationSummaryText);
            events.Add(args.PropertyName);
        };

        vm.NotchValidationRegularPadId = 12.5m;
        vm.NotchValidationSummaryText = "Replacement summary";

        Assert.Equal([
            "changing:NotchValidationRegularPadId", "NotchValidationRegularPadId",
            "changing:NotchValidationSummaryText", "NotchValidationSummaryText", "ValidationTraceHint",
        ], events);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
        events.Clear();
        vm.NotchValidationRegularPadId = 12.5m;
        vm.NotchValidationSummaryText = "Replacement summary";
        Assert.Empty(events);
    }

    [AvaloniaFact]
    public async Task ProjectReload_PreservesChildAndAllRootCommandInstancesWhileClearingDisplay()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        Assert.True(await vm.SaveProjectAsync());
        var child = vm.NotchWorkspace;
        var commands = RootCommands(vm);
        vm.NotchValidationSummaryText = "Previous result";
        vm.NotchValidationItems = [CreateItem()];
        Assert.NotEmpty(vm.NotchValidationItems);

        Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Same(child, vm.NotchWorkspace);
        foreach (var (before, after) in commands.Zip(RootCommands(vm))) Assert.Same(before, after);
        Assert.Empty(vm.NotchValidationItems);
        Assert.Equal("Validation: select REG, then run Analyze.", vm.NotchValidationSummaryText);
        Assert.False(vm.HasUnsavedChanges);
    }

    private static System.Windows.Input.ICommand[] RootCommands(FreeformHelperViewModel vm) =>
    [
        vm.ExportNotchCommand,
        vm.ShowNotchDetailCommand,
        vm.UseSelectedRegularForNotchValidationCommand,
        vm.AnalyzeNotchValidationCommand,
        vm.ClearNotchValidationCommand,
        vm.FocusNotchValidationItemCommand,
        vm.PreviousNotchPreviewStageCommand,
        vm.NextNotchPreviewStageCommand,
    ];

    private static (Func<ObservableCollection<NotchValidationDisplayItem>> Read,
        Action<ObservableCollection<NotchValidationDisplayItem>> Write, Func<bool> HasRows, Func<bool> IsEmpty)
        AccessGroup(FreeformHelperViewModel vm, string group) => group switch
        {
            "Items" => (() => vm.NotchValidationItems, value => vm.NotchValidationItems = value,
                () => vm.HasNotchValidationItems, () => vm.IsNotchValidationItemsEmpty),
            "DirectItems" => (() => vm.NotchValidationDirectItems, value => vm.NotchValidationDirectItems = value,
                () => vm.HasNotchValidationDirectItems, () => vm.IsNotchValidationDirectEmpty),
            "IncomingItems" => (() => vm.NotchValidationIncomingItems, value => vm.NotchValidationIncomingItems = value,
                () => vm.HasNotchValidationIncomingItems, () => vm.IsNotchValidationIncomingEmpty),
            "OutgoingItems" => (() => vm.NotchValidationOutgoingItems, value => vm.NotchValidationOutgoingItems = value,
                () => vm.HasNotchValidationOutgoingItems, () => vm.IsNotchValidationOutgoingEmpty),
            _ => throw new ArgumentOutOfRangeException(nameof(group)),
        };

    private static NotchValidationDisplayItem CreateItem() => new(
        KindText: "DIRECT",
        RowText: "#1",
        VersionText: "2.2",
        IcText: "IC 1",
        SourceText: "REG 1",
        TargetText: "REG 2",
        RatioText: "100%",
        AreaText: "1.0",
        ValuesText: "100,0,0",
        CommentText: string.Empty,
        NoteText: string.Empty,
        SourceRegularPadId: 1,
        TargetRegularPadId: 2,
        CadPadId: 1,
        IcIndex: 0,
        SourceDiffIndex: 10,
        TargetDiffIndex: 20,
        IsDirect: true,
        IsIncoming: false,
        IsOutgoing: false);
}
