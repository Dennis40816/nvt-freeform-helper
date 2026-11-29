// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.ViewModels.Settings;

/// <summary>Captures normalized opening values through the fixed settings binding map.</summary>
internal sealed class SettingsDraftSnapshot
{
    private readonly Binding[] _bindings;

    internal SettingsDraftSnapshot(SettingsWindowViewModel draft) => _bindings = SettingsDraftBindings.Capture(draft);

    internal bool IsDirty(string name) => _bindings.Any(binding =>
        (binding.Name == name || binding.DraftName == name) && binding.IsDirty());

    internal IReadOnlyList<Change> PrepareApply(FreeformHelperViewModel owner) => _bindings
        .Select(binding => binding.Prepare(owner)).OfType<Change>().ToArray();

    internal sealed record Binding(
        string Name, string DraftName, Func<bool> IsDirty, Func<FreeformHelperViewModel, Change?> Prepare);

    internal sealed record Change(string Name, Action Apply, bool IsPixel = false);
}
