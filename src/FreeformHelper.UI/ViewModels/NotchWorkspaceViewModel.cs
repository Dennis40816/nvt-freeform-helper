// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns Notch validation presentation, actions and the existing workspace command instances.</summary>
public sealed partial class NotchWorkspaceViewModel : ObservableObject
{
    private readonly NotchValidationOperations _validationOperations;
    private readonly NotchValidationFocusOperation _focusValidation;

    internal NotchWorkspaceViewModel(
        NotchValidationOperations validationOperations,
        NotchValidationFocusOperation focusValidation)
    {
        _validationOperations = validationOperations;
        _focusValidation = focusValidation;
    }

    internal NotchCommands Commands { get; set; } = null!;
}
