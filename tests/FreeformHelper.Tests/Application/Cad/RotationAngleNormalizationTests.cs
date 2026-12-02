// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.CadEditing;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class RotationAngleNormalizationTests
{
    [Theory]
    [InlineData(0d, 0d)]
    [InlineData(-45d, -45d)]
    [InlineData(-270d, 90d)]
    [InlineData(360d, 0d)]
    [InlineData(-360d, 0d)]
    [InlineData(180d, 180d)]
    [InlineData(-180d, 180d)]
    [InlineData(810d, 90d)]
    [InlineData(-810d, -90d)]
    [InlineData(1080d, 0d)]
    [InlineData(double.NaN, double.NaN)]
    [InlineData(double.PositiveInfinity, double.NaN)]
    [InlineData(double.NegativeInfinity, double.NaN)]
    [InlineData(1e-10, 0d)]
    [InlineData(-1e-10, 0d)]
    [InlineData(1e-9, 1e-9)]
    [InlineData(-1e-9, -1e-9)]
    [InlineData(90d - 1e-12, 90d - 1e-12)]
    [InlineData(90d + 1e-12, 90d + 1e-12)]
    [InlineData(-90d - 1e-12, -90d - 1e-12)]
    [InlineData(-90d + 1e-12, -90d + 1e-12)]
    [InlineData(180d - 1e-12, 180d - 1e-12)]
    [InlineData(180d + 1e-12, -180d + 1e-12)]
    [InlineData(-180d - 1e-12, 180d - 1e-12)]
    [InlineData(-180d + 1e-12, -180d + 1e-12)]
    [InlineData(360d - 1e-10, 0d)]
    [InlineData(360d + 1e-10, 0d)]
    [InlineData(-360d - 1e-10, 0d)]
    [InlineData(-360d + 1e-10, 0d)]
    public void NormalizeRotationDegrees_PreservesSignedRangeAndZeroTolerance(double input, double expected)
    {
        var cad = new CadPadSet([]);

        var normalized = DxfEditRules.NormalizeRotationDegrees(input);
        var result = CadPadRotationService.Rotate(cad, new HashSet<int>(), input);

        Assert.Equal(expected, normalized);
        Assert.Equal(expected, result.AppliedDegrees);
    }

    [Theory]
    [InlineData(90d - 1e-12, 3d, -1d)]
    [InlineData(90d + 1e-12, 3d, -1d)]
    [InlineData(-90d - 1e-12, 1d, 3d)]
    [InlineData(-90d + 1e-12, 1d, 3d)]
    public void Rotate_NearQuarterTurn_PreservesTrigonometricSnapping(double input, double expectedX, double expectedY)
    {
        var pad = TestGeometryFactory.CreateCadPad(1, "Copper", 0, 0, 4, 2);
        var cad = new CadPadSet([pad]);

        var result = CadPadRotationService.Rotate(cad, new HashSet<int> { 1 }, input);

        var rotated = Assert.Single(result.Cad.Pads);
        Assert.Equal(input, result.AppliedDegrees);
        Assert.Equal(new Point2(expectedX, expectedY), rotated.Polygon.Vertices[0]);
        Assert.Equal(new Rect2(1, -1, 3, 3), rotated.Bounds);
    }
}
