// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Decides which project overrides and embedded sources survive a save, without disk access.</summary>
public static class ProjectOverrideSavePolicy
{
    /// <summary>Returns null to leave saved overrides untouched when no grid exists.</summary>
    public static Dictionary<int, FreeformType>? CaptureFreeformOverrides(
        IReadOnlyList<RegularPad>? pads, IReadOnlyDictionary<int, FreeformType> previous)
    {
        if (pads is null)
        {
            return null;
        }

        var freeform = new Dictionary<int, FreeformType>();
        foreach (var pad in pads)
        {
            if (pad.Freeform != FreeformType.None ||
                (previous.TryGetValue(pad.Index, out var type) && type == FreeformType.None))
            {
                freeform[pad.Index] = pad.Freeform;
            }
        }

        return freeform;
    }

    /// <summary>Plans DXF retention; unavailable DXF data always produces a warning.</summary>
    public static (bool ReadSource, byte[]? Content, string? Name, string? Warning) PlanDxfEmbedding(
        bool? embed, bool sourceAvailable, byte[]? content, string? name)
    {
        if (embed is null)
        {
            return (false, content, name, null);
        }
        if (!embed.Value)
        {
            return (false, null, null, null);
        }
        if (sourceAvailable)
        {
            return (true, null, null, null);
        }
        if (content is not null)
        {
            return (false, content, name ?? "embedded.dxf", null);
        }

        return (false, content, name, "Embed DXF skipped: source file not available.");
    }

    /// <summary>Plans mask retention; an absent mask path needs no missing-source warning.</summary>
    public static (bool ReadSource, byte[]? Content, string? Name, string? Warning) PlanRegularVisibilityMaskEmbedding(
        bool? embed, bool sourceAvailable, string? sourcePath, byte[]? content, string? name)
    {
        if (embed is null)
        {
            return (false, content, name, null);
        }
        if (!embed.Value)
        {
            return (false, null, null, null);
        }
        if (sourceAvailable)
        {
            return (true, null, null, null);
        }
        if (content is not null)
        {
            return (false, content, name ?? "SeeRegular.csv", null);
        }

        return (false, content, name, string.IsNullOrWhiteSpace(sourcePath)
            ? null
            : "Embed SeeRegular mask skipped: source file not available.");
    }

    /// <summary>Joins nonblank warnings with spaces. Returns null when every warning is null, empty or whitespace.</summary>
    public static string? CombineWarnings(params string?[] warnings)
    {
        var activeWarnings = warnings
            .Where(static warning => !string.IsNullOrWhiteSpace(warning))
            .ToArray();
        return activeWarnings.Length == 0
            ? null
            : string.Join(" ", activeWarnings);
    }
}
