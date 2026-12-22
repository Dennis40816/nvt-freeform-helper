// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Workspaces;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns Notch validation, preview, detail, generation and export presentation, actions and workspace commands.</summary>
public sealed partial class NotchWorkspaceViewModel : ObservableObject, INotchWorkspace
{
    internal const string ExportNotRunSummary = "Notch export: not run.";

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

    /// <inheritdoc/>
    public IAsyncRelayCommand ExportNotchCommand => Commands.ExportNotchCommand;

    /// <inheritdoc/>
    public void RefreshStep3Preview() => RefreshNotchCanvasPreview(showStatus: true);

    /// <inheritdoc/>
    public void ClearStep3Result()
    {
        _previewOperations.InvalidateCompensationCache();
        ClearNotchCanvasPreview();
    }

    /// <inheritdoc/>
    public void ClearStep5Result()
    {
        ClearStep5ProjectedResult();
        NotchExportProgress = 0.0;
        NotchExportProgressText = "Idle.";
        IsNotchExporting = false;
        _exportOperations.ClearGenerationCache();
    }

    internal void ClearStep5ProjectedResult(bool clearPresentation = true)
    {
        _exportOperations.InvalidateProjection();
        if (!clearPresentation) return;
        NotchExportSummary = ExportNotRunSummary;
        _exportOperations.DropGeneratedTable();
        ClearNotchValidation();
    }
}
