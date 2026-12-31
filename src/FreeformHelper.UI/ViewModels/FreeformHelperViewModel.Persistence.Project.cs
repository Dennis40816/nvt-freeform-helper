// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.ObjectModel;
using System.Globalization;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.UseCases.ProjectLoad;
using FreeformHelper.UI.ViewModels.Project;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Compatibility entries and service adapters for project persistence; CAD leaf behavior stays here until stage 2.</summary>
public sealed partial class FreeformHelperViewModel
{
    internal Task<bool>? TryStartSaveProjectCommandAsync()
        => _projectCommands.TryStartSaveAsync();

    /// <summary>Saves settings, overrides, the UI snapshot, and optionally embedded DXF data.</summary>
    /// <returns>True if the project was saved successfully, false otherwise.</returns>
    public Task<bool> SaveProjectAsync() => _projectPersistenceCoordinator.SaveProjectAsync();

    private Task LoadProjectAsync() => _projectPersistenceCoordinator.LoadProjectAsync();

    internal Task<ProjectLoadCommandResult> LoadProjectFromPathAsync(string path)
        => _projectPersistenceCoordinator.LoadProjectFromPathAsync(path);

    private ProjectPersistenceCoordinator CreateProjectPersistenceCoordinator()
    {
        var operations = CreateProjectOperationPorts();
        var applier = new ProjectLoadApplier(
            CreateProjectApplyPorts(), new ProjectCadPorts(LoadProjectCadAsync), CreateProjectReplayPorts(), operations);
        return new ProjectPersistenceCoordinator(
            CreateProjectPersistencePorts(new ProjectPersistenceUseCase(_projectStore)), CreateProjectSessionPorts(),
            operations, applier.ApplyAsync);
    }

    private ProjectPersistencePorts CreateProjectPersistencePorts(ProjectPersistenceUseCase useCase) => new(
        getSavePicker: () => PickSaveProjectPathAsync,
        getLoadPicker: () => PickLoadProjectPathAsync,
        getEmbedConfirmation: () => ConfirmEmbedDxfAsync,
        saveAsync: (pickPathAsync, confirmEmbedAsync) => SaveCurrentProjectStateAsync(useCase, pickPathAsync, confirmEmbedAsync),
        loadAsync: LoadPersistedProjectAsync,
        resolvePath: path =>
        {
            var result = ProjectPathResolver.Resolve(path, File.Exists);
            return (result.NormalizedPath, result.Code, result.Message);
        },
        prepareReplacementAsync: PrepareProjectReplacementAsync,
        saveThenLoadAsync: ReplaceProjectWorkflow.SaveThenLoadAsync,
        getBackupPath: () => UnsavedProjectBackup.PathFor(_appGeneralSettingsStore.SettingsPath),
        deleteBackup: UnsavedProjectBackup.TryDelete);

    private ProjectSessionPorts CreateProjectSessionPorts() => new(
        isEditingEnabled: () => IsProjectEditingEnabled,
        runLoadAsync: RunProjectLoadAsync,
        hasUnsavedWork: _projectSession.HasUnsavedProjectWork,
        captureCadEdits: () => DxfEditStateCapture.Capture(CadDocument, _projectFile),
        setDirty: value => HasUnsavedChanges = value,
        setLastSavedPath: path => _projectSession.LastSavedPath = path,
        flushDeferredAppSettings: _appGeneralPersistenceCoordinator.FlushDeferredAppGeneralSettingsIfNeeded);

    private async Task<(bool IsCancelled, string? Path, string? EmbedWarning)> SaveCurrentProjectStateAsync(
        ProjectPersistenceUseCase useCase, Func<Task<string?>> pickPathAsync, Func<Task<bool>>? confirmEmbedAsync)
    {
        var result = await useCase.SaveAsync(new ProjectSaveRequest(
            Project: _projectFile,
            Grid: _grid,
            CadPadCustomValues: ManualSizing.CadPadCustomValues,
            PickSaveProjectPathAsync: pickPathAsync,
            ConfirmEmbedDxfAsync: confirmEmbedAsync,
            BuildUiSnapshot: () => _projectUiSnapshotMapper.Build(_cad is null ? MissingDxfImportOptions : CadDocument.ImportOptions),
            ApplyUiToSettings: ApplyUiToSettings,
            HasCadLoaded: _cad is not null,
            LoadedDxf: CadDocument.LoadedDxf,
            HasLoadedEmbeddedMask: RegularMask.Workflow.EmbeddedMask is not null));
        if (result.IsSaved && _projectFile.EmbeddedRegularVisibilityMask is { } mask)
        {
            RegularMask.Workflow.AcceptEmbeddedMask(mask, _projectFile.EmbeddedRegularVisibilityMaskName);
        }

        return (result.IsCancelled, result.Path, result.EmbedWarning);
    }

