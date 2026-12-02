// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns Notch validation, preview, detail, generation and export presentation, actions and workspace commands.</summary>
public sealed partial class NotchWorkspaceViewModel : ObservableObject
{
    private readonly NotchValidationOperations _validationOperations;
    private readonly NotchValidationFocusOperation _focusValidation;
    private readonly NotchPreviewOperations _previewOperations;
    private readonly NotchPreviewPlaybackOperations _playbackOperations;
    private readonly NotchDetailOperations _detailOperations;
    private readonly NotchExportOperations _exportOperations;

    internal NotchWorkspaceViewModel(
        NotchValidationOperations validationOperations,
        NotchValidationFocusOperation focusValidation,
        NotchPreviewOperations previewOperations,
        NotchPreviewPlaybackOperations playbackOperations,
        NotchDetailOperations detailOperations,
        NotchExportOperations exportOperations)
    {
        _validationOperations = validationOperations;
        _focusValidation = focusValidation;
        _previewOperations = previewOperations;
        _playbackOperations = playbackOperations;
        _detailOperations = detailOperations;
        _exportOperations = exportOperations;
    }

    internal NotchCommands Commands { get; set; } = null!;
}
