// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns Notch validation and canvas preview presentation, actions and workspace commands.</summary>
public sealed partial class NotchWorkspaceViewModel : ObservableObject
{
    private readonly NotchValidationOperations _validationOperations;
    private readonly NotchValidationFocusOperation _focusValidation;
    private readonly NotchPreviewOperations _previewOperations;
    private readonly NotchPreviewPlaybackOperations _playbackOperations;

    internal NotchWorkspaceViewModel(
        NotchValidationOperations validationOperations,
        NotchValidationFocusOperation focusValidation,
        NotchPreviewOperations previewOperations,
        NotchPreviewPlaybackOperations playbackOperations)
    {
        _validationOperations = validationOperations;
        _focusValidation = focusValidation;
        _previewOperations = previewOperations;
        _playbackOperations = playbackOperations;
    }

    internal NotchCommands Commands { get; set; } = null!;
}
