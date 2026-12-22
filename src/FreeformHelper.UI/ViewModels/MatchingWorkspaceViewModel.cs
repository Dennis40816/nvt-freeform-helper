// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Workspaces;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns matching progress, mask and sizing lifetimes, freeform results, canvas links and commands.</summary>
internal sealed partial class MatchingWorkspaceViewModel : IMatchingWorkspace
{
    private readonly MatchingWorkspaceNotifications _notifications;
    private readonly MatchingWorkflowOperations _operations;

    private IReadOnlyList<PadMatchLink> _matchLinksForCanvas = Array.Empty<PadMatchLink>();
    private IAsyncRelayCommand? _matchCommand;
    private (IAsyncRelayCommand Detect, IRelayCommand ClearStep1, IRelayCommand ClearStep2)? _workflowCommands;
    private (IRelayCommand None, IRelayCommand X, IRelayCommand Y, IRelayCommand XY)? _tagCommands;

    internal MatchingWorkspaceViewModel(
        MatchingWorkspaceNotifications notifications, MatchingWorkflowOperations operations,
        MatchingSettingsOperations settingsOperations, SettingsSuppressionScopes settingsSuppression)
    {
        _notifications = notifications;
        _operations = operations;
        SettingsState = new SettingsStateViewModel(notifications, settingsOperations, settingsSuppression);
        _workflow = new(operations.CreateWorkflow, LazyThreadSafetyMode.None);
        _manualSizingOwner = new(operations.CreateManualSizing, LazyThreadSafetyMode.None);
    }

    // Composition assigns the mask after the shared status reporter is ready.
    internal RegularMaskViewModel RegularMask { get; set; } = null!;

    public IAsyncRelayCommand MatchCommand =>
        _matchCommand ?? throw new InvalidOperationException("Match command has not been initialized.");
    public IAsyncRelayCommand AutoDetectFreeformsCommand =>
        _workflowCommands?.Detect ?? throw new InvalidOperationException("Matching workflow commands have not been initialized.");
    public IRelayCommand ClearStep1ResultCommand =>
        _workflowCommands?.ClearStep1 ?? throw new InvalidOperationException("Matching workflow commands have not been initialized.");
    public IRelayCommand ClearStep2ResultCommand =>
        _workflowCommands?.ClearStep2 ?? throw new InvalidOperationException("Matching workflow commands have not been initialized.");
    public IRelayCommand SetFreeformNoneCommand =>
        _tagCommands?.None ?? throw new InvalidOperationException("Freeform tag commands have not been initialized.");
    public IRelayCommand SetFreeformXCommand =>
        _tagCommands?.X ?? throw new InvalidOperationException("Freeform tag commands have not been initialized.");
    public IRelayCommand SetFreeformYCommand =>
        _tagCommands?.Y ?? throw new InvalidOperationException("Freeform tag commands have not been initialized.");
    public IRelayCommand SetFreeformXYCommand =>
        _tagCommands?.XY ?? throw new InvalidOperationException("Freeform tag commands have not been initialized.");

    // Register in phases around the mask and shell commands, preserving registry notification order.
    internal void InitializeMatchCommand(Func<Func<Task>, IAsyncRelayCommand> createAsyncCommand)
    {
        _matchCommand = createAsyncCommand(MatchAsync);
    }

    internal void InitializeWorkflowCommands(
        Func<Func<Task>, IAsyncRelayCommand> createAsyncCommand,
        Func<Action, IRelayCommand> createCommand)
    {
        _workflowCommands = (
            createAsyncCommand(AutoDetectFreeformsAsync),
            createCommand(_operations.ClearStep1Result),
            createCommand(_operations.ClearStep2Result));
    }

    internal void InitializeTagCommands(Func<Action, IRelayCommand> createCommand)
    {
        _tagCommands = (
            createCommand(() => Workflow.SetFreeformForSelection(FreeformType.None)),
            createCommand(() => Workflow.SetFreeformForSelection(FreeformType.XWay)),
            createCommand(() => Workflow.SetFreeformForSelection(FreeformType.YWay)),
            createCommand(() => Workflow.SetFreeformForSelection(FreeformType.XYWay)));
    }

    public IReadOnlyList<PadMatchLink> MatchLinksForCanvas
    {
        get => _matchLinksForCanvas;
        set
        {
            if (EqualityComparer<IReadOnlyList<PadMatchLink>>.Default.Equals(_matchLinksForCanvas, value))
            {
                return;
            }

            _notifications.Changing(nameof(MatchLinksForCanvas));
            _matchLinksForCanvas = value;
            _notifications.Changed(nameof(MatchLinksForCanvas));
        }
    }
}
