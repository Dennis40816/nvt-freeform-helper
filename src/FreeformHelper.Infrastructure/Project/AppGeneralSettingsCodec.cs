// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;

namespace FreeformHelper.Infrastructure.Project;

/// <summary>Recognizes app settings documents and converts legacy preferences without performing I/O.</summary>
public static class AppGeneralSettingsCodec
{
    /// <summary>Reads current app preferences or extracts view and import preferences from a legacy UI snapshot.</summary>
    /// <param name="json">JSON text. Null, whitespace, or the JSON null value returns null.</param>
    /// <param name="jsonOptions">Options passed to the JSON deserializer.</param>
    /// <returns>The preferences with missing sections replaced by defaults, or null when no document is present.</returns>
    /// <exception cref="JsonException">The text is invalid JSON or cannot be read as a settings document.</exception>
    public static AppGeneralSettingsDocument? ParseDocument(string? json, JsonSerializerOptions jsonOptions)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        AppGeneralSettingsDocument? document;
        if (LooksLikeWhitelistShape(json))
        {
            document = JsonSerializer.Deserialize<AppGeneralSettingsDocument>(json, jsonOptions);
        }
        else
        {
            var legacy = JsonSerializer.Deserialize<LegacyAppGeneralSettingsDocument>(json, jsonOptions);
            if (legacy is null)
            {
                return null;
            }

            document = new AppGeneralSettingsDocument
            {
                SavedAtUtc = legacy.SavedAtUtc,
                View = legacy.UiSnapshot?.View ?? new UiViewSnapshot(),
                Import = legacy.UiSnapshot?.Import ?? new UiImportSnapshot(),
                Behavior = new AppGeneralBehaviorSettings()
            };
        }

        if (document is null)
        {
            return null;
        }

        document.View ??= new UiViewSnapshot();
        document.Import ??= new UiImportSnapshot();
        document.Behavior ??= new AppGeneralBehaviorSettings();
        return document;
    }

    /// <summary>Copies view preferences through the serializer, so a new property needs no copy line.</summary>
    /// <param name="view">The view preferences to copy.</param>
    /// <param name="jsonOptions">Options passed to the JSON serializer.</param>
    /// <returns>A copy that shares no object with <paramref name="view"/>.</returns>
    public static UiViewSnapshot CopyView(UiViewSnapshot view, JsonSerializerOptions jsonOptions)
    {
        ArgumentNullException.ThrowIfNull(view);
        return JsonSerializer.Deserialize<UiViewSnapshot>(JsonSerializer.Serialize(view, jsonOptions), jsonOptions)!;
    }

    private static bool LooksLikeWhitelistShape(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            return doc.RootElement.TryGetProperty("View", out _) ||
                   doc.RootElement.TryGetProperty("Import", out _) ||
                   doc.RootElement.TryGetProperty("Behavior", out _);
        }
        catch (JsonException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
