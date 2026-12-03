using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Identifies the bounds source and any reason for falling back to the regular grid.</summary>
public enum CoordinatePlannerActiveAreaSourceKind
{
    /// <summary>Uses the regular grid because no layer was requested.</summary>
    RegularGridBounds,
    /// <summary>Uses the union of bounds of pads on the requested layer.</summary>
    LayerBounds,
    /// <summary>Uses the grid because the visible layer has no matching CAD pads.</summary>
    LayerBoundsFallbackNoCadPads,
    /// <summary>Uses the grid because the requested layer was not found.</summary>
    LayerBoundsFallbackLayerMissing,
}

/// <summary>Resolved world bounds and the reason shown in the coordinate planner.</summary>
/// <param name="Bounds">The selected bounds in world coordinates.</param>
/// <param name="SourceKind">The bounds source or fallback reason.</param>
/// <param name="SourceText">The readable source description for the planner.</param>
/// <param name="RequestedLayerName">The trimmed requested layer, or null when no layer was requested.</param>
/// <param name="ResolvedLayerName">The matched layer name, or null when no layer was resolved.</param>
public sealed record CoordinatePlannerActiveAreaResolution(
    Rect2 Bounds,
    CoordinatePlannerActiveAreaSourceKind SourceKind,
    string SourceText,
    string? RequestedLayerName,
    string? ResolvedLayerName);

/// <summary>Resolves the active area and its displayed source description.</summary>
public static class CoordinatePlannerActiveAreaResolver
{
    private const string DefaultActiveAreaLayerName = "AA.drawing";

    /// <summary>Uses grid bounds for a null or blank request, otherwise exact layer-name pad matches. Missing pads or layers fall back to grid bounds with a reason.</summary>
    public static CoordinatePlannerActiveAreaResolution Resolve(
        RegularGrid grid,
        IReadOnlyList<CadPad> cadPads,
        IReadOnlyList<string> visibleLayerNames,
        string? requestedLayerName)
    {
        var normalizedLayerName = requestedLayerName?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedLayerName))
        {
            return new CoordinatePlannerActiveAreaResolution(
                grid.Bounds,
                CoordinatePlannerActiveAreaSourceKind.RegularGridBounds,
                "AA outline: regular grid bounds",
                RequestedLayerName: null,
                ResolvedLayerName: null);
        }

        var matchingPads = cadPads
            .Where(pad => string.Equals(pad.Layer, normalizedLayerName, StringComparison.Ordinal))
            .ToArray();
        if (matchingPads.Length > 0)
        {
            return new CoordinatePlannerActiveAreaResolution(
                matchingPads.Select(static pad => pad.Bounds).Aggregate(Rect2.Union),
                CoordinatePlannerActiveAreaSourceKind.LayerBounds,
                $"AA outline: layer {normalizedLayerName}",
                RequestedLayerName: normalizedLayerName,
                ResolvedLayerName: normalizedLayerName);
        }

        var resolvedLayerName = visibleLayerNames.FirstOrDefault(layerName =>
            string.Equals(layerName, normalizedLayerName, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(resolvedLayerName))
        {
            return new CoordinatePlannerActiveAreaResolution(
                grid.Bounds,
                CoordinatePlannerActiveAreaSourceKind.LayerBoundsFallbackNoCadPads,
                $"AA outline: regular grid bounds (selected layer {normalizedLayerName} has no CAD pads)",
                RequestedLayerName: normalizedLayerName,
                ResolvedLayerName: resolvedLayerName);
        }

        return new CoordinatePlannerActiveAreaResolution(
            grid.Bounds,
            CoordinatePlannerActiveAreaSourceKind.LayerBoundsFallbackLayerMissing,
            $"AA outline: regular grid bounds (selected layer {normalizedLayerName} not found)",
            RequestedLayerName: normalizedLayerName,
            ResolvedLayerName: null);
    }

    /// <summary>Returns a case-insensitive preferred layer match, otherwise the built-in active-area layer match. Returns null if neither exists or the list is empty.</summary>
    public static string? ResolvePreferredLayerName(
        IReadOnlyCollection<string> layerNames,
        string? preferredLayerName)
    {
        ArgumentNullException.ThrowIfNull(layerNames);
        if (layerNames.Count == 0)
        {
            return null;
        }

        var normalizedPreferred = preferredLayerName?.Trim();
        if (!string.IsNullOrWhiteSpace(normalizedPreferred))
        {
            var preferredMatch = layerNames.FirstOrDefault(layerName =>
                string.Equals(layerName, normalizedPreferred, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(preferredMatch))
            {
                return preferredMatch;
            }
        }

        return layerNames.FirstOrDefault(layerName =>
            string.Equals(layerName, DefaultActiveAreaLayerName, StringComparison.OrdinalIgnoreCase));
    }
}
