using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Counts of the current regular-pad freeform tags.</summary>
/// <param name="TotalCount">The number of input pads.</param>
/// <param name="NoneCount">The number of untagged pads, including unrecognized tag values.</param>
/// <param name="XWayCount">The number tagged XWay.</param>
/// <param name="YWayCount">The number tagged YWay.</param>
/// <param name="XyWayCount">The number tagged XYWay.</param>
public sealed record FreeformStatistics(
    int TotalCount,
    int NoneCount,
    int XWayCount,
    int YWayCount,
    int XyWayCount)
{
    /// <summary>The number of pads tagged XWay, YWay or XYWay.</summary>
    public int TaggedCount => XWayCount + YWayCount + XyWayCount;
}

/// <summary>Counts the freeform tags currently stored on regular pads.</summary>
public sealed class FreeformStatisticsBuilder
{
    /// <summary>Counts all supplied pads by tag. Null or empty input yields zero counts; unrecognized tags count as None.</summary>
    public static FreeformStatistics Build(IReadOnlyCollection<RegularPad> pads)
    {
        if (pads is null || pads.Count == 0)
        {
            return new FreeformStatistics(0, 0, 0, 0, 0);
        }

        var noneCount = 0;
        var xWayCount = 0;
        var yWayCount = 0;
        var xyWayCount = 0;

        foreach (var pad in pads)
        {
            switch (pad.Freeform)
            {
                case FreeformType.XWay:
                    xWayCount++;
                    break;
                case FreeformType.YWay:
                    yWayCount++;
                    break;
                case FreeformType.XYWay:
                    xyWayCount++;
                    break;
                default:
                    noneCount++;
                    break;
            }
        }

        return new FreeformStatistics(
            pads.Count,
            noneCount,
            xWayCount,
            yWayCount,
            xyWayCount);
    }
}
