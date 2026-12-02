// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Infrastructure.Project;

/// <summary>View, import, and load preferences saved across projects and app runs.</summary>
public sealed class AppGeneralSettingsDocument
{
    /// <summary>The schema tag written when app preferences are saved.</summary>
    public const int CurrentSchemaVersion = 2;

    /// <summary>The stored format tag. The parser recognizes the document shape from its property names.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    /// <summary>The UTC save timestamp, refreshed by the app settings store before writing.</summary>
    public DateTimeOffset SavedAtUtc { get; set; } = TimeProvider.System.GetUtcNow();
    /// <summary>
    /// Display preferences applied at startup and, when enabled, after project load.
    /// The parser replaces a null section with default view settings.
    /// </summary>
    public UiViewSnapshot View { get; set; } = new();
    /// <summary>
    /// Import preferences applied at startup, including polyline options and log level.
    /// The parser replaces a null section with default import settings.
    /// </summary>
    public UiImportSnapshot Import { get; set; } = new();
    /// <summary>Project-load preference rules. The parser replaces a null section with the default rules.</summary>
    public AppGeneralBehaviorSettings Behavior { get; set; } = new();
}

/// <summary>Controls whether saved app display preferences are reapplied when a project is loaded.</summary>
public sealed class AppGeneralBehaviorSettings
{
    /// <summary>
    /// True reapplies app display preferences after the project's view settings are loaded.
    /// False keeps the project's view settings. The default is true.
    /// </summary>
    public bool ApplyVisualPreferencesOnProjectLoad { get; set; } = true;
}

internal sealed class LegacyAppGeneralSettingsDocument
{
    public DateTimeOffset SavedAtUtc { get; set; } = TimeProvider.System.GetUtcNow();
    public ProjectUiSnapshot UiSnapshot { get; set; } = new();
}
