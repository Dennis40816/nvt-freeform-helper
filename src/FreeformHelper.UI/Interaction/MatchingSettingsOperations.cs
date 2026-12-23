// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.Interaction;

/// <summary>Connects matching settings to shared undo and the retained coordinate hook.</summary>
internal readonly record struct MatchingSettingsOperations(
    Action<Action, string> PushUndo,
    Action<string> CoordinatePreferredAaOutlineLayerNameChanged)
{
    // Called before the write, so <paramref name="previous"/> is the value the undo step restores.
    internal void PushRestore<TOwner, T>(TOwner owner, T previous, Action<TOwner, T> restore, string label) =>
        PushUndo(() => restore(owner, previous), label);
}
