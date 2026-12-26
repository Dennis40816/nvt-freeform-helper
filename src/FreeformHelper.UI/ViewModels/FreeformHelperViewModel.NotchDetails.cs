using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Presentation;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private void RefreshNotchCanvasPreview(bool showStatus) => NotchWorkspace.RefreshNotchCanvasPreview(showStatus);

    private void ClearNotchCanvasPreview() => NotchWorkspace.ClearNotchCanvasPreview();

    private IEnumerable<NotchPreviewResolvedInput> ResolveSelectedCadNotchPreviewInputs(IReadOnlyList<int> selectedCadIds)
    {
        WorkflowDataSnapshot workflowSnapshot = BuildWorkflowDataSnapshot();
        IReadOnlyList<CadPad> source = ResolveCadPadsForComputationSource();
        NotchComputationInputs inputs = PrepareNotchInputs(source);
        HashSet<int>? activeIds = GetActiveRegularPadIdsForNotchComputation();
        int activeHash = NotchInputCounts.HashActive(activeIds);
        foreach (int cadId in selectedCadIds)
        {
            CadPad? targetCad = inputs.FindTarget(cadId, source);
            if (targetCad is null)
            {
                continue;
            }

            NotchComputationInputs.Pool pool = inputs.SelectPool(cadId);
            NotchV22ResolvedResult resolved = GetOrBuildCadV22ResolvedResultCached(
                targetCad, pool.Pads, activeIds, workflowSnapshot, fingerprints: (pool.Fingerprint, activeHash))!;
            yield return new NotchPreviewResolvedInput(targetCad.Id, resolved);
        }
    }

    private NotchPreviewOperations CreateNotchPreviewOperations() => new(
        ReadShowPreview: () => ShowNotchCanvasPreview,
        ReadHasGrid: () => _grid is not null,
        ReadSelection: () => new NotchPreviewSelectionInput(_selectedCadIds, CadPads.Select(static pad => pad.Id)),
        EnsureWorkflowStep: showStatus => TryEnsureWorkflowStep(WorkflowStepId.Step3NotchPreview, suppressStatus: !showStatus),
        ReadExecution: () => _workflowDispatch.Execution(WorkflowStepId.Step3NotchPreview),
        ResolveSelectedCad: ResolveSelectedCadNotchPreviewInputs,
        ItemsChanged: preview => OnNotchCanvasPreviewItemsChanged(preview.Items),
        InvalidateCanvas: () => CanvasHost?.Invalidate(),
        SetStatus: SetStatus,
        CompleteWorkflowStep: () => OnWorkflowStepCompleted(
            WorkflowStepId.Step3NotchPreview, invalidateDownstream: false, moveToNextStep: true),
        InvalidateCompensationCache: InvalidateNotchCompensationCache);

    private (NotchDetailViewModel Detail, IReadOnlyDictionary<int, int> CadOutputFwDiffByCadId) BuildNotchDetail(CadPad cad)
    {
        var workflowSnapshot = BuildWorkflowDataSnapshot();
        int? dxfIndex = workflowSnapshot.TryGetCadOutputFwDiffIndex(cad.Id, out var idx) ? idx : null;
        var resolved = GetOrBuildCadV22ResolvedResultCached(
            cad,
            GetCadPadsForNotchComputation(cad.Id),
            GetActiveRegularPadIdsForNotchComputation(),
            workflowSnapshot)!;
        return (NotchDetailUseCase.BuildFromResolvedResult(cad, dxfIndex, _grid!, _projectFile.Settings, resolved),
            workflowSnapshot.CadOutputFwDiffIndexByCadId);
    }

    /// <summary>Captures export inputs on the UI thread so the detail keeps the project as it was when it opened.</summary>
    private Func<NotchDetailExplanation> CaptureNotchRowExplanation(CadPad selectedCad, IReadOnlyDictionary<int, int> diffMap)
    {
        var cad = new CadPadSet(DxfWorkspace.BuildFilteredCadPadSet()!.Pads.ToArray());
        var grid = NotchDetailUseCase.SnapshotGrid(_grid!);
        // The same effective values export uses, applied to a copy so opening a detail never marks the project dirty.
        var settings = CreateExportSettingsSnapshot(_projectFile.Settings);
        ApplyUiToNotchSettings(settings.Notch);
        var firmwareOutput = NotchExportFileTypeMetadata.IsCExportType(SelectedNotchExportFileTypeOption.Value);
        HashSet<int>? activeIds = GetActiveRegularPadIdsForNotchComputation();
        return () => NotchDetailUseCase.BuildExplanation(selectedCad, cad, grid, settings, activeIds, diffMap, firmwareOutput);
    }

    private NotchDetailOperations CreateNotchDetailOperations() => new(
        HasDialogHandler: () => OpenNotchDetailAsync is not null,
        ReadHasDocuments: () => _cad is not null && _grid is not null,
        ReadSelectedCadId: () => _selectedCadIds.Count == 0 ? null : _selectedCadIds.First(),
        FindCad: cadId => _cad!.Pads.FirstOrDefault(pad => pad.Id == cadId) ?? CadPads.FirstOrDefault(pad => pad.Id == cadId),
        BuildDetail: BuildNotchDetail,
        CaptureExplanation: CaptureNotchRowExplanation,
        OpenDialogAsync: detail => OpenNotchDetailAsync!(detail),
        RunUiOperationAsync: (name, operation, onError) => RunUiOperationAsync(name, operation, onError, showModalSpinner: false),
        SetStatus: SetStatus,
        Logger: _logger);

    /// <summary>
    /// Gets the command to export the notch table in the currently selected format.
    /// </summary>
    public IAsyncRelayCommand ExportNotchCommand => NotchWorkspace.ExportNotchCommand;

    /// <summary>
    /// Gets the command to open the notch detail view for the selected CAD pad.
    /// </summary>
    public IAsyncRelayCommand ShowNotchDetailCommand => NotchWorkspace.Commands.ShowNotchDetailCommand;

    /// <summary>
    /// Gets the command to set notch validation target REG from current selection.
    /// </summary>
    public IRelayCommand UseSelectedRegularForNotchValidationCommand => NotchWorkspace.Commands.UseSelectedRegularForNotchValidationCommand;

    /// <summary>
    /// Gets the command to analyze notch rows/flow for current validation REG.
    /// </summary>
    public IRelayCommand AnalyzeNotchValidationCommand => NotchWorkspace.Commands.AnalyzeNotchValidationCommand;

    /// <summary>
    /// Gets the command to clear notch validation result.
    /// </summary>
    public IRelayCommand ClearNotchValidationCommand => NotchWorkspace.Commands.ClearNotchValidationCommand;

    /// <summary>
    /// Gets the command to focus canvas selection based on one validation row.
    /// </summary>
    public IRelayCommand<NotchValidationDisplayItem> FocusNotchValidationItemCommand => NotchWorkspace.Commands.FocusNotchValidationItemCommand;

    /// <summary>
    /// Gets the command to move Notch Stage preview to previous stage.
    /// </summary>
    public IRelayCommand PreviousNotchPreviewStageCommand => NotchWorkspace.Commands.PreviousNotchPreviewStageCommand;

    /// <summary>
    /// Gets the command to move Notch Stage preview to next stage.
    /// </summary>
    public IRelayCommand NextNotchPreviewStageCommand => NotchWorkspace.Commands.NextNotchPreviewStageCommand;

    /// <summary>Gets the stable Notch display and command child for this workspace.</summary>
    public NotchWorkspaceViewModel NotchWorkspace { get; }

    private NotchWorkspaceViewModel CreateNotchWorkspace()
    {
        var child = new NotchWorkspaceViewModel(
            new NotchValidationOperations(GetPrimarySelectedRegularPadIdForNotchValidation,
                TryBuildNotchValidationTrace, SetStatus),
            (cadIds, regularIds, notVisibleStatus, successStatusBuilder) =>
                TryLocateSelection(cadIds, regularIds, true, notVisibleStatus, successStatusBuilder),
            CreateNotchPreviewOperations(),
            new NotchPreviewPlaybackOperations(
                () => NotchPreviewAutoPlayEnabled, () => IsNotchCanvasPreviewVisible,
                () => NotchPreviewVisualizationStep, () => NotchPreviewAutoPlayIntervalMs,
                () => _undoSuppression.Enter(), stage => NotchPreviewVisualizationStep = stage,
                BackgroundWork.Run, ex => _logger.Warn(ex, "Notch preview auto-play loop crashed.")),
            CreateNotchDetailOperations(),
            CreateNotchExportOperations());
        child.PropertyChanging += (_, args) => OnPropertyChanging(args);
        child.PropertyChanged += (_, args) => OnPropertyChanged(args);
        return child;
    }

    /// <summary>Creates the notch commands once during construction.</summary>
    private NotchCommands CreateNotchCommands()
    {
        return new NotchCommands(
            ExportNotchCommand: CreateEditingAsyncCommand(ExportNotchAsync),
            ShowNotchDetailCommand: CreateEditingAsyncCommand(NotchWorkspace.ShowNotchDetailAsync),
            UseSelectedRegularForNotchValidationCommand: CreateEditingCommand(UseSelectedRegularForNotchValidation),
            AnalyzeNotchValidationCommand: CreateEditingCommand(AnalyzeNotchValidation),
            ClearNotchValidationCommand: CreateEditingCommand(ClearNotchValidation),
            FocusNotchValidationItemCommand: CreateEditingCommand<NotchValidationDisplayItem>(FocusNotchValidationItem),
            PreviousNotchPreviewStageCommand: CreateEditingCommand(() => NotchWorkspace.ShiftNotchPreviewStage(-1)),
            NextNotchPreviewStageCommand: CreateEditingCommand(() => NotchWorkspace.ShiftNotchPreviewStage(1)));
    }

    private readonly NotchExportGenerationCacheService _notchExportGenerationCacheService = new();

    private readonly NotchComputationSession _notchComputationSession = new();

    private readonly NotchValidationSession _notchValidationSession = new();

    private readonly NotchExportFingerprintRevisions _notchExportFingerprintRevisions = new();

    private readonly NotchResultCacheState _notchCache = new(); // Holds the notch validation cache, last generated table and playback visibility.

    /// <summary>Gets the notch result cache holder for tests.</summary>
    internal NotchResultCacheState NotchCacheForTests => _notchCache;

    /// <summary>Gets the notch preview timing for tests.</summary>
    internal NotchPreviewTiming NotchPreviewTimingForTests => NotchWorkspace.PreviewTiming;

    /// <summary>
    /// Holds the last generated notch table and the last preview visibility seen by playback, for the main view model.
    /// </summary>
    internal sealed class NotchResultCacheState
    {
        /// <summary>Gets or sets the table of the last notch generation.</summary>
        internal NotchTable? LastGeneratedTable { get; set; }

        /// <summary>Gets or sets the preview visibility that the last playback sync saw.</summary>
        internal bool LastPreviewVisibleForPlayback { get; set; }
    }
}
