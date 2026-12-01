// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Services;

/// <summary>Composes export filter text from plain field values while preserving an existing query.</summary>
public static class NotchExportFilterQueryComposer
{
    public static string Build(
        string? ic,
        string? diff,
        string? regular,
        string? cad,
        string? anchor,
        string? status,
        string? fuzzyText,
        string initialQuery)
    {
        var segments = new List<string>();
        Append(segments, "ic", ic);
        Append(segments, "diff", diff);
        Append(segments, "reg", regular);
        Append(segments, "cad", cad);
        Append(segments, "a", anchor);

        var normalized = status switch
        {
            "Linked" => "linked",
            "No-op" => "noop",
            "No CAD" => "nocad",
            "Legacy" => "legacy",
            _ => string.Empty,
        };

        if (!string.IsNullOrWhiteSpace(normalized))
        {
            segments.Add($"status={normalized}");
        }

        var fuzzy = fuzzyText?.Trim();
        if (!string.IsNullOrWhiteSpace(fuzzy))
        {
            var isInitialQuery = string.Equals(fuzzy, initialQuery.Trim(), StringComparison.Ordinal);
            segments.Add(NeedsQuote(fuzzy) && !isInitialQuery ? $"\"{fuzzy}\"" : fuzzy);
        }

        return string.Join(' ', segments);
    }

    private static void Append(List<string> segments, string key, string? value)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        segments.Add($"{key}={text}");
    }

    private static bool NeedsQuote(string text)
    {
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                return true;
            }
        }

        return false;
    }
}
