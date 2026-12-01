// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.ViewModels.Settings;

/// <summary>Merges changed channel leaves by IC and axis before the existing cascade rebuild derives totals.</summary>
internal static class SettingsDraftCascade
{
    internal static SettingsDraftSnapshot.Binding Capture(SettingsWindowViewModel draft)
    {
        var opening = ReadDraft(draft);
        var openingCount = draft.CascadeNum;
        const string Name = nameof(FreeformHelperViewModel.CascadeIcSettings);
        return new(Name, Name, () => !opening.SequenceEqual(ReadDraft(draft)), owner =>
        {
            var edited = ReadDraft(draft);
            if (opening.SequenceEqual(edited)) return null;
            var count = draft.CascadeNum != openingCount ? draft.CascadeNum : owner.CascadeNum;
            var live = owner.CascadeIcSettings.Select(static row => new SettingsDraftChannelRow(
                row.IcIndex, Channel(row.XChannels), Channel(row.YChannels))).OrderBy(static row => row.IcIndex).ToArray();
            var merged = SettingsDraftCascadeMerge.Merge(opening, edited, live, SettingsGridDraftOwner.ClampPositiveInt(count));
            if (live.SequenceEqual(merged)) return null;
            return new SettingsDraftSnapshot.Change(Name, () => owner.ReplaceSettingsDraftChannels(
                merged.Select(static row => row.XChannels).ToArray(),
                merged.Select(static row => row.YChannels).ToArray()));
        });
    }

    private static SettingsDraftChannelRow[] ReadDraft(SettingsWindowViewModel draft) => draft.CascadeIcSettings
        .Select(static row => new SettingsDraftChannelRow(row.IcIndex, Channel(row.XChannels), Channel(row.YChannels)))
        .OrderBy(static row => row.IcIndex).ToArray();

    private static int Channel(decimal value) => Math.Max(1, (int)Math.Round(value));

}
