using System.Collections.Frozen;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.CadExport;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Logging;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.Services.CadEditing;
using FreeformHelper.UI.UseCases.ProjectLoad;
using FreeformHelper.UI.ViewModels.Project;
using FreeformHelper.UI.ViewModels.Undo;
using NLog;
using Nvt.Core.Lifecycle;
using Nvt.Core.Threading;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// This partial class defines the core functionalities and state management
/// for the <see cref="FreeformHelperViewModel"/>. It acts as the central hub
/// coordinating between the UI (via commands and observable properties),
/// application services, and data models.
/// </summary>
public sealed partial class FreeformHelperViewModel : ObservableObject, IProjectEditingAvailability
{
    internal UiEventRunner UiEvents { get; }

    // Starts the fire-and-forget background loops and refreshes. Tests replace its runner to observe them.
    internal BackgroundWorkRunnerSlot BackgroundWork => BackgroundOperations.BackgroundWork;

    internal BackgroundOperationsViewModel BackgroundOperations { get; }

    // Logger instance for recording events and debugging information.
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Gets or sets the <see cref="ICanvasHost"/> reference, allowing the ViewModel
    /// to interact with the canvas control in the View without direct coupling.
    /// </summary>
    public ICanvasHost? CanvasHost { get; set; }

    private readonly ViewCallbacks _viewCallbacks = new();

    // --- Delegates for UI-specific Dialogs ---
    // These delegates are set by the View (FreeformHelperView) to enable the ViewModel
    // to trigger platform-specific file dialogs or confirmation prompts.
    public Func<Task<string?>>? PickOpenDxfPathAsync { get => _viewCallbacks.PickOpenDxfPathAsync; set => _viewCallbacks.PickOpenDxfPathAsync = value; }
    public Func<Task<string?>>? PickOpenRegularVisibilityMaskPathAsync { get => RegularMask.PickOpenRegularVisibilityMaskPathAsync; set => RegularMask.PickOpenRegularVisibilityMaskPathAsync = value; }
    public Func<Task<string?>>? PickLoadProjectPathAsync { get => _viewCallbacks.PickLoadProjectPathAsync; set => _viewCallbacks.PickLoadProjectPathAsync = value; }
    public Func<Task<string?>>? PickSaveProjectPathAsync { get => _viewCallbacks.PickSaveProjectPathAsync; set => _viewCallbacks.PickSaveProjectPathAsync = value; }
    public Func<string, string, Task<string?>>? PickSaveNotchPathAsync { get => _viewCallbacks.PickSaveNotchPathAsync; set => _viewCallbacks.PickSaveNotchPathAsync = value; }
    public Func<string, string, Task<string?>>? PickSaveExportPathAsync { get => CadExport.Dialogs.PickSaveExportPathAsync; set => CadExport.Dialogs.PickSaveExportPathAsync = value; }
    public Func<Task<bool>>? ConfirmEmbedDxfAsync { get => _viewCallbacks.ConfirmEmbedDxfAsync; set => _viewCallbacks.ConfirmEmbedDxfAsync = value; }
    public Func<string, string, Task>? ShowWarningAsync { get => CadExport.Dialogs.ShowWarningAsync; set => CadExport.Dialogs.ShowWarningAsync = value; }
    public Func<bool>? EnsureNoPendingEdits { get => _viewCallbacks.EnsureNoPendingEdits; set => _viewCallbacks.EnsureNoPendingEdits = value; }
    public Func<NotchDetailViewModel, Task>? OpenNotchDetailAsync { get => _viewCallbacks.OpenNotchDetailAsync; set => _viewCallbacks.OpenNotchDetailAsync = value; }
    public Func<NotchExportSelectionViewModel, Task<NotchTable?>>? OpenNotchExportSelectionAsync { get => _viewCallbacks.OpenNotchExportSelectionAsync; set => _viewCallbacks.OpenNotchExportSelectionAsync = value; }
    public Func<SimulationSafetyAuditResult?>? GetCurrentSimulationSafetyAudit { get => _viewCallbacks.GetCurrentSimulationSafetyAudit; set => _viewCallbacks.GetCurrentSimulationSafetyAudit = value; }
    public Func<DxfEditChangeListViewModel, Task>? OpenDxfEditChangeListAsync { get => DxfEdit.OpenDxfEditChangeListAsync; set => DxfEdit.OpenDxfEditChangeListAsync = value; }
    public Func<IndexMappingReportViewModel, Task>? OpenIndexMappingReportAsync { get => _viewCallbacks.OpenIndexMappingReportAsync; set => _viewCallbacks.OpenIndexMappingReportAsync = value; }
    public Func<DxfOverlapReportViewModel, Task>? OpenDxfOverlapReportAsync { get => DxfWorkspace.OpenDxfOverlapReportAsync; set => DxfWorkspace.OpenDxfOverlapReportAsync = value; }
    public Func<LayerImageExportContext, Task<LayerImageExportRequest?>>? OpenDxfLayerImageExportAsync { get => CadExport.Dialogs.OpenDxfLayerImageExportAsync; set => CadExport.Dialogs.OpenDxfLayerImageExportAsync = value; }

