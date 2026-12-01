// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Infrastructure.Project;

public sealed class AppGeneralSettingsDocument
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public DateTimeOffset SavedAtUtc { get; set; } = TimeProvider.System.GetUtcNow();
    public UiViewSnapshot View { get; set; } = new();
    public UiImportSnapshot Import { get; set; } = new();
    public AppGeneralBehaviorSettings Behavior { get; set; } = new();
}

public sealed class AppGeneralBehaviorSettings
{
    public bool ApplyVisualPreferencesOnProjectLoad { get; set; } = true;
}

internal sealed class LegacyAppGeneralSettingsDocument
{
    public DateTimeOffset SavedAtUtc { get; set; } = TimeProvider.System.GetUtcNow();
    public ProjectUiSnapshot UiSnapshot { get; set; } = new();
}
