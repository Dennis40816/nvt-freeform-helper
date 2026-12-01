using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CoordinateArrayHandleMathTests
{
    [Theory]
    [InlineData("1.2345", "1.235")]
    [InlineData("-1.2345", "-1.235")]
    public void RoundMachineCoordinate_RoundsMidpointsAwayFromZero(string value, string expected)
    {
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            CoordinatePlannerArrayHandleMath.RoundMachineCoordinate(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void MachinePointFromWorld_DegenerateBoundsUseOriginAndNonpositiveMachineSpansUseMinimum()
    {
        Assert.Equal((10m, -5m), CoordinatePlannerArrayHandleMath.MachinePointFromWorld(
            new Rect2(2, 3, 2 + 1e-10, 3 + 1e-10), 10m, -5m, 100m, 50m, new Point2(9, -9)));
        Assert.Equal((10.001m, -4.999m), CoordinatePlannerArrayHandleMath.MachinePointFromWorld(
            new Rect2(2, 3, 12, 8), 10m, -5m, 0m, -1m, new Point2(12, 3)));
    }
}