    private async Task<(bool IsCancelled, ProjectFile? Project, string? Path)> LoadPersistedProjectAsync(string path)
    {
        var result = await ProjectPersistenceUseCase.LoadAsync(new ProjectLoadRequest(
            PickLoadProjectPathAsync: () => Task.FromResult<string?>(path),
            CanProceedWithPendingEdits));
        return (result.IsCancelled, result.Project, result.Path);
    }

    private async Task<ProjectReplacementPlan> PrepareProjectReplacementAsync(
        Func<Task<string?>> pickPathAsync, Func<bool> hasUnsavedWork, Func<Task<string?>> backUpAsync)
    {
        var plan = await ReplaceProjectWorkflow.PrepareAsync(
            pickPathAsync, hasUnsavedWork, backUpAsync, () => ProjectDialogs.ConfirmSaveBeforeLoadAsync);
        return new ProjectReplacementPlan(
            plan.Outcome switch
            {
                ReplaceProjectOutcome.Cancel => ProjectReplacementOutcome.Cancel,
                ReplaceProjectOutcome.Load => ProjectReplacementOutcome.Load,
                ReplaceProjectOutcome.SaveThenLoad => ProjectReplacementOutcome.SaveThenLoad,
                _ => ProjectReplacementOutcome.Other
            },
            plan.Path, plan.BackupPath, plan.Message);
    }

    private ProjectOperationPorts CreateProjectOperationPorts() => new(
        createStatus: operation =>
        {
            var status = CreateStatusScope(operation);
            return new ProjectOperationStatus(
                status.ReportSuccess, status.ReportProgress, status.ReportWarning, status.ReportBlocked, status.ReportError);
        },
        runAsync: RunUiOperationAsync,
        runBooleanAsync: RunUiOperationAsync,
        info: (message, arguments) => _logger.Info(CultureInfo.InvariantCulture, message, arguments),
        debug: (message, arguments) => _logger.Debug(CultureInfo.InvariantCulture, message, arguments),
        warnFormat: (message, arguments) => _logger.Warn(CultureInfo.InvariantCulture, message, arguments),
        infoMessage: message => _logger.Info(message),
        warn: message => _logger.Warn(message),
        error: (exception, message) => _logger.Error(exception, message));

    private ProjectApplyPorts CreateProjectApplyPorts() => new(
        getSuppressPersistence: () => _appGeneralPersistenceCoordinator.SuppressPersistence,
        setSuppressPersistence: value => _appGeneralPersistenceCoordinator.SuppressPersistence = value,
        installDocument: file =>
        {
            _projectFile = file;
            OnDrawingReplaced();
        },
        invalidateWorkflowSnapshot: InvalidateWorkflowDataSnapshot,
        setPath: path => _projectSession.LastSavedPath = path,
        beginSourceChangeBatch: () => _simulationSessionBuilder.SourceChanges.Begin(),
        replaceCustomPadValues: file => ManualSizing.ReplaceCadPadCustomValues(file.CadPadCustomValues),
        loadSettings: LoadSettingsToUi,
        applyView: ApplyViewSnapshot,
        applyImport: (snapshot, file) => ApplyImportSnapshot(snapshot, file),
        applyAppVisualPreferences: _appGeneralPersistenceCoordinator.TryApplyAppGeneralVisualPreferencesAfterProjectLoad,
        clearStep5: NotchWorkspace.ClearStep5Result,
        setDirty: value => HasUnsavedChanges = value,
        deferAppPersistence: _appGeneralPersistenceCoordinator.MarkProjectLoadedForAppGeneralPersistence,
        enterSettingsLoading: () => _settingsSuppression.EnterSettingsLoading(),
        resetCad: () => _cad = null,
        resetCadEditBaseline: () => ResetDxfEditBaseline(null),
        clearCadBuildCache: () => CadDocument.InvalidateFilteredCad(),
        clearCadCatalog: ClearDxfLayerCatalog,
        publishEmptyCadPads: () => CadPads = new ObservableCollection<CadPad>(),
        detachLayerToggles: DetachAndClearLayerToggles,
        runCadOverlayAsync: RunWithCadLoadCanvasOverlayAsync,
        rebuildGridAsync: () => TriggerGridRebuildAsync(requestFit: true),
        getMaskWarning: () => RegularMask.MissingFileWarning);

