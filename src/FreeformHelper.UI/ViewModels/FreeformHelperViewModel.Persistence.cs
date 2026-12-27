using System.Globalization;
using Avalonia.Threading;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;
using Nvt.Core.Avalonia.Threading;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// This partial class of <see cref="FreeformHelperViewModel"/> manages all persistence-related
/// operations related to notch table export.
/// </summary>
public sealed partial class FreeformHelperViewModel
{
    private Task ExportNotchAsync() => NotchWorkspace.ExportNotchAsync();

    private NotchExportOperations CreateNotchExportOperations() => new(
        CreatePorts: CreateNotchExportPorts,
        WorkflowOperations: CreateNotchExportOperationPorts(),
        GenerateAsync: (cad, grid, label, progress) => GenerateCurrentNotchTableAsync(cad, grid, label, progress),
        ReadSafetyAudit: () => SimulationSafetyOverview.Current is { IsStale: true } stale
            ? (null, stale.SummaryText)
            : (GetCurrentSimulationSafetyAudit?.Invoke(), null),
        GetSelectionDialog: () => OpenNotchExportSelectionAsync,
        AttachEditing: selection => selection.Editing.AttachProject(this),
        PreviewRow: PreviewNotchExportRowSelection,
        ApplyVersion: ApplyNotchExportVersionSelection,
        FileTypeChanged: OnSelectedNotchExportFileTypeOptionChanged,
        ProfileChanged: OnSelectedNotchExportProfileOptionChanged,
        InvalidateProjection: () =>
        {
            _notchFinalProjection.Next();
            _notchExportGenerationCacheService.InvalidateCadAllocationProjectedRowCount();
        },
        DropGeneratedTable: () => _notchCache.LastGeneratedTable = null,
        ClearGenerationCache: _notchExportGenerationCacheService.Clear);

    private NotchExportPorts CreateNotchExportPorts(
        Func<CadPadSet, RegularGrid, string, bool, Task<NotchTable?>> buildTableAsync) => new(
        tryGetInputs: TryGetNotchExportInputs,
        getSavePicker: () => PickSaveNotchPathAsync,
        buildTableAsync: buildTableAsync,
        getExportType: () => SelectedNotchExportFileTypeOption,
        getSettings: () => _projectFile.Settings,
        validateWorkflowGate: () =>
        {
            var gate = WorkflowStepGateService.Validate(WorkflowStepId.Step5Export, BuildWorkflowStateSnapshot());
            if (gate.IsAllowed)
            {
                gate = WorkflowStepGateService.ValidateNotchTagSource(_workflowDispatch.Execution(WorkflowStepId.Step2Freeform).Current);
            }
            return (gate.IsAllowed, gate.Message);
        },
        captureGenerationCurrency: CaptureNotchExportGenerationCurrency,
        writeAsync: (path, payload) => TextExportWriter.WriteAsync(path, payload, includeBom: false, CancellationToken.None));

    private NotchExportOperationPorts CreateNotchExportOperationPorts() => new(
        createStatus: CreateNotchExportStatus,
        runAsync: RunUiOperationAsync,
        yieldUiAsync: YieldNotchExportUiAsync,
        beginBusy: BeginNotchOperationBusyScope,
        endBusy: EndNotchOperationBusyScope,
        setProgress: value => NotchExportProgress = value,
        setSummary: value => NotchExportSummary = value,
        getSummary: () => NotchExportSummary,
        setProgressText: value => NotchExportProgressText = value,
        formatError: NotchExportErrorFormatter.Format,
        info: message => _logger.Info(message),
        warn: message => _logger.Warn(message),
        infoFormat: (message, arguments) => _logger.Info(CultureInfo.InvariantCulture, message, arguments),
        warnFormat: (message, arguments) => _logger.Warn(CultureInfo.InvariantCulture, message, arguments),
        debugFormat: (message, arguments) => _logger.Debug(CultureInfo.InvariantCulture, message, arguments),
        error: (exception, message, arguments) => _logger.Error(exception, message, arguments));

    private bool TryGetNotchExportInputs(string missingStatus, out CadPadSet cad, out RegularGrid grid)
        => TryGetOperationCadAndGrid(DxfWorkspace.BuildFilteredCadPadSet, missingStatus, out cad, out grid);

    private NotchExportStatus CreateNotchExportStatus(string operationName)
    {
        var status = CreateStatusScope(operationName);
        return new NotchExportStatus(status.ReportSuccess, status.ReportProgress, status.ReportBlocked, status.ReportStatus);
    }

    private Func<bool> CaptureNotchExportGenerationCurrency()
    {
        var finalProjectionRevision = _notchFinalProjection.Read();
        var sourceRevision = SimulationWorkspaceSourceRevision;
        return () => IsNotchFinalProjectionCurrent(finalProjectionRevision, sourceRevision);
    }

    private static async Task YieldNotchExportUiAsync()
    {
        if (UiThread.TryGetRunningDispatcher(out var dispatcher))
        {
            await dispatcher!.InvokeAsync(static () => { }, DispatcherPriority.Background);
        }
    }
}
