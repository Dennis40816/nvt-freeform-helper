// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using FreeformHelper.UI.Interaction;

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

    /// <summary>
    /// The same sequence for a value held inside another object, such as a record.
    /// <paramref name="beforeChanging"/> runs while the old value is still in place.
    /// </summary>
    internal static void Set<T>(T current, T value, Action<T> write, string name,
        Action<string> changing, Action<string> changed,
        Action<T>? beforeChanging = null, Action<T>? written = null)
    {
        if (EqualityComparer<T>.Default.Equals(current, value))
        {
            return;
        }

        beforeChanging?.Invoke(value);
        changing(name);
        write(value);
        written?.Invoke(value);
        changed(name);
    }

    /// <summary>The record sequence for an owner that notifies through the shell.</summary>
    internal static void SetStored<T>(this MatchingWorkspaceNotifications notifications,
        T current, T value, Action<T> write,
        Action<T>? beforeChanging = null, Action<T>? written = null, [CallerMemberName] string property = "") =>
        Set(current, value, write, property, notifications.Changing, notifications.Changed, beforeChanging, written);

    /// <summary>
    /// Records an undo step that writes <paramref name="previous"/> back. Call it before the write.
    /// </summary>
    internal static void PushRestore<TOwner, T>(this Action<Action, string> pushUndo,
        TOwner owner, T previous, Action<TOwner, T> restore, string label) =>
        pushUndo(() => restore(owner, previous), label);

    /// <summary>The same sequence for a callback that takes the written value.</summary>
    internal static void Set<T>(ref T field, T value, string name,
        Action<string> changing, Action<string> changed, Action<T>? written) =>
        Set(ref field, value, name, changing, changed, written is null ? null : (Action)(() => written(value)));
}
