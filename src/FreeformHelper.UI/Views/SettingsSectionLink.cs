using Avalonia.Controls;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Views;

internal static class SettingsSectionLink
{
    public static void Raise(object owner, object? sender, EventHandler<OpenSettingsRequestedEventArgs>? requested)
    {
        var section = sender is Control control ? ParseSection(control.Tag) : null;
        requested?.Invoke(owner, new OpenSettingsRequestedEventArgs(section));
    }

    private static SettingsWindowSection? ParseSection(object? tag)
    {
        if (tag is not string raw || string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return Enum.TryParse<SettingsWindowSection>(raw, ignoreCase: true, out var section)
            ? section
            : null;
    }
}
