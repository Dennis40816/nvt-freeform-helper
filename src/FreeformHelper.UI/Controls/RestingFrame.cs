// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;

namespace FreeformHelper.UI.Controls;

/// <summary>Lets one style give a button Core's <c>floating</c> class, which keeps its frame at rest.</summary>
public static class RestingFrame
{
    public static readonly AttachedProperty<bool> IsKeptProperty =
        AvaloniaProperty.RegisterAttached<Button, bool>("IsKept", typeof(RestingFrame));

    static RestingFrame() => IsKeptProperty.Changed.AddClassHandler<Button>(
        static (button, e) => button.Classes.Set("floating", e.NewValue is true));
}
