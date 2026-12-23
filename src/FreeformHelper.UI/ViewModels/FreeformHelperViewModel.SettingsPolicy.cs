using FreeformHelper.Application.Services;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    // These adapters execute individual effects. Ordering and coalescing belong to SettingsApplyCoordinator.
    private void ExecuteSettingsAction(SettingsOrchestrationActions action)
    {
        switch (action)
        {
            case SettingsOrchestrationActions.NotifyIsPanelAlignment: OnPropertyChanged(nameof(IsPanelAlignment)); break;
            case SettingsOrchestrationActions.NotifyIsDxfLayerRegularSource:
                OnPropertyChanged(nameof(IsDxfLayerRegularSource));
                if (!IsDxfLayerRegularSource) DxfWorkspace.NotifyCadLayerAggregateStateChanged();
                break;
            case SettingsOrchestrationActions.ApplyRegularSourceLayerAutoHidePolicy:
                DxfWorkspace.ApplyRegularSourceLayerAutoHidePolicy();
                if (IsDxfLayerRegularSource) DxfWorkspace.NotifyCadLayerAggregateStateChanged();
                break;
            case SettingsOrchestrationActions.InvalidateNotchValidationCache: InvalidateNotchValidationCache(); break;
            case SettingsOrchestrationActions.ShowSettingsResetStatus: SetStatus("Settings reset to defaults."); break;
        }
    }

    private void InvalidateSettingsFinalProjection(bool notifySourceChanged)
    {
        var execution = _workflowDispatch.Execution(WorkflowStepId.Step5Export);
        var result = execution.Current;
        var hasPresentation = result.HasPublishedResult || result.Status is
            WorkflowResultStatus.Running or WorkflowResultStatus.Failed or WorkflowResultStatus.Cancelled;
        execution.Invalidate();
        NotchWorkspace.ClearStep5ProjectedResult(clearPresentation: hasPresentation);
        if (hasPresentation) NotchExportSummary = execution.Present(NotchWorkspaceViewModel.ExportNotRunSummary, "Notch export");
        if (notifySourceChanged) NotifySimulationWorkspaceSourceChanged();
    }

    private void ExecuteSettingsEffect(SettingsChangeEffects effect)
    {
        switch (effect)
        {
            case SettingsChangeEffects.RebuildCascadeSettings:
                using (_settingsSuppression.EnterSettingsApply()) RebuildCascadeSettings();
                break;
            case SettingsChangeEffects.RefreshDxfRegularSourceHint: DxfWorkspace.RefreshDxfRegularSourceHint(); break;
            case SettingsChangeEffects.UpdateCadOutputFwDiffIndexing:
                UpdateCadOutputFwDiffIndexing(CadPads.ToList());
                NotifySimulationWorkspaceSourceChanged();
                break;
            case SettingsChangeEffects.InvalidateNotchCompensationCache: InvalidateNotchCompensationCache(); break;
            case SettingsChangeEffects.InvalidateStep2: InvalidateDownstreamFromStep2(showStatus: false); break;
            case SettingsChangeEffects.InvalidateStep3: InvalidateDownstreamFromStep3(showStatus: false); break;
            case SettingsChangeEffects.InvalidateStep4: InvalidateDownstreamFromStep4(showStatus: false); break;
            case SettingsChangeEffects.InvalidateMappingDiagnostics:
                _workflowDispatch.Execution(WorkflowStepId.Step4IndexDiagnostics).Invalidate();
                break;
            case SettingsChangeEffects.NotifyNotchOverlayVisibility: NotifyNotchOverlayVisibilityChanged(); break;
            case SettingsChangeEffects.RefreshNotchCanvasPreview: RefreshNotchCanvasPreviewAfterStep3SettingsChanged(); break;
            case SettingsChangeEffects.MarkUnsaved: MarkUnsaved(); break;
            case SettingsChangeEffects.PersistAppGeneralNow: PersistAppGeneralSettingsNow(); break;
            case SettingsChangeEffects.TriggerGridRebuildWithFit: _ = TriggerGridRebuildAsync(requestFit: true); break;
            case SettingsChangeEffects.TriggerGridRebuild: _ = TriggerGridRebuildAsync(requestFit: false); break;
        }
    }
}
