using Avalonia;
using Avalonia.Controls;

namespace FreeformHelper.UI.Controls;

/// <summary>
/// The open/close and size rules of the view menu popup of the workspace header.
/// </summary>
internal static class WorkspaceHeaderPopupPolicy
{
    /// <summary>
    /// The popup stays open while it is pinned or while the pointer is over the button or over the popup.
    /// </summary>
    public static bool ShouldBeOpen(bool pinned, bool buttonHovered, bool popupHovered)
    {
        return pinned || buttonHovered || popupHovered;
    }

    /// <summary>
    /// The largest size the popup may take. It leaves a margin to the window and never goes below a usable minimum.
    /// The minimum and the margin are theme tokens.
    /// </summary>
    public static Size MaxSize(Size windowSize, Control resourceOwner)
    {
        var margin = Token(resourceOwner, "WorkspaceHeaderPopupWindowMargin");
        return new Size(
            Math.Max(Token(resourceOwner, "WorkspaceHeaderPopupBoundsMinWidth"), windowSize.Width - margin),
            Math.Max(Token(resourceOwner, "WorkspaceHeaderPopupBoundsMinHeight"), windowSize.Height - margin));
    }

    private static double Token(Control owner, string key)
    {
        return owner.TryFindResource(key, owner.ActualThemeVariant, out var value) && value is double number
            ? number
            : throw new InvalidOperationException($"The double resource '{key}' is missing.");
    }
}
