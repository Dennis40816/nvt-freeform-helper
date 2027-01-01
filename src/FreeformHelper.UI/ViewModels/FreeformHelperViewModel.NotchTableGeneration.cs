using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private Task<NotchTableGenerationResult?> GenerateCurrentNotchTableAsync(
        CadPadSet cad,
        RegularGrid grid,
        string operationLabel,
        IProgress<NotchGenerationProgress>? progress = null,
        WorkflowDataSnapshot? workflowSnapshot = null,
        bool reportStep5Progress = false,
        bool projectToCadOutputFwDiff = true,
        Action<string>? progressTextReporter = null)
        => new NotchGenerationService(CreateNotchGenerationOperations(), _notchExportGenerationCacheService,
                _notchTableGenerator, _logger)
            .GenerateAsync(cad, grid, operationLabel, progress, workflowSnapshot,
                reportStep5Progress, projectToCadOutputFwDiff, progressTextReporter);

    private NotchGenerationOperations CreateNotchGenerationOperations()
        => new(
            ReadTagSource: () => _workflowDispatch.Execution(WorkflowStepId.Step2Freeform).Current,
            PrepareInputs: PrepareNotchGenerationInputs,
            ReadFinalProjectionRevision: _notchFinalProjection.Read,
            ReadSourceRevision: () => SimulationWorkspaceSourceRevision,
            IsFinalProjectionCurrent: IsNotchFinalProjectionCurrent,
            PromoteSparseResult: PromoteSelectedNotchSparseResult,
            AcceptTable: AcceptNotchTable,
            BeginBusy: BeginNotchOperationBusyScope,
            EndBusy: EndNotchOperationBusyScope,
            SetProgress: value => NotchExportProgress = value,
            SetProgressText: value => NotchExportProgressText = value,
            SetStatus: SetStatus);

    private void AcceptNotchTable(NotchTable table)
    {
        _notchCache.LastGeneratedTable = table;
        _workflowDispatch.Execution(WorkflowStepId.Step5Export).Complete();
    }

    private void BeginNotchOperationBusyScope() => NotchWorkspace.BeginNotchOperationBusyScope();

    private void EndNotchOperationBusyScope() => NotchWorkspace.EndNotchOperationBusyScope();

    private ProjectSettings CaptureNotchGenerationSettings(ProjectSettings source)
    {
        ApplyUiToNotchSettings(source.Notch);
        ProjectSettings settings = CreateExportSettingsSnapshot(source);
        // The coverage guard needs every IC to attribute an electrode to its own IC.
        ApplyUiToGridSettings(settings.Grid);
        return settings;
    }

    private NotchGenerationInputs PrepareNotchGenerationInputs(CadPadSet cad, RegularGrid grid, WorkflowDataSnapshot? workflowSnapshot)
    {
        ProjectSettings exportSettings = CaptureNotchGenerationSettings(_projectFile.Settings);
        workflowSnapshot ??= BuildWorkflowDataSnapshot();
        var activeRegularPadIds = GetActiveRegularPadIdsForNotchComputation();
        var activeRegularHash = NotchExportFingerprints.ComputeActiveRegularHash(activeRegularPadIds);
        var cadOutputFwDiffHash = NotchExportFingerprints.ComputeCadOutputFwDiffHash(workflowSnapshot.CadOutputFwDiffIndexByCadId);
        var step3Revision = GetNotchStep3Revision();
        var selectedSparseResultRequest = NotchSparseResultUseCase.CreateRequest(
                _selectedCadIds,
                cad,
                _grid,
                grid,
                workflowSnapshot,
                selectedCadPad => GetOrBuildCadV22ResolvedResultCached(
                    selectedCadPad,
                    GetCadPadsForNotchComputation(selectedCadPad.Id),
                    activeRegularPadIds,
                    workflowSnapshot,
                    buildIfMissing: false));
        var generationSettingsFingerprint = NotchTableGenerator.ComputeCadAllocationResolvedBatchSettingsFingerprint(exportSettings);
        var settingsFingerprint = NotchExportFingerprints.CombineNotchExportSettingsFingerprint(
            generationSettingsFingerprint,
            activeRegularHash,
            cadOutputFwDiffHash);
        var cadFingerprint = BuildNotchExportCadFingerprint(cad);
        var gridFingerprint = BuildNotchExportGridFingerprint(grid);
        return new NotchGenerationInputs(
            exportSettings,
            activeRegularPadIds,
            activeRegularHash,
            step3Revision,
            selectedSparseResultRequest,
            settingsFingerprint,
            cadFingerprint,
            gridFingerprint,
            workflowSnapshot);
    }

    private void PromoteSelectedNotchSparseResult(
        NotchTableGenerator.CadAllocationResolvedBatch? resolvedBatch,
        NotchTableGenerator.CadAllocationSparseResultRequest? selectedSparseResultRequest,
        RegularGrid grid)
    {
        if (resolvedBatch is not null && selectedSparseResultRequest is not null)
        {
            var promotionWorkflowSnapshot = BuildWorkflowDataSnapshot();
            var selectedResolved = NotchSparseResultUseCase.GetCurrentResult(
                resolvedBatch,
                selectedSparseResultRequest,
                _selectedCadIds,
                _grid,
                grid,
                promotionWorkflowSnapshot);
            if (selectedResolved is not null && TryResolveNotchComputationInputs(
                    selectedSparseResultRequest.CadPadId,
                    out var currentCadPad,
                    out var currentCadPads,
                    out var currentActiveRegularPadIds))
            {
                _ = GetOrBuildCadV22ResolvedResultCached(
                    currentCadPad,
                    currentCadPads,
                    currentActiveRegularPadIds,
                    promotionWorkflowSnapshot,
                    precomputedResolved: selectedResolved);
            }
        }
    }

    private bool IsNotchFinalProjectionCurrent(long finalProjectionRevision, int sourceRevision)
    {
        return _notchFinalProjection.Read() == finalProjectionRevision &&
               SimulationWorkspaceSourceRevision == sourceRevision;
    }
}
