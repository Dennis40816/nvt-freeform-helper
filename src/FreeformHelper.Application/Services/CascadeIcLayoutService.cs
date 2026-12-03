namespace FreeformHelper.Application.Services;

/// <summary>One IC row for displaying cascade channel settings.</summary>
/// <param name="IcIndex">The one-based IC number shown in the layout.</param>
/// <param name="XChannels">The X channel count for this IC.</param>
/// <param name="YChannels">The Y channel count for this IC.</param>
public readonly record struct CascadeIcLayoutRow(
    int IcIndex,
    int XChannels,
    int YChannels);

/// <summary>Channel counts for the ICs in cascade order.</summary>
public sealed class CascadeIcLayout
{
    /// <summary>Stores the supplied rows; null is treated as an empty list.</summary>
    public CascadeIcLayout(IReadOnlyList<CascadeIcLayoutRow> rows)
    {
        Rows = rows ?? Array.Empty<CascadeIcLayoutRow>();
    }

    /// <summary>Per-IC rows in cascade order.</summary>
    public IReadOnlyList<CascadeIcLayoutRow> Rows { get; }

    /// <summary>The sum of X channel counts across all rows.</summary>
    public int TotalXChannels => Rows.Sum(static row => row.XChannels);

    /// <summary>The largest Y channel count, or one when there are no rows.</summary>
    public int TotalYChannels => Rows.Count == 0
        ? 1
        : Rows.Max(static row => row.YChannels);

    /// <summary>X channel counts in row order.</summary>
    public IReadOnlyList<int> PerIcXChannels => Rows
        .Select(static row => row.XChannels)
        .ToArray();

    /// <summary>Y channel counts in row order.</summary>
    public IReadOnlyList<int> PerIcYChannels => Rows
        .Select(static row => row.YChannels)
        .ToArray();
}

/// <summary>Normalizes per-IC channel counts for cascade settings.</summary>
public static class CascadeIcLayoutService
{
    /// <summary>Builds at least one IC row with channel counts of at least one. Null or empty lists use fallback counts; short lists repeat their last value and long lists are truncated.</summary>
    public static CascadeIcLayout Build(
        int cascadeNum,
        int fallbackXChannels,
        int fallbackYChannels,
        IEnumerable<int>? perIcXChannels,
        IEnumerable<int>? perIcYChannels)
    {
        var cascade = Math.Max(1, cascadeNum);
        var xChannels = NormalizeChannels(perIcXChannels, cascade, Math.Max(1, fallbackXChannels));
        var yChannels = NormalizeChannels(perIcYChannels, cascade, Math.Max(1, fallbackYChannels));
        var rows = new CascadeIcLayoutRow[cascade];
        for (var index = 0; index < cascade; index++)
        {
            rows[index] = new CascadeIcLayoutRow(index + 1, xChannels[index], yChannels[index]);
        }

        return new CascadeIcLayout(rows);
    }

    /// <summary>Compares channel sequences after raising values below one to one. Null and empty sequences compare equal.</summary>
    public static bool HasSameChannels(
        IEnumerable<int>? leftXChannels,
        IEnumerable<int>? leftYChannels,
        IEnumerable<int>? rightXChannels,
        IEnumerable<int>? rightYChannels)
    {
        return NormalizeForCompare(leftXChannels).SequenceEqual(NormalizeForCompare(rightXChannels)) &&
               NormalizeForCompare(leftYChannels).SequenceEqual(NormalizeForCompare(rightYChannels));
    }

    private static List<int> NormalizeChannels(IEnumerable<int>? channels, int cascade, int fallback)
    {
        var normalized = channels?
            .Select(static value => Math.Max(1, value))
            .ToList() ?? new List<int>();

        if (normalized.Count == 0)
        {
            normalized.AddRange(Enumerable.Repeat(Math.Max(1, fallback), cascade));
            return normalized;
        }

        if (normalized.Count > cascade)
        {
            normalized.RemoveRange(cascade, normalized.Count - cascade);
            return normalized;
        }

        var fill = normalized[^1];
        while (normalized.Count < cascade)
        {
            normalized.Add(fill);
        }

        return normalized;
    }

    private static int[] NormalizeForCompare(IEnumerable<int>? channels)
    {
        return channels?
            .Select(static value => Math.Max(1, value))
            .ToArray() ?? Array.Empty<int>();
    }
}
