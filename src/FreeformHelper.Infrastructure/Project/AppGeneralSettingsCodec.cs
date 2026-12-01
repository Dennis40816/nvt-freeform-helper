// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;

namespace FreeformHelper.Infrastructure.Project;

/// <summary>Recognizes app settings documents and converts legacy preferences without performing I/O.</summary>
public static class AppGeneralSettingsCodec
{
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
