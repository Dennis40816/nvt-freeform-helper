// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Services;

/// <summary>Composes export filter text from plain field values while preserving an existing query.</summary>
public static class NotchExportFilterQueryComposer
{
    /// <summary>Joins the filter fields into one query. Each value is trimmed, and a null or blank value is left out.</summary>
    /// <param name="ic">The value of the <c>ic=</c> term.</param>
    /// <param name="diff">The value of the <c>diff=</c> term.</param>
    /// <param name="regular">The value of the <c>reg=</c> term.</param>
    /// <param name="cad">The value of the <c>cad=</c> term.</param>
    /// <param name="anchor">The value of the <c>a=</c> term.</param>
    /// <param name="status">
    /// The status label: <c>Linked</c>, <c>No-op</c>, <c>No CAD</c> or <c>Legacy</c>, case-sensitive. Any other value
    /// adds no <c>status=</c> term.
    /// </param>
    /// <param name="fuzzyText">
    /// The free text, added last. Text with white space is put in double quotes unless it equals the initial query.
    /// </param>
    /// <param name="initialQuery">The query that the free text field started with; may be empty.</param>
    /// <returns>The terms separated by single spaces, or an empty string when there are none.</returns>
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
