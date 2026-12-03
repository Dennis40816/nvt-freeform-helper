// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Resolves regular grid sources and their validation and alignment rules.</summary>
public static class GridSourceRules
{
    /// <summary>Selects visible pads on the requested layer, ignoring name case. Rejects missing CAD, blank layers, empty selections or a pad count different from X times Y.</summary>
    public static GridSourceSelection SelectDxfLayer(
        CadPadSet? cad,
        string? layerName,
        IReadOnlySet<int> hiddenCadPadIds,
        GridSettings settings)
    {
        var source = ValidateDxfLayer(cad, layerName, hiddenCadPadIds,
            settings.XChannels, settings.YChannels, settings.CascadeNum);
        return source.State switch
        {
            DxfRegularSourceState.MissingDxf => new(null, GridAlignmentMode.FromPanelAa,
                "DXF not loaded; unable to use DXF layer regular source.",
                "Load DXF first.\nThen select a regular source layer.", null),
            DxfRegularSourceState.MissingLayer => new(null, GridAlignmentMode.FromPanelAa,
                "Select a regular source layer.", "Select a DXF layer for regular source.", null),
            DxfRegularSourceState.NoVisiblePads => new(null, GridAlignmentMode.FromPanelAa,
                "Selected regular source layer has no visible pads.", "Selected regular layer has no pads.", null),
            DxfRegularSourceState.CountMismatch => new(null, GridAlignmentMode.FromPanelAa,
                $"DXF regular source mismatch. {source.MismatchHint}",
                $"Regular source count mismatch.\n{source.MismatchHint}", source.MismatchHint),
            _ => new(new CadPadSet(source.Pads!), GridAlignmentMode.FromPanelAa, "Ready.", null, null),
        };
    }

