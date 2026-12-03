using System.Globalization;

namespace FreeformHelper.Domain.Pads;

/// <summary>
/// A per-IC FW diff index preserving all Int32 values, including legacy sentinels.
/// </summary>
public readonly record struct DiffIndex(int Value) : IComparable<DiffIndex>
{
    /// <inheritdoc />
    /// <remarks>Compares the stored integer values in ascending order.</remarks>
    public int CompareTo(DiffIndex other) => Value.CompareTo(other.Value);

    /// <inheritdoc />
    /// <remarks>Formats the stored integer using the invariant culture.</remarks>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Returns whether the left stored integer is less than the right stored integer.</summary>
    public static bool operator <(DiffIndex left, DiffIndex right) => left.CompareTo(right) < 0;
    /// <summary>Returns whether the left stored integer is greater than the right stored integer.</summary>
    public static bool operator >(DiffIndex left, DiffIndex right) => left.CompareTo(right) > 0;
    /// <summary>Returns whether the left stored integer is less than or equal to the right stored integer.</summary>
    public static bool operator <=(DiffIndex left, DiffIndex right) => left.CompareTo(right) <= 0;
    /// <summary>Returns whether the left stored integer is greater than or equal to the right stored integer.</summary>
    public static bool operator >=(DiffIndex left, DiffIndex right) => left.CompareTo(right) >= 0;
}
