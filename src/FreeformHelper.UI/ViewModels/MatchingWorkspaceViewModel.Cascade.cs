// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.ComponentModel;
using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.ViewModels;

internal sealed partial class MatchingWorkspaceViewModel
{
    private ObservableCollection<CascadeIcSetting> _cascadeIcSettings = new();

    public ObservableCollection<CascadeIcSetting> CascadeIcSettings
    {
        get => _cascadeIcSettings;
        set
        {
            if (EqualityComparer<ObservableCollection<CascadeIcSetting>>.Default.Equals(_cascadeIcSettings, value)) return;

            _notifications.Changing(nameof(CascadeIcSettings));
            _cascadeIcSettings = value;
            _notifications.Changed(nameof(CascadeIcSettings));
        }
    }

    /// <summary>
    /// Rebuilds cascade per-IC settings from current channel and cascade counts.
    /// </summary>
    internal void RebuildCascadeSettings(IEnumerable<int> perIcXChannels, IEnumerable<int> perIcYChannels)
    {
        // Unsubscribe from previous settings to prevent memory leaks or multiple subscriptions.
        foreach (var setting in CascadeIcSettings)
        {
            setting.PropertyChanged -= OnCascadeSettingChanged;
            setting.ChannelChanging -= OnCascadeSettingChanging;
        }

        var cascade = Math.Max(1, (int)Math.Round(GridAndMatch.CascadeNum));
        var baseX = Math.Max(1, (int)Math.Round(GridAndMatch.XChannels));
        var baseY = Math.Max(1, (int)Math.Round(GridAndMatch.YChannels));

        var layout = CascadeIcLayoutService.Build(
            cascade,
            baseX,
            baseY,
            perIcXChannels,
            perIcYChannels);
        var list = new ObservableCollection<CascadeIcSetting>();
        foreach (var row in layout.Rows)
        {
            var item = new CascadeIcSetting(row.IcIndex, row.XChannels, row.YChannels);
            item.PropertyChanged += OnCascadeSettingChanged; // Subscribe to changes.
            item.ChannelChanging += OnCascadeSettingChanging; // Subscribe to pending changes (for undo).
            list.Add(item);
        }

        CascadeIcSettings = list; // Update UI-bound collection.
        UpdateGlobalChannelsFromPerIc(list); // Sync global X/Y channels.
    }

    /// <summary>
    /// Event handler for changes in individual <see cref="CascadeIcSetting"/> properties.
    /// Updates the underlying project settings and triggers a grid rebuild.
    /// </summary>
    private void OnCascadeSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not CascadeIcSetting)
        {
            return;
        }

        // Collect current per-IC channel counts.
        var perIcX = CascadeIcSettings
            .Select(s => Math.Max(1, (int)Math.Round(s.XChannels)))
            .ToList();
        var perIcY = CascadeIcSettings
            .Select(s => Math.Max(1, (int)Math.Round(s.YChannels)))
            .ToList();

        // Update project settings.
        _operations.ReplacePerIcChannels(perIcX, perIcY);

        // Calculate new total X and max Y channels.
        var totalX = perIcX.Sum();
        var maxY = perIcY.Count == 0 ? 1 : perIcY.Max();

        // Update global X/Y channels if they differ, suppressing cascade rebuild during this update.
        if (GridAndMatch.XChannels != totalX)
        {
            using (_operations.EnterCascadeRebuild())
            {
                using (_operations.EnterUndoSuppression())
                {
                    _operations.SetXChannels(totalX);
                }
            }
        }

        if (GridAndMatch.YChannels != maxY)
        {
            using (_operations.EnterCascadeRebuild())
            {
                using (_operations.EnterUndoSuppression())
                {
                    _operations.SetYChannels(maxY);
                }
            }
        }

        _operations.ApplyCascadeSettings();
    }

    /// <summary>
    /// Event handler for the <see cref="CascadeIcSetting.ChannelChanging"/> event.
    /// Used to track changes in cascade settings for undo/redo functionality.
    /// </summary>
    private void OnCascadeSettingChanging(object? sender, CascadeChannelChangingEventArgs e)
    {
        if (sender is not CascadeIcSetting setting)
        {
            return;
        }

        // Track the change as an undoable action.
        // The row raises this only for a real change, so the plain undo port is enough.
        _operations.PushUndo(() =>
        {
            using (_operations.EnterUndoSuppression())
            {
                if (e.PropertyName == nameof(CascadeIcSetting.XChannels))
                {
                    setting.XChannels = e.OldValue;
                }
                else if (e.PropertyName == nameof(CascadeIcSetting.YChannels))
                {
                    setting.YChannels = e.OldValue;
                }
            }
        }, $"IC {setting.IcIndex} {e.PropertyName}");
    }

    /// <summary>
    /// Updates the global X and Y channel properties
    /// based on the sum/max of individual IC channel settings.
    /// </summary>
    /// <param name="list">The list of <see cref="CascadeIcSetting"/>.</param>
    private void UpdateGlobalChannelsFromPerIc(ObservableCollection<CascadeIcSetting> list)
    {
        if (list.Count == 0)
        {
            return;
        }

        // Recalculate per-IC channel counts.
        var perIcX = list.Select(s => Math.Max(1, (int)Math.Round(s.XChannels))).ToList();
        var perIcY = list.Select(s => Math.Max(1, (int)Math.Round(s.YChannels))).ToList();

        // Update project settings.
        _operations.ReplacePerIcChannels(perIcX, perIcY);

        var totalX = perIcX.Sum();
        var maxY = perIcY.Max();

        // Update global X/Y channels if they differ, suppressing cascade rebuild during this update.
        if (GridAndMatch.XChannels != totalX || GridAndMatch.YChannels != maxY)
        {
            using (_operations.EnterCascadeRebuild())
            {
                using (_operations.EnterUndoSuppression())
                {
                    _operations.SetXChannels(totalX);
                    _operations.SetYChannels(maxY);
                }
            }
        }
    }
}