    // --- Application Services ---
    // Instances of various services responsible for business logic and data manipulation.
    private readonly JsonProjectStore _projectStore = new();
    private readonly NotchTableGenerator _notchTableGenerator = new();

    // --- Internal State Management ---
    // Independent nesting-safe suppression counters; UI-thread-only access.
    private readonly SettingsSuppressionScopes _settingsSuppression = new();
    private ProjectFile _projectFile { get => _projectSession.Document; set => _projectSession.Document = value; }

    /// <summary>
    /// Gets the <see cref="WorkspaceInteractionState"/> instance, which manages global UI interaction states
    /// such as current selection and active info popovers.
    /// </summary>
    public WorkspaceInteractionState InteractionState { get; } = new();

    /// <summary>Gets the stable CAD export child for this workspace.</summary>
    public CadExportViewModel CadExport => DxfWorkspace.CadExport;

    internal CadDocumentSession CadDocument { get; } = new();
    public DxfEditViewModel DxfEdit => DxfWorkspace.DxfEdit;

    private readonly CadEditWorkflow _cadEditWorkflow;
    private readonly CadEditReplay _cadEditReplay;
    private CadPadSet? _cad { get => CadDocument.Cad; set => CadDocument.Cad = value; }
    private RegularGrid? _grid => Matching.Grid; // Compatibility getter for shared session readers.
    private readonly WorkflowDataState _workflowData = new(); // Holds the latest pad match result and the cached workflow data snapshot built from it.

    private readonly SelectionCoordinator _selectionCoordinator;
    private readonly CadLoadUseCase _cadLoadUseCase;
    private readonly CadLoadWorkflowService _cadLoadWorkflowService;
    private readonly ProjectPersistenceCoordinator _projectPersistenceCoordinator;
    private readonly UndoService _undoService = new();
    private readonly UiOperationStatusReporter _statusReporter;

    /// <summary>Gets the confirmation hooks for project save and load that the View wires.</summary>
    public ProjectDialogHooks ProjectDialogs { get; } = new();

    /// <summary>Gets the mask child, whose identity survives project replacement.</summary>
    public RegularMaskViewModel RegularMask => Matching.RegularMask;

    /// <summary>
    /// Initializes a new instance of the <see cref="FreeformHelperViewModel"/> class.
    /// Sets up default values, initializes UI options, and configures commands.
    /// </summary>
    public FreeformHelperViewModel(AppGeneralSettingsStore? appGeneralSettingsStore = null)
        : this(appGeneralSettingsStore, null)
    {
    }

    private void PushDrawingUndo(Action undo, string description)
    {
        PushUndo(UndoOwner.ForDrawing(undo), description);
    }

