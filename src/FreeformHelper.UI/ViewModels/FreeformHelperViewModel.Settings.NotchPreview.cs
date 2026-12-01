using System.Collections.ObjectModel;
using FreeformHelper.Application.Settings;
using FreeformHelper.UI.Controls;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    // A query format applies to one operation; restoring it must keep the accepted export current.
    internal void SetRuntimeNotchExportFileType(NotchExportFileTypeOption option)
    {
        using (_settingsSuppression.EnterSettingsLoading()) SelectedNotchExportFileTypeOption = option;
    }

    partial void OnSelectedNotchCompensationModelOptionChanged(NotchCompensationModelOption value)
    {
        ApplyNotchCompensationModeToLegacySwitches(value.Value);
        NotifyNotchModelSummaryChanged();
    }

    private void ApplyNotchCompensationModeToLegacySwitches(
        NotchCompensationModel mode,
        bool? currentGainEnableToRegular = null,
        bool? currentGainEnableToFull = null)
    {
        var (enableToRegular, enableToFull) = mode switch
        {
            NotchCompensationModel.CurrentGain => (
                currentGainEnableToRegular ?? true,
                currentGainEnableToFull ?? true),
            NotchCompensationModel.ConservativeNoGain => (true, true),
            NotchCompensationModel.Disabled => (false, false),
            _ => (currentGainEnableToRegular ?? true, currentGainEnableToFull ?? true),
        };
        using (_settingsSuppression.EnterSettingsLoading())
        using (_undoSuppression.Enter())
        {
            EnableToRegular = enableToRegular;
            EnableToFull = enableToFull;
        }

        OnPropertyChanged(nameof(CanShowToFullPreviewToggle));
        NotifyNotchModelSummaryChanged();
    }

    partial void OnEnableToFullRuleEngineChanged(bool value)
    {
        OnPropertyChanged(nameof(NotchToFullRuleEngineSummary));
    }

    partial void OnEnableToFullRuleTraceChanged(bool value)
    {
        OnPropertyChanged(nameof(NotchToFullRuleEngineSummary));
    }

    partial void OnEnableToRegularChanged(bool value)
    {
        NotifyNotchModelSummaryChanged();
    }

    partial void OnNotchCanvasPreviewItemsChanged(ObservableCollection<NotchCanvasPreviewItem> value)
    {
        NotifyNotchOverlayVisibilityChanged();
        SyncNotchPreviewPlaybackAndCanvas();
    }

    partial void OnToFullStrictOverlapPercentChanged(decimal value)
    {
        var clamped = Math.Clamp(value, 0m, 100m);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                ToFullStrictOverlapPercent = clamped;
            }
            return;
        }
    }

    private void RefreshNotchCanvasPreviewAfterStep3SettingsChanged()
    {
        var canRefreshPreview =
            _grid is not null &&
            _selectedCadIds.Count > 0 &&
            _workflowData.LatestPadMatch.CadToRegular.Count > 0;

        if (canRefreshPreview)
        {
            RefreshNotchCanvasPreview(showStatus: false);
            return;
        }

        SyncNotchPreviewPlaybackAndCanvas();
    }

    partial void OnNotchThresholdQ7Changed(decimal value)
    {
        var clamped = Math.Clamp(value, 0m, 128m);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                NotchThresholdQ7 = clamped;
            }
            return;
        }

        if (_settingsSuppression.IsNotchThresholdSyncActive)
        {
            return;
        }

        if (_isLoadingSettings)
        {
            return;
        }

        if (LinkNotchThresholds)
        {
            using (_settingsSuppression.EnterNotchThresholdSync())
            {
                NotchThresholdPercent = Math.Round(clamped * 100m / 128m, 2);
            }
        }
    }

    partial void OnNotchThresholdPercentChanged(decimal value)
    {
        var clamped = Math.Clamp(value, 0m, 100m);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                NotchThresholdPercent = clamped;
            }
            return;
        }

        if (_settingsSuppression.IsNotchThresholdSyncActive)
        {
            return;
        }

        if (_isLoadingSettings)
        {
            return;
        }

        if (LinkNotchThresholds)
        {
            var q7 = Math.Clamp((int)Math.Round(clamped * 128m / 100m, MidpointRounding.AwayFromZero), 0, 128);
            using (_settingsSuppression.EnterNotchThresholdSync())
            {
                NotchThresholdQ7 = q7;
            }
        }
    }

    partial void OnLinkNotchThresholdsChanged(bool value)
    {
        if (_isLoadingSettings || _settingsSuppression.IsNotchThresholdSyncActive)
        {
            return;
        }

        if (!value)
        {
            return;
        }

        using (_settingsSuppression.EnterNotchThresholdSync())
        {
            NotchThresholdPercent = Math.Round(NotchThresholdQ7 * 100m / 128m, 2);
        }
    }

    partial void OnNotchPreviewVisualizationStepChanged(decimal value)
    {
        var clamped = Math.Clamp(value, 1m, 3m);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                NotchPreviewVisualizationStep = clamped;
            }
            return;
        }

        NotifyNotchOverlayVisibilityChanged();
        CanvasHost?.Invalidate();
    }

    partial void OnNotchPreviewAutoPlayEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(NotchPreviewAutoPlaySummary));
        SyncNotchPreviewPlaybackAndCanvas(forceAdvanceOnActivate: value);
    }

    partial void OnShowNotchCanvasPreviewChanged(bool value)
    {
        NotifyNotchOverlayVisibilityChanged();
        SyncNotchPreviewPlaybackAndCanvas();
    }

    partial void OnShowNotchToRegularLabelsChanged(bool value)
    {
        NotifyNotchOverlayVisibilityChanged();
        CanvasHost?.Invalidate();
    }

    private void NotifyNotchOverlayVisibilityChanged()
    {
        OnPropertyChanged(nameof(IsNotchCanvasPreviewVisible));
        OnPropertyChanged(nameof(CanControlNotchPreviewStage));
        OnPropertyChanged(nameof(NotchPreviewStageIndex));
        OnPropertyChanged(nameof(NotchPreviewStageSummary));
        OnPropertyChanged(nameof(NotchPreviewSeedLayerStateText));
        OnPropertyChanged(nameof(NotchPreviewCandidateLayerStateText));
        OnPropertyChanged(nameof(NotchPreviewFinalLayerStateText));
        OnPropertyChanged(nameof(IsNotchToRegularPreviewVisible));
        OnPropertyChanged(nameof(IsNotchToFullSeedPreviewVisible));
        OnPropertyChanged(nameof(IsNotchToFullCandidatePreviewVisible));
        OnPropertyChanged(nameof(IsNotchToFullFinalPreviewVisible));
    }

    private void SyncNotchPreviewPlaybackAndCanvas()
    {
        SyncNotchPreviewPlaybackAndCanvas(forceAdvanceOnActivate: false);
    }

    private void SyncNotchPreviewPlaybackAndCanvas(bool forceAdvanceOnActivate)
    {
        var isVisible = IsNotchCanvasPreviewVisible;
        var becameVisible = isVisible && !_notchCache.LastPreviewVisibleForPlayback;
        if (NotchPreviewAutoPlayEnabled && isVisible)
        {
            if (forceAdvanceOnActivate || becameVisible)
            {
                AdvanceNotchPreviewStageOnce();
            }

            StartNotchPreviewAutoPlayLoop();
        }
        else
        {
            StopNotchPreviewAutoPlayLoop();
        }

        _notchCache.LastPreviewVisibleForPlayback = isVisible;
        CanvasHost?.Invalidate();
    }

    partial void OnNotchPreviewAutoPlayIntervalMsChanged(decimal value)
    {
        var clamped = Math.Clamp(value, NotchPreviewTiming.AutoPlayIntervalMinMs, NotchPreviewTiming.AutoPlayIntervalMaxMs);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                NotchPreviewAutoPlayIntervalMs = clamped;
            }
            return;
        }

        OnPropertyChanged(nameof(NotchPreviewAutoPlaySummary));
        if (NotchPreviewAutoPlayEnabled)
        {
            RestartNotchPreviewAutoPlayLoop();
        }
    }

}
