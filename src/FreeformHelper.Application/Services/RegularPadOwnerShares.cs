// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Calculates the visible CAD owners' overlap percentages of a regular pad.</summary>
public static class RegularPadOwnerShares
{
    /// <summary>Clips CAD pads to the regular bounds and orders shares by percentage, then CAD id.</summary>
    /// <param name="regular">The regular pad whose area is the percentage denominator.</param>
    /// <param name="visibleCadPads">The visible CAD pads to examine.</param>
    /// <param name="strictOverlapRatio">The strict overlap threshold as a fraction of regular area.</param>
    /// <returns>Owner shares above the threshold, without rounding or percentage clamping.</returns>
    public static IReadOnlyList<(int CadId, double RatioPercent)> ComputeOwnerInfosForRegular(
        RegularPad regular,
        List<CadPad> visibleCadPads,
        double strictOverlapRatio)
    {
        if (visibleCadPads.Count == 0)
        {
            return Array.Empty<(int CadId, double RatioPercent)>();
        }

        var threshold = Math.Max(1e-12, regular.Area * strictOverlapRatio);
        var ratios = visibleCadPads
            .Where(cad => cad.Bounds.Intersects(regular.Bounds))
            .Select(cad => new
            {
                CadId = cad.Id,
                Area = Polygon2.IntersectionAreaWithRect(cad.Polygon, regular.Bounds),
            })
            .Where(x => x.Area > threshold)
            .Select(x => (x.CadId, RatioPercent: (x.Area / Math.Max(regular.Area, 1e-12)) * 100.0))
            .OrderByDescending(x => x.RatioPercent)
            .ThenBy(x => x.CadId)
            .ToList();
        return ratios;
    }
}
