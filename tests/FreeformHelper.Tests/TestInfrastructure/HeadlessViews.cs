// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;

namespace FreeformHelper.Tests.TestInfrastructure;

/// <summary>Reads and closes what a headless view test shows.</summary>
internal static class HeadlessViews
{
    /// <summary>The tooltip as text, or null when the control has no text tooltip.</summary>
    public static string? TipText(Control control) => ToolTip.GetTip(control) switch
    {
        string text => text,
        TextBlock block => block.Text,
        _ => null,
    };

    /// <summary>Closes the window and every window it owns, the owned ones first.</summary>
    public static void CloseWindows(Window window)
    {
        foreach (var child in window.OwnedWindows.ToArray())
        {
            CloseWindows(child);
        }

        window.Close();
    }
}
