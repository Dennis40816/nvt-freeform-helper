// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.ViewModels.Settings;

/// <summary>Edits the v2.2 minimum share in percent. While linked, the Q7 gate is the stored value.</summary>
public sealed class NotchMinShareEditor : ObservableObject
{
    private readonly SettingsWindowViewModel _draft;

    internal NotchMinShareEditor(SettingsWindowViewModel draft)
    {
        _draft = draft;
        draft.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(SettingsWindowViewModel.NotchThresholdQ7)
                or nameof(SettingsWindowViewModel.NotchThresholdPercent)
                or nameof(SettingsWindowViewModel.LinkNotchThresholds))
            {
                OnPropertyChanged(nameof(Percent));
            }
        };
    }

    /// <summary>The percentage shown in Step 5. Display rounding is not written back to the project.</summary>
    public decimal Percent
    {
        get => _draft.LinkNotchThresholds
            ? Math.Round(_draft.NotchThresholdQ7 * NotchSettings.ThresholdPercentStep, 2, MidpointRounding.AwayFromZero)
            : _draft.NotchThresholdPercent;
        set
        {
            if (_draft.LinkNotchThresholds)
            {
                _draft.NotchThresholdQ7 = NotchSettings.ThresholdQ7FromPercent(value);
            }
            else
            {
                _draft.NotchThresholdPercent = value;
            }

            OnPropertyChanged();
        }
    }
}
