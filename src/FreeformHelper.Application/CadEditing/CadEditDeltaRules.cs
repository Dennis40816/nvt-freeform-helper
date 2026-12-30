// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.CadEditing;

/// <summary>Compares accepted CAD with its import baseline through one calculation path.</summary>
public static class CadEditDeltaRules
{
    /// <summary>Counts current pads whose layer differs from the first matching baseline pad.</summary>
    public static int CountRelayeredPads(CadPadSet cad, CadPadSet baselineCad)
    {
        return EnumerateRelayeredPads(cad, baselineCad).Count();
    }

    /// <summary>Counts current pads whose ordered geometry differs from baseline.</summary>
    public static int CountRotatedPads(CadPadSet cad, CadPadSet baselineCad)
    {
        return MatchBaseline(cad, baselineCad).Count(static pair => GeometryChanged(pair.Pad, pair.Baseline));
    }

    /// <summary>Enumerates current pads with changed baseline layers.</summary>
    public static IEnumerable<CadPad> EnumerateRelayeredPads(CadPadSet cad, CadPadSet baselineCad)
    {
        return MatchBaseline(cad, baselineCad)
            .Where(static pair => LayerChanged(pair.Pad, pair.Baseline))
            .Select(static pair => pair.Pad);
    }

    /// <summary>Compares layers and ordered geometry against the same first baseline pad per id.</summary>
    public static IEnumerable<(CadPad Pad, bool LayerChanged, bool GeometryChanged)> EnumerateChanges(
        CadPadSet cad, CadPadSet baselineCad)
    {
        foreach ((CadPad pad, CadPad baseline) in MatchBaseline(cad, baselineCad))
        {
            bool layer = LayerChanged(pad, baseline);
            bool geometry = GeometryChanged(pad, baseline);
            if (layer || geometry)
            {
                yield return (pad, layer, geometry);
            }
        }
    }

    private static bool LayerChanged(CadPad pad, CadPad baseline)
    {
        return !string.Equals(baseline.Layer, pad.Layer, StringComparison.OrdinalIgnoreCase);
    }

    private static bool GeometryChanged(CadPad pad, CadPad baseline)
    {
        return !ReferenceEquals(baseline.Polygon, pad.Polygon)
            && !DxfEditRules.ArePolygonVerticesEquivalent(baseline.Polygon, pad.Polygon);
    }

    private static IEnumerable<(CadPad Pad, CadPad Baseline)> MatchBaseline(CadPadSet cad, CadPadSet baselineCad)
    {
        ArgumentNullException.ThrowIfNull(cad);
        ArgumentNullException.ThrowIfNull(baselineCad);
        var byId = new Dictionary<int, CadPad>(baselineCad.Pads.Count);
        foreach (CadPad pad in baselineCad.Pads)
        {
            byId.TryAdd(pad.Id, pad);
        }

        foreach (CadPad pad in cad.Pads)
        {
            if (byId.TryGetValue(pad.Id, out CadPad? baseline))
            {
                yield return (pad, baseline);
            }
        }
    }
}
