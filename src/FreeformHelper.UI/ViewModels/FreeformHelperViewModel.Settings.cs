// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// This partial class of <see cref="FreeformHelperViewModel"/> manages the interaction
/// between the UI properties and the application's <see cref="ProjectSettings"/>.
/// It handles loading settings into the UI, applying UI changes back to settings,
/// and triggering related actions like grid rebuilds.
/// </summary>
public sealed partial class FreeformHelperViewModel
{
    private void RebuildCascadeSettings() => Matching.RebuildCascadeSettings(
        _projectFile.Settings.Grid.PerIcXChannels, _projectFile.Settings.Grid.PerIcYChannels);

    /// <summary>
    /// Clamps a decimal value to an integer within a specified min/max range.
    /// </summary>
    internal static int ClampToInt(decimal value, int min, int max)
    {
        var v = (int)Math.Round(value);
        if (v < min) return min;
        if (v > max) return max;
        return v;
    }

    /// <summary>
    /// Overrides the base <see cref="ObservableObject.OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs)"/> method to
    /// automatically mark the project as dirty (unsaved) if a persisted setting changes.
    /// </summary>
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        NotifyWorkspaceLayoutChanged(e.PropertyName);

        if (_isLoadingSettings || e.PropertyName is null ||
            (e.PropertyName == nameof(SelectedBoundLayerOption) && _settingsSuppression.IsBoundLayerSelectionChangeActive))
        {
            return; // Loading settings and refreshing bounds options do not edit the project.
        }

        if (e.PropertyName == nameof(HasUnsavedChanges))
        {
            return; // Don't mark as dirty if HasUnsavedChanges itself is changed.
        }

        if (ShouldApplyDirectSettingsChange(e.PropertyName))
        {
            ApplySettingsOrchestration(e.PropertyName);
        }
        else if (SettingsStateViewModel.IsDirtySetting(e.PropertyName))
        {
            // No plan runs for a normalized or suppressed notification, but the stored value still changed.
            MarkUnsaved();
            SchedulePersistAppGeneralSettings();
        }
    }
}
