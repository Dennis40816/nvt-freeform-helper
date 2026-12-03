namespace FreeformHelper.Domain.Notch;

/// <summary>
/// Strongly-typed v2.2 notch node payload.
/// </summary>
public sealed record NotchV22Node(
    int AnchorDiffIndex,
    int CombinePercent,
    int TargetDiffIndex1,
    int TargetRatioPercent1,
    int TargetDiffIndex2,
    int TargetRatioPercent2,
    int Flags)
{
    /// <summary>Copies the payload into a new seven-element row array without changing its values.</summary>
    /// <returns>
    /// In order: anchor diff, combine percent, first target diff, first signed ratio percent,
    /// second target diff, second signed ratio percent, and flags.
    /// Diff indices are zero-based within an IC; unused targets keep the configured null sentinel.
    /// </returns>
    public int[] ToValues()
    {
        return new[]
        {
            AnchorDiffIndex,
            CombinePercent,
            TargetDiffIndex1,
            TargetRatioPercent1,
            TargetDiffIndex2,
            TargetRatioPercent2,
            Flags
        };
    }

    /// <summary>Reads a row payload in the order returned by <see cref="ToValues"/>.</summary>
    /// <param name="values">At least seven integers. Extra values are ignored; no range checks are applied.</param>
    /// <returns>A node containing the first seven values unchanged.</returns>
    /// <exception cref="ArgumentException">The list has fewer than seven elements.</exception>
    public static NotchV22Node FromValues(IReadOnlyList<int> values)
    {
        if (values.Count < 7)
        {
            throw new ArgumentException("v2.2 node requires at least 7 values.", nameof(values));
        }

        return new NotchV22Node(
            AnchorDiffIndex: values[0],
            CombinePercent: values[1],
            TargetDiffIndex1: values[2],
            TargetRatioPercent1: values[3],
            TargetDiffIndex2: values[4],
            TargetRatioPercent2: values[5],
            Flags: values[6]);
    }
}
