// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.Input;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns the general command instances for one workspace.</summary>
internal sealed record GeneralCommands(
    IAsyncRelayCommand OpenDxfCommand,
    IRelayCommand ClearStep3ResultCommand,
    IRelayCommand ClearStep4ResultCommand,
    IRelayCommand ClearStep5ResultCommand,
    IRelayCommand FitCommand,
    IRelayCommand UndoCommand,
    MatchingWorkspaceViewModel Matching);
