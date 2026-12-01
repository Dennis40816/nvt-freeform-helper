using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private void ApplySettingsOrchestration(string changedPropertyName, bool isIndexAnchorAccepted = true)
    {
        ApplySettingsOrchestration([changedPropertyName], includeSettingsWindowPersistence: false, isIndexAnchorAccepted);
    }

    private void ApplySettingsWindowOrchestration(IReadOnlyCollection<string> changedPropertyNames)
    {
        ApplySettingsOrchestration(changedPropertyNames, includeSettingsWindowPersistence: true);
    }

    private void ApplySettingsOrchestration(
        IReadOnlyCollection<string> changedPropertyNames,
        bool includeSettingsWindowPersistence,
        bool isIndexAnchorAccepted = true)
    {
        ArgumentNullException.ThrowIfNull(changedPropertyNames);
        if (changedPropertyNames.Count == 0)
        {
            return;
        }

        var plan = SettingsApplyPlanBuilder.Resolve(
            changedPropertyNames,
            SettingsStateViewModel.IsDirtySetting,
            new SettingsChangeContext(IsPanelAlignment, IsDxfLayerRegularSource, includeSettingsWindowPersistence, isIndexAnchorAccepted));
        SettingsApplyCoordinator.Apply(
            new SettingsEffectSink(
                ExecuteSettingsAction, ExecuteSettingsEffect, InvalidateSettingsFinalProjection, SchedulePersistAppGeneralSettings),
            plan);
    }

    private bool ShouldApplyDirectSettingsChange(string propertyName)
    {
        // A normalized value or a companion setter is part of its outer setting change.
        if (_settingsSuppression.IsSettingsApplyActive) return false;
        return propertyName switch
        {
            nameof(SelectedScanOrderOption) or nameof(SelectedGridAlignmentOption) or
            nameof(SelectedRegularSourceModeOption) or nameof(SelectedCadOutputFwDiffAutoModeOption) => false,
            nameof(XChannels) or nameof(YChannels) => !_settingsSuppression.IsCascadeRebuildActive,
            nameof(CascadeIcSettings) => false,
            nameof(UseLocalSizing) or nameof(IsWidthRowLocal) or nameof(IsHeightColumnLocal) =>
                !_settingsSuppression.IsScopeSyncActive,
            nameof(NotchThresholdQ7) or nameof(NotchThresholdPercent) => !_settingsSuppression.IsNotchThresholdSyncActive,
            nameof(SelectedBoundLayerOption) => !_settingsSuppression.IsBoundLayerSelectionChangeActive,
            nameof(SelectedRegularSourceLayerOption) => !_settingsSuppression.IsRegularSourceLayerSelectionChangeActive,
            // Validation/clamping callbacks dispatch these only after accepting the input.
            nameof(CadOutputFwDiffIndexStart) or nameof(CadOutputFwDiffIndexAnchorCadId) => false,
            _ => true,
        };
    }

    private bool TryCommitCadOutputFwDiffIndexAnchorCadIdFromCurrentValue()
    {
        if (CadOutputFwDiffIndexAnchorCadId < 0)
        {
            _projectFile.CadOutputFwDiffIndexAnchorCadPadByIc.Clear();
            _projectFile.CadOutputFwDiffIndexAnchorCadPadId = null;
            SetStatus("CAD Output FW Diff anchor cleared for all ICs.");
            return true;
        }

        var cadId = ClampToInt(CadOutputFwDiffIndexAnchorCadId, 0, 2_000_000_000);
        if (!_cadIcIndexByCadId.TryGetValue(cadId, out var icIndex))
        {
            using (_settingsSuppression.EnterDxfIndexAnchorChange())
            {
                using (_undoSuppression.Enter())
                {
                    CadOutputFwDiffIndexAnchorCadId = -1;
                }
            }

            SetStatus($"CAD Output FW Diff anchor ignored: CAD {cadId} is not visible.");
            return false;
        }

        _projectFile.CadOutputFwDiffIndexAnchorCadPadByIc[icIndex] = cadId;
        _projectFile.CadOutputFwDiffIndexAnchorCadPadId = null;
        SetStatus($"CAD Output FW Diff anchor saved: IC {icIndex + 1} -> CAD {cadId}.");
        return true;
    }
}
