using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    partial void OnEnableToFullChanged(bool value)
    {
        NotifyNotchModelSummaryChanged();
        if (_isLoadingSettings)
        {
            return;
        }

        OnPropertyChanged(nameof(CanShowToFullPreviewToggle));
    }

    partial void OnEnableBoundaryVirtualAreaCapChanged(bool value)
    {
        NotifyNotchModelSummaryChanged();
    }

    partial void OnBoundaryVirtualAreaCapPercentChanged(decimal value)
    {
        var clamped = Math.Clamp(value, 0m, 1000m);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                BoundaryVirtualAreaCapPercent = clamped;
            }
            return;
        }

        NotifyNotchModelSummaryChanged();
    }

    partial void OnEnableTargetCoverageGuardChanged(bool value)
    {
        NotifyNotchModelSummaryChanged();
    }

    partial void OnTargetCoverageCapPercentChanged(decimal value)
    {
        var clamped = Math.Clamp(value, 0m, NotchV22TargetAllocationPolicy.MaxCombinedPercent);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                TargetCoverageCapPercent = clamped;
            }
            return;
        }

        NotifyNotchModelSummaryChanged();
    }

}
