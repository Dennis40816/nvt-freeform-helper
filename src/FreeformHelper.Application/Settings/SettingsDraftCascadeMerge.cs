// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Settings;

/// <summary>Normalized channel counts for one IC in a settings draft or live layout.</summary>
public readonly record struct SettingsDraftChannelRow(int IcIndex, int XChannels, int YChannels);

/// <summary>Merges only edited IC/axis leaves into the current channel layout.</summary>
public static class SettingsDraftCascadeMerge
{
    /// <summary>Preserves live leaves, with draft changes winning conflicts and expansion repeating the last live row.</summary>
    public static SettingsDraftChannelRow[] Merge(
        SettingsDraftChannelRow[] opening, SettingsDraftChannelRow[] edited, SettingsDraftChannelRow[] live, int count)
    {
        ArgumentNullException.ThrowIfNull(opening);
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(live);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var rows = new SettingsDraftChannelRow[count];
        for (var index = 0; index < count; index++)
        {
            var ic = index + 1;
            var before = opening.FirstOrDefault(row => row.IcIndex == ic);
            var after = edited.FirstOrDefault(row => row.IcIndex == ic);
            var current = live.FirstOrDefault(row => row.IcIndex == ic);
            if (current.IcIndex == 0) current = live.Length > 0 ? live[^1] : new(ic, 1, 1);
            rows[index] = new(ic,
                after.IcIndex != 0 && after.XChannels != before.XChannels ? after.XChannels : current.XChannels,
                after.IcIndex != 0 && after.YChannels != before.YChannels ? after.YChannels : current.YChannels);
        }
        return rows;
    }
}