    private (CadEditWorkflow Workflow, CadEditReplay Replay, IDxfEditActions Actions, DxfEditInteraction Interaction) CreateCadEditEngine()
    {
        var publication = new CadEditPublication(
            CaptureCadEditNotifications, SyncRelayeredCadState, SyncRotatedCadState,
            SyncHiddenCadIdsToProject, SyncCombinedCadState, SyncDuplicateCadState);
        var layers = new CadEditLayers(
            () => new(DxfWorkspace.CaptureLayerSelectionSnapshot(), SelectedBoundLayerOption?.Name, SelectedRegularSourceLayerOption?.Name),
            UpdateLayerToggles,
            () => _projectFile.DxfLayerRenames, PublishLayerRename, DxfWorkspace.RestoreLayerSelectionAfterCadLayerEdit,
            CadLayersMatchDocument, name => DxfEditTargetLayerName = name,
            DxfWorkspace.DescribeBlockedPadEdit, DxfWorkspace.IsReferenceLayer, GridLayerPads);
        var effects = new CadEditEffects(
            InteractionState.ClosePadInfo, () => _selectionCoordinator.ClearSelection(CanvasHost),
            () => DxfWorkspace.FilterCadPads(rebuildBounds: true), () => _ = TriggerGridRebuildAsync(requestFit: false),
            SetStatus, MarkUnsaved, PushDrawingUndo);
        var interaction = CreateDxfEditInteraction();
        var workflow = new CadEditWorkflow(CadDocument, publication, layers, effects, interaction);
        var actions = new DxfEditWorkflow(CadDocument, workflow, publication, layers, effects, interaction);
        return (workflow, new CadEditReplay(CadDocument, workflow, publication), actions, interaction);
    }

    private DxfEditInteraction CreateDxfEditInteraction() => new(
        () => InteractionState.SelectedCadIdSet, () => DxfEdit.PanelInput, name => DxfEdit.DxfEditNewLayerName = name,
        FocusDxfEditCadPad, SetStatus,
        () => OnPropertyChanged(nameof(CanOffsetSelectedCadOutputFwDiffIndices)),
        () => OnPropertyChanged(nameof(Step4DiffShiftSelectionSummary)));

