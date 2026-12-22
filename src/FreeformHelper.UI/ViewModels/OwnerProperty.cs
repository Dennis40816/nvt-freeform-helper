// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.ViewModels;

/// <summary>The write and notify sequence shared by the state owners.</summary>
internal static class OwnerProperty
{
    /// <summary>
    /// Writes a new value between its two notifications and runs <paramref name="written"/> before the second one.
    /// An equal value does nothing.
    /// </summary>
    internal static void Set<T>(ref T field, T value, string name,
        Action<string> changing, Action<string> changed, Action? written)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        changing(name);
        field = value;
        written?.Invoke();
        changed(name);
    }

    /// <summary>The same sequence for a callback that takes the written value.</summary>
    internal static void Set<T>(ref T field, T value, string name,
        Action<string> changing, Action<string> changed, Action<T>? written) =>
        Set(ref field, value, name, changing, changed, written is null ? null : (Action)(() => written(value)));
}
