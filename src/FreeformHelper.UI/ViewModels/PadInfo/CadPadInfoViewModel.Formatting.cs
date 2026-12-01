using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class CadPadInfoViewModel : ObservableObject, IPadInfoChangeTracking
{
    private static string BuildCadMatchText(
        List<int> regularIds,
        IReadOnlyList<PadMatchLink> links,
        Func<int, (int IcIndex, int DiffIndex)?>? getRegularPadIcDiff)
    {
        if (regularIds.Count == 0)
        {
            return PadMatchTextFormatter.CadMatchText(regularIds, Array.Empty<int>(), getRegularPadIcDiff);
        }

        return PadMatchTextFormatter.CadMatchText(
            regularIds, links.Select(link => link.RegularPadId), getRegularPadIcDiff);
    }

    private static string BuildCadMatchDetailsText(
        List<int> regularIds,
        List<PadMatchLink> links,
        Func<int, (int IcIndex, int DiffIndex)?>? getRegularPadIcDiff)
        => PadMatchTextFormatter.CadMatchDetailsText(regularIds, links, getRegularPadIcDiff);

    /// <summary>
    /// Helper method to format a <see cref="Point2" /> into a human-readable string.
    /// </summary>
    private static string FormatPoint(Point2 p)
    {
        return $"{p.X:0.####}, {p.Y:0.####}";
    }
}
