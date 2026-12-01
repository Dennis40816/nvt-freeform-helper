// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns the canvas overlap links and commands for one matching workspace.</summary>
internal sealed class MatchingWorkspaceViewModel(
    MatchingWorkspaceNotifications notifications,
    MatchingCommandOperations operations)
{
    private IReadOnlyList<PadMatchLink> _matchLinksForCanvas = Array.Empty<PadMatchLink>();
    private IAsyncRelayCommand? _matchCommand;
    private (IAsyncRelayCommand Detect, IRelayCommand ClearStep1, IRelayCommand ClearStep2)? _workflowCommands;
    private (IRelayCommand None, IRelayCommand X, IRelayCommand Y, IRelayCommand XY)? _tagCommands;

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
        _matchCommand = createAsyncCommand(operations.MatchAsync);
    }

    internal void InitializeWorkflowCommands(
        Func<Func<Task>, IAsyncRelayCommand> createAsyncCommand,
        Func<Action, IRelayCommand> createCommand)
    {
        _workflowCommands = (
            createAsyncCommand(operations.AutoDetectFreeformsAsync),
            createCommand(operations.ClearStep1Result),
            createCommand(operations.ClearStep2Result));
    }

    internal void InitializeTagCommands(Func<Action, IRelayCommand> createCommand)
    {
        _tagCommands = (
            createCommand(() => operations.SetFreeformForSelection(FreeformType.None)),
            createCommand(() => operations.SetFreeformForSelection(FreeformType.XWay)),
            createCommand(() => operations.SetFreeformForSelection(FreeformType.YWay)),
            createCommand(() => operations.SetFreeformForSelection(FreeformType.XYWay)));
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

            notifications.Changing(nameof(MatchLinksForCanvas));
            _matchLinksForCanvas = value;
            notifications.Changed(nameof(MatchLinksForCanvas));
        }
    }
}
