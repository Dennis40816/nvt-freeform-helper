using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Computes layer filter results for CAD pads based on layer selections.
/// </summary>
public static class LayerFilterUseCase
{
    /// <summary>Returns distinct layer names sorted without regard to case. Null CAD yields an empty list.</summary>
    public static IReadOnlyList<string> GetLayerNames(CadPadSet cad)
    {
        if (cad is null)
        {
            return Array.Empty<string>();
        }

        return cad.Pads
            .Select(p => p.Layer)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Returns pads on selected layers without regard to case. Empty selections allow all pads; a nonempty list with none selected allows no pads.</summary>
    public static LayerFilterResult Filter(CadPadSet cad, IReadOnlyCollection<(string Name, bool IsSelected)> selections)
    {
        var allowed = selections
            .Where(t => t.IsSelected)
            .Select(t => t.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var filtered = allowed.Count == 0 && selections.Count > 0
            ? Enumerable.Empty<CadPad>()
            : cad.Pads.Where(p => allowed.Count == 0 || allowed.Contains(p.Layer));

        var list = filtered.ToList();
        return new LayerFilterResult(list, allowed);
    }
}

/// <summary>The pads and layer names selected for display.</summary>
/// <param name="VisiblePads">Pads admitted by the layer selection, in source order.</param>
/// <param name="AllowedLayers">Selected names compared without regard to case; empty for either no selections or no checked layers.</param>
public sealed record LayerFilterResult(
    IReadOnlyList<CadPad> VisiblePads,
    IReadOnlyCollection<string> AllowedLayers);