    private DxfEditViewModel CreateDxfEditChild(IDxfEditActions actions, DxfEditInteraction interaction)
    {
        var child = new DxfEditViewModel(
            CadDocument, actions, interaction,
            new CadEditPersistence(ids => _projectFile.HiddenCadPadIds = ids, ids => _projectFile.VisibleDuplicateCadPadIds = ids),
            () => _projectEditingSession.IsProjectEditingEnabled, DxfWorkspace.GetDxfLayerCategoryStates, DxfWorkspace.ApplyLayerCategorySelection);
        child.PropertyChanging += (_, args) => OnPropertyChanging(args);
        child.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(IsProjectEditingEnabled)) OnPropertyChanged(args);
        };
        return child;
    }

    private void FocusDxfEditCadPad(int cadPadId)
    {
        TryLocateSelection(
            new[] { cadPadId }, Array.Empty<int>(), focusSelection: true,
            notVisibleStatus: $"CAD {cadPadId} is not visible.",
            successStatusBuilder: (cadCount, _) => $"DXF edit focused: CAD {cadPadId} (CAD output={cadCount}).");
    }

    private CadExportViewModel CreateCadExport()
    {
        var inputs = new CadExportInputs(
            () => CadPads, () => DxfWorkspace.ReferenceLayerName,
            () => (_projectFile.Settings.ActiveAreaPixels.X, _projectFile.Settings.ActiveAreaPixels.Y),
            ProjectImagePreferences, () => _projectFile);
        var effects = new CadExportEffects(
            SetStatus, SetStatusError, RememberDxfLayerImageExportRequest, RunWithCadLoadCanvasOverlayAsync);
        return new CadExportViewModel(
            dialogs => new CadExportWorkflow(CadDocument, dialogs, inputs, effects, _logger), CreateEditingAsyncCommand);
    }

    internal DxfCombinedGroupReplayResult? ApplyCapturedDxfEditProjectState(
        PersistedDxfEditProjectState state, string? cadFallbackWarning = null)
    {
        DxfCombinedGroupReplayResult replay = _cadEditReplay.Apply(state, cadFallbackWarning);
        if (CadDocument.Cad is { } cad)
        {
            PublishReplayedLayers(cad);
        }

        return replay;
    }

    private BackgroundOperationsViewModel CreateBackgroundOperations()
    {
        var child = new BackgroundOperationsViewModel(_logger);
        child.PropertyChanging += (_, args) => OnPropertyChanging(args);
        child.PropertyChanged += (_, args) =>
        {
            OnPropertyChanged(args);
            if (args.PropertyName == nameof(IsCadLoadCanvasOverlayVisible))
            {
                _projectEditingSession.NotifyFileBusyChanged();
            }
        };
        return child;
    }

    private readonly ProjectEditingSession _projectEditingSession;

    internal FreeformHelperViewModel(AppGeneralSettingsStore? appGeneralSettingsStore, UiEventRunner? uiEvents)
    {
        BackgroundOperations = CreateBackgroundOperations();
        NotchWorkspace = CreateNotchWorkspace();
        DxfWorkspace = CreateDxfWorkspace();
        var editEngine = CreateCadEditEngine();
        (_cadEditWorkflow, _cadEditReplay) = (editEngine.Workflow, editEngine.Replay);
        _selectionOwner = new(CreateSelectionOwner, LazyThreadSafetyMode.None);
        _workspaceToggleRegistry = new WorkspaceToggleRegistry(OnPropertyChanging, OnPropertyChanged);
        _canvasAppearance = CreateCanvasAppearanceState();
        DxfWorkspace.InitializeImportChoices(TrackUndo);
        Matching = CreateMatchingWorkspace();
        _workflowDispatch = new WorkflowDispatchCoordinator(this, DxfWorkspace, Matching, NotchWorkspace);
        _workspaceNavigation = new WorkspaceNavigationPresentation(this, DxfWorkspace, Matching, NotchWorkspace, MoveToWorkflowStep, OnPropertyChanged);
        _workflowPanelState = new WorkflowPanelState(SelectWorkspaceWorkStep, OnPropertyChanging, OnPropertyChanged);
        _projectEditingSession = new ProjectEditingSession(PublishProjectEditingAvailabilityChange, () => IsCadLoadCanvasOverlayVisible);
        _projectSession = new ProjectSessionState(
            new ProjectFile(), () => _cad is not null, _projectEditingSession, OnPropertyChanging, OnPropertyChanged);
        DxfWorkspace.DxfEdit = CreateDxfEditChild(editEngine.Actions, editEngine.Interaction);
        _dxfLayerImagePreferenceState = new DxfLayerImagePreferenceState(MarkUnsaved, SchedulePersistAppGeneralSettings);
        _projectUiSnapshotMapper = new ProjectUiSnapshotMapper(CreateProjectSnapshotReaders());
        StartupPerfTracker.Mark("workspace.vm-ctor-start");
        (_statusReporter, _simulationSessionBuilder) = CreateSimulationServices();
        Matching.RegularMask = CreateRegularMask();
        UiEvents = uiEvents ?? new UiEventRunner(new UiEventFailureReporter(_statusReporter).Report, EmergencyLogSink.Report);
        _appGeneralSettingsStore = appGeneralSettingsStore ?? new AppGeneralSettingsStore();
        _appGeneralPersistenceCoordinator = new AppGeneralPersistenceCoordinator(this);
        _appGeneralPersistenceCoordinator.InitializeAppGeneralSettingsPersistence();
        LogLevelOptions = BuildLogLevelOptions();
        CadOutputFwDiffAutoModeOptions = BuildCadOutputFwDiffAutoModeOptions();
        NotchWorkspace.InitializeExportOptions();
        NotchCompensationModelOptions = BuildNotchCompensationModelOptions();
        _selectedNotchCompensationModelOption = NotchCompensationModelOptions[0];
        _selectedLogLevelOption = ResolveInitialLogLevelOption();
        DxfWorkspace.InitializeLayerSelectionOptions();
        StartupPerfTracker.Mark("workspace.vm-options-initialized");
        // Layered settings precedence: Project > App General > Built-in defaults.
        // At startup without a project file loaded, app general overrides default values.
        _appGeneralPersistenceCoordinator.TryApplyAppGeneralSettingsLayer();
        _appGeneralPersistenceCoordinator.SuppressPersistence = true;
        ApplyCanvasColorDefaultsFromTokens();
        // Load initial settings to UI properties from layered settings snapshot.
        LoadSettingsToUi(_projectFile.Settings);
        ApplyViewSnapshot(_projectFile.UiSnapshot.View);
        ApplyImportSnapshot(_projectFile.UiSnapshot.Import);
        _appGeneralPersistenceCoordinator.SuppressPersistence = false;
        StartupPerfTracker.Mark("workspace.vm-settings-loaded");
        _workspaceToggleRegistry.InitializeWorkspaceHeaderItems(_canvasAppearance);
        StartupPerfTracker.Mark("workspace.vm-header-initialized");
        RebuildCascadeSettings(); // Initialize cascade-related settings.
        StartupPerfTracker.Mark("workspace.vm-cascade-initialized");
        NotchWorkspace.Commands = CreateNotchCommands(); // Register Notch commands first.
        // Register project commands next, through the existing editing session registry.
        _projectCommands = new ProjectCommandOwner(
            CreateEditingAsyncCommand, CreateEditingAsyncCommand, SaveProjectAsync, LoadProjectAsync);
        _selectionCommands = CreateSelectionCommands(); // Register selection commands next.
        DxfWorkspace.CadExport = CreateCadExport(); // Export commands register before the other DXF commands.
        _dxfWorkspaceCommands = CreateDxfWorkspaceCommands();
        _generalCommands = CreateGeneralCommands(); // Finish command registration in the original order.
        StartupPerfTracker.Mark("workspace.vm-commands-initialized");
        InteractionState.SelectionChanged += OnInteractionSelectionChanged;
        Matching.RebuildOperations = CreateGridRebuildOperations();
        _selectionCoordinator = new SelectionCoordinator(InteractionState);
        _cadLoadUseCase = new CadLoadUseCase();
        _cadLoadWorkflowService = new CadLoadWorkflowService(_cadLoadUseCase);
        DxfWorkspace.CatalogSource = new LayerCatalogStateService(new DxfLayerCatalogReader());
        _projectPersistenceCoordinator = CreateProjectPersistenceCoordinator();
        NotchWorkspace.InitializeExportWorkflow();
        StartupPerfTracker.Mark("workspace.vm-usecases-initialized");
        _logger.Debug(CultureInfo.InvariantCulture, "FreeformHelperViewModel initialized.");
        StartupPerfTracker.Mark("workspace.vm-ctor-complete");
    }

    private RegularMaskViewModel CreateRegularMask()
    {
        var stateChange = _settingsSuppression.RegularMaskStateChange;
        var effects = new RegularMaskEffects(
            GetGrid: Matching.ReadGrid,
            HasCad: () => _cad is not null,
            GetVisiblePads: () => CadPads.Count > 0 ? CadPads.ToList() : DxfWorkspace.BuildFilteredCadPadSet()?.Pads.ToList(),
            UpdateMapping: UpdateCadOutputFwDiffIndexing,
            InvalidateCanvas: () => CanvasHost?.Invalidate(),
            InvalidateDownstream: () => InvalidateDownstreamFromStep4(showStatus: false),
            PublishSimulationChange: NotifySimulationWorkspaceSourceChanged,
            InvalidateSnapshot: InvalidateWorkflowDataSnapshot,
            RefreshDuplicateGroups: () => RefreshStep4DuplicateDiffGroups(),
            ClearProjectEmbeddedMask: () =>
            {
                _projectFile.EmbeddedRegularVisibilityMask = null;
                _projectFile.EmbeddedRegularVisibilityMaskName = null;
            },
            MarkUnsaved: MarkUnsaved,
            SetStatus: message => SetStatus(message),
            EnterStateChange: stateChange.Enter,
            IsStateChangeActive: stateChange.IsActive);
        return new RegularMaskViewModel(presentation => new RegularMaskWorkflow(presentation, effects, _logger));
    }

    /// <summary>
    /// Ensures an initial grid is built when the application starts if no CAD data
    /// or existing grid is present. This is typically for displaying an empty grid initially.
    /// </summary>
    public void EnsureInitialGrid() => Matching.EnsureInitialGrid();

    internal Task WaitForGridRebuildIdleAsync() => Matching.WaitForGridRebuildIdleAsync();

    /// <summary>
    /// Ensures that the canvas content is fitted to view upon initial load,
    /// or schedules it if the canvas host is not yet available.
    /// </summary>
    public void EnsureInitialFit() => Matching.EnsureInitialFit(CanvasHost is not null);

    /// <summary>Gets the pad match and workflow snapshot holder for tests.</summary>
    internal WorkflowDataState WorkflowDataForTests => _workflowData;

    internal int WorkflowDataSnapshotBuildCount { get; private set; }

    private WorkflowDataSnapshot BuildWorkflowDataSnapshot()
    {
        if (_workflowData.SnapshotCache is { } cached)
        {
            return cached;
        }

        var activeMask = RegularMask.Workflow.ActiveRegularPadIds?.ToFrozenSet();

        var cadToRegular = _workflowData.LatestPadMatch.CadToRegular
            .ToDictionary(
                static pair => pair.Key,
                static pair => (IReadOnlyList<PadMatchLink>)pair.Value.ToArray())
            .ToFrozenDictionary();

        var snapshot = new WorkflowDataSnapshot(
            new CadOutputFwDiffIndexMap(_cadOutputFwDiffIndexByCadId, CadIndexMaps.AssignmentConflicts),
            _latestCadOutputFwDiffAssignmentDecisionsByCadId.ToFrozenDictionary(),
            _cadIcIndexByCadId.ToFrozenDictionary(),
            _cadDisplayIndexByCadId.ToFrozenDictionary(),
            cadToRegular,
            _projectFile.CadOutputFwDiffIndexOverrides.ToFrozenDictionary(),
            activeMask);
        _workflowData.SnapshotCache = snapshot;
        WorkflowDataSnapshotBuildCount++;
        return snapshot;
    }

    internal void InvalidateWorkflowDataSnapshot()
    {
        _workflowData.SnapshotCache = null;
    }

    private void SetLatestPadMatchResult(PadMatchResult result)
    {
        _workflowData.LatestPadMatch = result;
        InvalidateWorkflowDataSnapshot();
    }

    /// <summary>
    /// Holds the latest pad match result and the cached workflow data snapshot, for the main view model.
    /// </summary>
    internal sealed class WorkflowDataState
    {
        /// <summary>Gets or sets the pad match result of the last match run.</summary>
        internal PadMatchResult LatestPadMatch { get; set; } = PadMatchResult.Empty;

        /// <summary>
        /// Gets or sets the workflow data snapshot that is current; <see langword="null"/> after an invalidation.
        /// A deferred reader keeps the instance it started with and compares it with this one.
        /// </summary>
        internal WorkflowDataSnapshot? SnapshotCache { get; set; }
    }
}
