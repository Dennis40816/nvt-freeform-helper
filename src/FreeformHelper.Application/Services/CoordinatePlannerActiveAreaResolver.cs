using FreeformHelper.Application.CadEditing;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public enum CoordinatePlannerActiveAreaSourceKind
{
    RegularGridBounds,
    LayerBounds,
    LayerBoundsFallbackNoCadPads,
    LayerBoundsFallbackLayerMissing,
}

public sealed record CoordinatePlannerActiveAreaResolution(
    Rect2 Bounds,
    CoordinatePlannerActiveAreaSourceKind SourceKind,
    string SourceText,
    string? RequestedLayerName,
    string? ResolvedLayerName);

public static class CoordinatePlannerActiveAreaResolver
{
    private const string DefaultActiveAreaLayerName = "AA.drawing";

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

    public static string? ResolvePreferredLayerName(
        IReadOnlyCollection<string> layerNames,
        string? preferredLayerName,
        IReadOnlyDictionary<string, string>? renames = null)
    {
        ArgumentNullException.ThrowIfNull(layerNames);
        if (layerNames.Count == 0)
        {
            return null;
        }

        var normalizedPreferred = preferredLayerName?.Trim();
        if (!string.IsNullOrWhiteSpace(normalizedPreferred))
        {
            var preferred = DxfEditRules.ProjectLayerName(renames, normalizedPreferred);
            var preferredMatch = layerNames.FirstOrDefault(layerName =>
                string.Equals(layerName, preferred, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(preferredMatch))
            {
                return preferredMatch;
            }
        }

        var fallback = DxfEditRules.ProjectLayerName(renames, DefaultActiveAreaLayerName);
        return layerNames.FirstOrDefault(layerName => string.Equals(layerName, fallback, StringComparison.OrdinalIgnoreCase));
    }
}
