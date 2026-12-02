using System.Globalization;

namespace FreeformHelper.Domain.Pads;

/// <summary>
/// Identifies a CAD pad independently of its position in a pad list.
/// </summary>
public readonly record struct CadPadId(int Value) : IComparable<CadPadId>
{
    /// <inheritdoc />
    /// <remarks>Compares the stored integer values in ascending order.</remarks>
    public int CompareTo(CadPadId other) => Value.CompareTo(other.Value);

    /// <inheritdoc />
    /// <remarks>Formats the stored integer using the invariant culture.</remarks>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Returns whether the left stored integer is less than the right stored integer.</summary>
    public static bool operator <(CadPadId left, CadPadId right) => left.CompareTo(right) < 0;
    /// <summary>Returns whether the left stored integer is greater than the right stored integer.</summary>
    public static bool operator >(CadPadId left, CadPadId right) => left.CompareTo(right) > 0;
    /// <summary>Returns whether the left stored integer is less than or equal to the right stored integer.</summary>
    public static bool operator <=(CadPadId left, CadPadId right) => left.CompareTo(right) <= 0;
    /// <summary>Returns whether the left stored integer is greater than or equal to the right stored integer.</summary>
    public static bool operator >=(CadPadId left, CadPadId right) => left.CompareTo(right) >= 0;
}
