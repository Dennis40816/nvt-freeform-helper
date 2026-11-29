// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.ViewModels.Settings;

/// <summary>Merges changed channel leaves by IC and axis before the existing cascade rebuild derives totals.</summary>
internal static class SettingsDraftCascade
{
    // The channel counts of one IC, compared by value between the opening, edited and live layouts.
    private readonly record struct ChannelRow(int IcIndex, int XChannels, int YChannels);

    internal static SettingsDraftSnapshot.Binding Bind(SettingsWindowViewModel draft)
    {
        var opening = ReadDraft(draft);
        var openingCount = draft.CascadeNum;
        const string Name = nameof(FreeformHelperViewModel.CascadeIcSettings);
        return new(Name, Name, () => !opening.SequenceEqual(ReadDraft(draft)), owner =>
        {
            var edited = ReadDraft(draft);
            if (opening.SequenceEqual(edited)) return null;
            var count = draft.CascadeNum != openingCount ? draft.CascadeNum : owner.CascadeNum;
            var live = owner.CascadeIcSettings.Select(static row => new ChannelRow(
                row.IcIndex, Channel(row.XChannels), Channel(row.YChannels))).OrderBy(static row => row.IcIndex).ToArray();
            var merged = Merge(opening, edited, live, SettingsGridDraftOwner.ClampPositiveInt(count));
            if (live.SequenceEqual(merged)) return null;
            return new SettingsDraftSnapshot.Change(Name, () => owner.ReplaceSettingsDraftChannels(
                merged.Select(static row => row.XChannels).ToArray(),
                merged.Select(static row => row.YChannels).ToArray()));
        });
    }

    private static ChannelRow[] ReadDraft(SettingsWindowViewModel draft) => draft.CascadeIcSettings
        .Select(static row => new ChannelRow(row.IcIndex, Channel(row.XChannels), Channel(row.YChannels)))
        .OrderBy(static row => row.IcIndex).ToArray();

    private static int Channel(decimal value) => Math.Max(1, (int)Math.Round(value));

    private static ChannelRow[] Merge(ChannelRow[] opening, ChannelRow[] edited, ChannelRow[] live, int count)
    {
        var rows = new ChannelRow[count];
        for (var index = 0; index < count; index++)
        {
            var ic = index + 1;
            var before = opening.FirstOrDefault(row => row.IcIndex == ic);
            var after = edited.FirstOrDefault(row => row.IcIndex == ic);
            var current = live.FirstOrDefault(row => row.IcIndex == ic);
            // Count expansion repeats the final live row, as CascadeIcLayoutService does.
            if (current.IcIndex == 0) current = live.Length > 0 ? live[^1] : new(ic, 1, 1);
            rows[index] = new(ic,
                after.IcIndex != 0 && after.XChannels != before.XChannels ? after.XChannels : current.XChannels,
                after.IcIndex != 0 && after.YChannels != before.YChannels ? after.YChannels : current.YChannels);
        }
        return rows;
    }
}