    public static DxfRegularSourceValidation ValidateDxfLayer(
        CadPadSet? cad, string? layerName, IReadOnlySet<int> hiddenCadPadIds, int x, int y, int cascade)
    {
        if (cad is null)
        {
            return new(DxfRegularSourceState.MissingDxf, null, null);
        }

        if (string.IsNullOrWhiteSpace(layerName))
        {
            return new(DxfRegularSourceState.MissingLayer, null, null);
        }

        var layerPads = cad.Pads
            .Where(p => !hiddenCadPadIds.Contains(p.Id))
            .Where(p => string.Equals(p.Layer, layerName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (layerPads.Count == 0)
        {
            return new(DxfRegularSourceState.NoVisiblePads, null, null);
        }

        return layerPads.Count == x * y
            ? new(DxfRegularSourceState.Ready, layerPads, null)
            : new(DxfRegularSourceState.CountMismatch, null, BuildDxfRegularSourceMismatchHint(layerPads.Count, x, y, cascade));
    }

    /// <summary>Resolves generated-grid alignment and readiness. Missing CAD falls back to panel bounds; an empty CAD set blocks CAD-bounds alignment.</summary>
    public static GridSourceSelection SelectGeneratedGrid(CadPadSet? cad, GridAlignmentMode alignmentMode)
    {
        if (alignmentMode == GridAlignmentMode.FromCadBounds && cad is not null && cad.Pads.Count == 0)
        {
            return new(cad, alignmentMode,
                "No visible DXF pads (all layers off).", "No visible DXF pads.\nTurn on a layer.", null);
        }

        if (alignmentMode == GridAlignmentMode.FromCadBounds && cad is null)
        {
            return new(null, GridAlignmentMode.FromPanelAa,
                "Ready (DXF not loaded; using panel AA alignment).", null, null);
        }

        return new(cad, alignmentMode, "Ready.", null, null);
    }

    /// <summary>Builds a count-mismatch hint with exact X/Y factor suggestions and cascade column guidance.</summary>
    public static string BuildDxfRegularSourceMismatchHint(int padCount, int x, int y, int cascade)
    {
        var expected = x * y;
        var hints = new List<string>
        {
            $"Regular layer pads={padCount}, current X*Y={x}*{y}={expected}.",
        };

        int? keepYSuggestedX = null;
        if (y > 0 && padCount % y == 0)
        {
            keepYSuggestedX = padCount / y;
            hints.Add($"Keep Y={y} -> set X={keepYSuggestedX.Value}.");
        }

        int? keepXSuggestedY = null;
        if (x > 0 && padCount % x == 0)
        {
            keepXSuggestedY = padCount / x;
            hints.Add($"Keep X={x} -> set Y={keepXSuggestedY.Value}.");
        }

        var (bestX, bestY) = FindClosestFactorPair(padCount, x, y);
        if (keepYSuggestedX != bestX || keepXSuggestedY != bestY)
        {
            hints.Add($"Closest exact pair: X={bestX}, Y={bestY}.");
        }

        var hintXForCascade = keepYSuggestedX ?? bestX;
        if (cascade > hintXForCascade)
        {
            hints.Add($"Cascade={cascade} exceeds suggested X={hintXForCascade}; set Cascade <= {hintXForCascade}.");
        }
        else if (cascade > 1)
        {
            var perIc = SplitPerIcColumns(hintXForCascade, cascade);
            hints.Add($"With Cascade={cascade}, suggested per-IC X: {string.Join("/", perIc)}.");
        }

        return string.Join(" ", hints);
    }

    private static (int X, int Y) FindClosestFactorPair(int product, int preferX, int preferY)
    {
        if (product <= 0)
        {
            return (Math.Max(1, preferX), Math.Max(1, preferY));
        }

        var bestX = product;
        var bestY = 1;
        var bestDistance = int.MaxValue;
        var bestAspectDistance = double.MaxValue;
        var targetAspect = preferY > 0 ? (double)preferX / preferY : 1.0;

        for (var d = 1; d * d <= product; d++)
        {
            if (product % d != 0)
            {
                continue;
            }

            var candidates = new[]
            {
                (X: product / d, Y: d),
                (X: d, Y: product / d),
            };

            foreach (var candidate in candidates)
            {
                var distance = Math.Abs(candidate.X - preferX) + Math.Abs(candidate.Y - preferY);
                var aspect = candidate.Y > 0 ? (double)candidate.X / candidate.Y : double.MaxValue;
                var aspectDistance = Math.Abs(aspect - targetAspect);
                if (distance < bestDistance ||
                    (distance == bestDistance && aspectDistance < bestAspectDistance))
                {
                    bestDistance = distance;
                    bestAspectDistance = aspectDistance;
                    bestX = candidate.X;
                    bestY = candidate.Y;
                }
            }
        }

        return (bestX, bestY);
    }

    private static List<int> SplitPerIcColumns(int totalX, int cascade)
    {
        var safeCascade = Math.Clamp(cascade, 1, Math.Max(1, totalX));
        var baseCols = totalX / safeCascade;
        var remainder = totalX % safeCascade;
        var result = new List<int>(safeCascade);
        for (var ic = 0; ic < safeCascade; ic++)
        {
            result.Add(baseCols + (ic < remainder ? 1 : 0));
        }

        return result;
    }
}

/// <summary>The selected source and messages, resolved before the UI logs and builds the grid.</summary>
public sealed record GridSourceSelection(
    CadPadSet? Cad,
    GridAlignmentMode AlignmentMode,
    string StatusText,
    string? CanvasHint,
    string? DxfRegularSourceHint);

/// <summary>The outcome of the DXF regular source checks, in the order they are made.</summary>
public enum DxfRegularSourceState
{
    MissingDxf,
    MissingLayer,
    NoVisiblePads,
    CountMismatch,
    Ready,
}

/// <summary>The facts both callers turn into their own messages. Pads are set only when ready.</summary>
public sealed record DxfRegularSourceValidation(DxfRegularSourceState State, IReadOnlyList<CadPad>? Pads, string? MismatchHint);
