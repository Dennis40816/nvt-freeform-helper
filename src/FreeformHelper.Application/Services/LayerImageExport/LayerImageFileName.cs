// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;

namespace FreeformHelper.Application.Services;

/// <summary>Applies the shared file name rule for layer image suggestions and suffixes.</summary>
public static class LayerImageFileName
{
    private static readonly char[] _invalidFileNameChars = Path.GetInvalidFileNameChars();

    /// <summary>Collapses whitespace runs and replaces invalid characters; suffixes can retain blank tokens.</summary>
    public static string SanitizeToken(string input, bool useBlankFallback = true)
    {
        if (useBlankFallback && string.IsNullOrWhiteSpace(input))
        {
            return "layer";
        }

        var builder = new StringBuilder(input.Length);
        bool inWhitespace = false;
        foreach (char ch in input)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!inWhitespace)
                {
                    builder.Append('_');
                }

                inWhitespace = true;
            }
            else
            {
                builder.Append(_invalidFileNameChars.Contains(ch) ? '_' : ch);
                inWhitespace = false;
            }
        }

        return builder.ToString();
    }
}
