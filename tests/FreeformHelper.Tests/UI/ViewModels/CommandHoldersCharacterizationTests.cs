// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using Avalonia.Headless.XUnit;
using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class CommandHoldersCharacterizationTests
{
    private static readonly string[] _matchingCommandNames =
    [
        nameof(FreeformHelperViewModel.MatchCommand),
        nameof(FreeformHelperViewModel.AutoDetectFreeformsCommand),
        nameof(FreeformHelperViewModel.ClearStep1ResultCommand),
        nameof(FreeformHelperViewModel.ClearStep2ResultCommand),
        nameof(FreeformHelperViewModel.SetFreeformNoneCommand),
        nameof(FreeformHelperViewModel.SetFreeformXCommand),
        nameof(FreeformHelperViewModel.SetFreeformYCommand),
        nameof(FreeformHelperViewModel.SetFreeformXYCommand),
    ];

    private static readonly (string Name, Type DeclaredType)[] _expectedCommands =
    [
        ("ExportNotchCommand", typeof(IAsyncRelayCommand)),
        ("ShowNotchDetailCommand", typeof(IAsyncRelayCommand)),
        ("UseSelectedRegularForNotchValidationCommand", typeof(IRelayCommand)),
        ("AnalyzeNotchValidationCommand", typeof(IRelayCommand)),
        ("ClearNotchValidationCommand", typeof(IRelayCommand)),
        ("FocusNotchValidationItemCommand", typeof(IRelayCommand<NotchValidationDisplayItem>)),
        ("PreviousNotchPreviewStageCommand", typeof(IRelayCommand)),
        ("NextNotchPreviewStageCommand", typeof(IRelayCommand)),
        ("SaveProjectCommand", typeof(IAsyncRelayCommand)),
        ("LoadProjectCommand", typeof(IAsyncRelayCommand)),
        ("ClearSelectionCommand", typeof(IRelayCommand)),
        ("QuickFocusCommand", typeof(IRelayCommand)),
        ("OpenDxfCommand", typeof(IAsyncRelayCommand)),
        ("MatchCommand", typeof(IAsyncRelayCommand)),
        ("ImportRegularVisibilityMaskCommand", typeof(IAsyncRelayCommand)),
        ("ClearRegularVisibilityMaskCommand", typeof(IRelayCommand)),
        ("AutoDetectFreeformsCommand", typeof(IAsyncRelayCommand)),
        ("ClearStep1ResultCommand", typeof(IRelayCommand)),
        ("ClearStep2ResultCommand", typeof(IRelayCommand)),
        ("ClearStep3ResultCommand", typeof(IRelayCommand)),
        ("ClearStep4ResultCommand", typeof(IRelayCommand)),
        ("ClearStep5ResultCommand", typeof(IRelayCommand)),
        ("FitCommand", typeof(IRelayCommand)),
        ("UndoCommand", typeof(IRelayCommand)),
        ("SetFreeformNoneCommand", typeof(IRelayCommand)),
        ("SetFreeformXCommand", typeof(IRelayCommand)),
        ("SetFreeformYCommand", typeof(IRelayCommand)),
        ("SetFreeformXYCommand", typeof(IRelayCommand)),
    ];

    [Fact]
    public void CommandsExposeTheExpectedPublicNamesAndDeclaredTypesWithoutPublicSetters()
    {
        Assert.All(_expectedCommands, expected =>
        {
            var property = GetPublicCommandProperty(expected.Name);
            Assert.Equal(expected.DeclaredType, property.PropertyType);
            Assert.Null(property.GetSetMethod());
        });
    }

    [AvaloniaFact]
    public void CommandsKeepDistinctInstancesForOneViewModel()
    {
        var vm = new FreeformHelperViewModel();
        var commands = ReadCommands(vm);

        Assert.All(_expectedCommands, expected =>
            Assert.Same(ReadCommand(vm, expected.Name), ReadCommand(vm, expected.Name)));
        AssertPairwiseDistinct(commands);
    }

    [AvaloniaFact]
    public void CommandsAreNotSharedBetweenViewModels()
    {
        var first = ReadCommands(new FreeformHelperViewModel());
        var second = ReadCommands(new FreeformHelperViewModel());

        Assert.All(first, command => Assert.All(second, other => Assert.NotSame(command, other)));
    }

    [AvaloniaFact]
    public async Task CommandsNotifyAndFollowTheProjectSessionGateAsync()
    {
        var release = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new FreeformHelperViewModel
        {
            PickLoadProjectPathAsync = () => release.Task.WaitAsync(TestContext.Current.CancellationToken),
        };
        vm.ShowCad = !vm.ShowCad;
        var commands = ReadCommands(vm);
        var notifications = commands.Select(command => ObserveAvailability(command, GetParameter(command))).ToArray();
        Assert.Equal(ProjectSessionMode.Ready, vm.SessionMode);
        Assert.All(commands, command => Assert.True(command.CanExecute(GetParameter(command))));
        Assert.False(vm.FocusNotchValidationItemCommand.CanExecute(null));

        var load = vm.LoadProjectCommand.ExecuteAsync(null);
        try
        {
            Assert.Equal(ProjectSessionMode.LoadingProject, vm.SessionMode);
            Assert.All(commands, command => Assert.False(command.CanExecute(GetParameter(command))));
            Assert.False(vm.FocusNotchValidationItemCommand.CanExecute(null));
            Assert.All(notifications, states => Assert.Contains(false, states));
            foreach (var states in notifications)
            {
                states.Clear();
            }
        }
        finally
        {
            release.TrySetResult(null);
            await load.WaitAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(ProjectSessionMode.Ready, vm.SessionMode);
        Assert.All(commands, command => Assert.True(command.CanExecute(GetParameter(command))));
        Assert.False(vm.FocusNotchValidationItemCommand.CanExecute(null));
        Assert.All(notifications, states => Assert.Contains(true, states));
        Assert.All(commands.Zip(ReadCommands(vm)), pair => Assert.Same(pair.First, pair.Second));
    }

    [AvaloniaFact]
    public void UndoCommandTracksPublicDisplayEditsAndNotifiesAvailability()
    {
        var vm = new FreeformHelperViewModel();
        var originalShowCad = vm.ShowCad;
        var notifications = ObserveAvailability(vm.UndoCommand, null);
        Assert.False(vm.CanUndo);
        Assert.False(vm.UndoCommand.CanExecute(null));

        vm.ShowCad = !originalShowCad;

        Assert.True(vm.CanUndo);
        Assert.True(vm.UndoCommand.CanExecute(null));
        Assert.True(Assert.Single(notifications));

        vm.UndoCommand.Execute(null);

        Assert.Equal(originalShowCad, vm.ShowCad);
        Assert.False(vm.CanUndo);
        Assert.False(vm.UndoCommand.CanExecute(null));
        Assert.Collection(notifications, available => Assert.True(available), available => Assert.False(available));
    }

    [AvaloniaFact]
    public async Task ClearStep1ResultExecutesOnlyWhenTheSessionIsReadyAsync()
    {
        var release = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new FreeformHelperViewModel
        {
            PickLoadProjectPathAsync = () => release.Task.WaitAsync(TestContext.Current.CancellationToken),
        };
        var load = vm.LoadProjectCommand.ExecuteAsync(null);
        try
        {
            Assert.Equal(ProjectSessionMode.LoadingProject, vm.SessionMode);
            Assert.Equal("Ready.", vm.StatusText);

            vm.ClearStep1ResultCommand.Execute(null);

            Assert.Equal("Ready.", vm.StatusText);
        }
        finally
        {
            release.TrySetResult(null);
            await load.WaitAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(ProjectSessionMode.Ready, vm.SessionMode);
        vm.ClearStep1ResultCommand.Execute(null);
        Assert.Equal("Step 1 result cleared.", vm.StatusText);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MatchingCommandsKeepIdentityAndAvailabilityAcrossProjectLoadAsync(bool cancel)
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        var commands = ReadCommands(vm, _matchingCommandNames);
        var notifications = commands.Select(command => ObserveAvailability(command, null)).ToArray();
        var release = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PickLoadProjectPathAsync = () => release.Task.WaitAsync(TestContext.Current.CancellationToken);
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));

        var load = vm.LoadProjectCommand.ExecuteAsync(null);
        try
        {
            Assert.All(commands, command => Assert.False(command.CanExecute(null)));
            Assert.All(notifications, states => Assert.Equal([false], states));
            Assert.All(commands.Zip(ReadCommands(vm, _matchingCommandNames)), pair => Assert.Same(pair.First, pair.Second));
        }
        finally
        {
            release.TrySetResult(cancel ? null : project.PathFor("project.json"));
            await load.WaitAsync(TestContext.Current.CancellationToken);
        }

        await vm.WaitForGridRebuildIdleAsync();
        Assert.All(commands.Zip(ReadCommands(vm, _matchingCommandNames)), pair => Assert.Same(pair.First, pair.Second));
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));
        Assert.All(notifications, states => Assert.Equal([false, true], states));
    }

    [AvaloniaFact]
    public async Task MatchingCommandsDirectExecutionDuringLoadPreservesResultsAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        await vm.MatchCommand.ExecuteAsync(null);
        var regular = Assert.Single(vm.RegularPads, static pad => pad.MatchedCadPadId == 1);
        vm.ApplyCanvasSelection([], [regular.Index]);
        vm.SetFreeformXCommand.Execute(null);
        var links = vm.MatchLinksForCanvas;
        var tags = vm.RegularPads.Select(static pad => pad.Freeform).ToArray();
        var state = vm.GetWorkflowStateSnapshot();
        var status = vm.StatusText;
        var dirty = vm.HasUnsavedChanges;
        var release = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PickLoadProjectPathAsync = () => release.Task.WaitAsync(TestContext.Current.CancellationToken);
        var load = vm.LoadProjectCommand.ExecuteAsync(null);
        try
        {
            foreach (var command in ReadCommands(vm, _matchingCommandNames))
            {
                Assert.False(command.CanExecute(null));
                if (command is IAsyncRelayCommand asyncCommand) await asyncCommand.ExecuteAsync(null);
                else command.Execute(null);
            }

            Assert.Same(links, vm.MatchLinksForCanvas);
            Assert.Equal(tags, vm.RegularPads.Select(static pad => pad.Freeform));
            Assert.Equal(state, vm.GetWorkflowStateSnapshot());
            Assert.Equal(status, vm.StatusText);
            Assert.Equal(dirty, vm.HasUnsavedChanges);
            Assert.Equal([regular.Index], vm.SelectedRegularPadIndices);
        }
        finally
        {
            release.TrySetResult(null);
            await load.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaFact]
    public async Task MatchingCommandsSurvivePendingEditLoadVetoAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        var commands = ReadCommands(vm, _matchingCommandNames);
        var notifications = commands.Select(command => ObserveAvailability(command, null)).ToArray();
        var links = vm.MatchLinksForCanvas;
        var calls = new List<string>();
        vm.EnsureNoPendingEdits = () => { calls.Add("guard"); return false; };
        vm.PickLoadProjectPathAsync = () =>
        {
            calls.Add("picker");
            return Task.FromResult<string?>(project.PathFor("project.json"));
        };

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.Equal(["picker", "guard"], calls);
        Assert.Same(links, vm.MatchLinksForCanvas);
        Assert.All(commands.Zip(ReadCommands(vm, _matchingCommandNames)), pair => Assert.Same(pair.First, pair.Second));
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));
        Assert.All(notifications, states => Assert.Equal([false, true], states));
    }

    [AvaloniaTheory]
    [InlineData("MatchCommand")]
    [InlineData("AutoDetectFreeformsCommand")]
    public async Task MatchingAsyncCommandsDisableCanExecuteOnlyWhileRunningAsync(string name)
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        await vm.MatchCommand.ExecuteAsync(null);
        var command = Assert.IsAssignableFrom<IAsyncRelayCommand>(ReadCommand(vm, name));
        var availability = ObserveAvailability(command, null);
        command.CanExecuteChanged += (_, _) => Assert.Equal(!command.IsRunning, command.CanExecute(null));

        var execution = command.ExecuteAsync(null);
        Assert.Equal(!execution.IsCompleted, command.IsRunning);
        Assert.Equal(!command.IsRunning, command.CanExecute(null));
        await execution.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(command.IsRunning);
        Assert.True(command.CanExecute(null));
        Assert.NotEmpty(availability);
        Assert.True(availability[^1]);
    }

    [AvaloniaTheory]
    [InlineData("MatchCommand")]
    [InlineData("AutoDetectFreeformsCommand")]
    [InlineData("ClearStep1ResultCommand")]
    [InlineData("ClearStep2ResultCommand")]
    [InlineData("SetFreeformNoneCommand")]
    [InlineData("SetFreeformXCommand")]
    [InlineData("SetFreeformYCommand")]
    [InlineData("SetFreeformXYCommand")]
    public async Task MatchingCommandsPreserveTheExistingUndoEntryAsync(string name)
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        await vm.MatchCommand.ExecuteAsync(null);
        vm.ApplyCanvasSelection([], [vm.RegularPads[0].Index]);
        Assert.False(vm.CanUndo);
        var showCad = vm.ShowCad;
        vm.ShowCad = !showCad;
        var command = ReadCommand(vm, name);

        if (command is IAsyncRelayCommand asyncCommand) await asyncCommand.ExecuteAsync(null);
        else command.Execute(null);
        vm.UndoCommand.Execute(null);

        Assert.Equal(showCad, vm.ShowCad);
        Assert.False(vm.CanUndo);
        Assert.False(vm.UndoCommand.CanExecute(null));
    }

    private static PropertyInfo GetPublicCommandProperty(string name)
    {
        var property = typeof(FreeformHelperViewModel).GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(property);
        return property;
    }

    private static IRelayCommand ReadCommand(FreeformHelperViewModel vm, string name) =>
        Assert.IsAssignableFrom<IRelayCommand>(GetPublicCommandProperty(name).GetValue(vm));

    private static IRelayCommand[] ReadCommands(FreeformHelperViewModel vm, IEnumerable<string>? names = null) =>
        (names ?? _expectedCommands.Select(expected => expected.Name)).Select(name => ReadCommand(vm, name)).ToArray();

    private static void AssertPairwiseDistinct(IRelayCommand[] commands)
    {
        for (var index = 0; index < commands.Length; index++)
        {
            for (var other = index + 1; other < commands.Length; other++)
            {
                Assert.NotSame(commands[index], commands[other]);
            }
        }
    }

    private static List<bool> ObserveAvailability(IRelayCommand command, object? parameter)
    {
        List<bool> states = [];
        command.CanExecuteChanged += (_, _) => states.Add(command.CanExecute(parameter));
        return states;
    }

    private static NotchValidationDisplayItem? GetParameter(IRelayCommand command) =>
        command is IRelayCommand<NotchValidationDisplayItem> ? CreateValidationItem() : null;

    private static NotchValidationDisplayItem CreateValidationItem()
    {
        return new NotchValidationDisplayItem(
            KindText: "DIRECT",
            RowText: "#1",
            VersionText: "2.2",
            IcText: "IC 1",
            SourceText: "REG 11 / diff 10",
            TargetText: "REG 11 / diff 10",
            RatioText: "100%",
            AreaText: "100",
            ValuesText: string.Empty,
            CommentText: string.Empty,
            NoteText: string.Empty,
            SourceRegularPadId: 11,
            TargetRegularPadId: 11,
            CadPadId: 101,
            IcIndex: 0,
            SourceDiffIndex: 10,
            TargetDiffIndex: 10,
            IsDirect: true,
            IsIncoming: false,
            IsOutgoing: false);
    }
}