    private ProjectReplayPorts CreateProjectReplayPorts() => new(
        isStep2Enabled: () => AutoReplayStep2AfterProjectLoad,
        getDisabledMessage: () => WorkflowPipelineService.GetProjectLoadReplaySkippedMessage(
            WorkflowStepId.Step2Freeform, "disabled by setting"),
        buildPlan: () => WorkflowPipelineService.BuildProjectLoadReplayPlan(AutoReplayStep2AfterProjectLoad)
            .Select(CreateProjectReplayAction).ToArray());

    private ProjectReplayAction CreateProjectReplayAction(WorkflowStepId step)
    {
        var identity = step switch
        {
            WorkflowStepId.Step1Match => ProjectReplayStep.Step1Match,
            WorkflowStepId.Step2Freeform => ProjectReplayStep.Step2Freeform,
            _ => ProjectReplayStep.Other
        };
        Func<Task<bool>> executeAsync = step switch
        {
            WorkflowStepId.Step1Match => Matching.RestoreStep1MatchAfterProjectLoadAsync,
            WorkflowStepId.Step2Freeform => Matching.RestoreStep2FreeformAfterProjectLoadAsync,
            _ => () => Task.FromResult(false)
        };
        return new ProjectReplayAction(
            identity,
            () => WorkflowPipelineService.GetProjectLoadReplayStartedMessage(step),
            () => WorkflowPipelineService.GetProjectLoadReplayCompletedMessage(step),
            () => WorkflowPipelineService.GetProjectLoadReplaySkippedMessage(step, "preconditions not met"),
            executeAsync);
    }

    private Task<(long DxfElapsedMs, DxfCombinedGroupReplayResult? CombinedGroupReplay)> LoadProjectCadAsync(
        ProjectFile file,
        string path,
        ProjectOperationStatus status) => DxfWorkspace.LoadProjectCadAsync(
            file, status.ReportProgress,
            new DxfProjectCadOperations(
                TryLoad: options => TryLoadProjectCad(file, path, options),
                ClearVisibleIndexMap: () => RebuildVisibleDxfIndexMap(Array.Empty<CadPad>()),
                KeepEditsWithoutCad: () => _cadEditReplay.KeepWithoutCad(file)));

    private DxfProjectCad? TryLoadProjectCad(ProjectFile file, string path, DxfImportOptions options)
    {
        var outcome = _cadLoadUseCase.TryLoadFromProject(file.LastDxfPath, file.EmbeddedDxf, options, file.HasCadPadEdits());
        if (outcome is null) return null;

        return new DxfProjectCad(
            Catalog: outcome.Catalog,
            CatalogPath: outcome.SourcePath,
            InstallAndReplayAsync: () => InstallProjectCadAsync(file, outcome),
            BuildStatus: () => BuildCadLoadStatus(outcome, CadLoadContext.LoadProject, path),
            LogOutcome: () => LogCadLoadOutcome(outcome, CadLoadContext.LoadProject));
    }

    private async Task<DxfCombinedGroupReplayResult> InstallProjectCadAsync(ProjectFile file, CadLoadOutcome outcome)
    {
        // Project load and reopening a missing DXF both replay IDs through this entry.
        if (file.DxfSourceSha256 is { } expected && expected != outcome.SourceSha256 && file.HasCadPadEdits())
        {
            ClearDxfLayerCatalog();
            return _cadEditReplay.KeepWithoutCad(file, "The DXF file has changed");
        }

        PersistedDxfEditProjectState edits = DxfEditStateCapture.CaptureProjectState(file);
        CadPadSet cad = await Task.Run(() => CadEditTransforms.ApplyLayerRenames(outcome.Cad, file.DxfLayerRenames));
        InstallCadLoadOutcome(outcome with { Cad = cad }, null);

        ApplyImportSnapshot(file.UiSnapshot.Import, file);
        DxfCombinedGroupReplayResult replay = _cadEditReplay.Apply(edits, outcome.FallbackWarning);
        await PublishLoadedLayersAsync(file.UiSnapshot.View);
        return replay;
    }

    private void DetachAndClearLayerToggles()
    {
        DxfWorkspace.DetachLayerToggles();
        LayerToggles.Clear();
    }
}
