// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class RegularPadOwnerSharesCharacterizationTests
{
    [Theory]
    [InlineData(double.NaN, false)]
    [InlineData(double.PositiveInfinity, false)]
    [InlineData(double.NegativeInfinity, true)]
    [InlineData(-1.0, true)]
    [InlineData(2.0, false)]
    public void OwnerShares_PreservesUnnormalizedThresholdBehavior(double threshold, bool hasOwner)
    {
        var regular = TestGeometryFactory.CreateRegularPad(0, 0, 7, 0, 0, 10, 10);
        var cad = TestGeometryFactory.CreateCadPad(5, "signal", 0, 0, 5, 10);

        var owners = RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [cad], threshold);

        if (hasOwner)
        {
            Assert.Equal((5, 50.0), Assert.Single(owners));
        }
        else
        {
            Assert.Empty(owners);
        }
    }

    [Fact]
    public void OwnerShares_DoesNotRoundFractionalPercent()
    {
        var regular = TestGeometryFactory.CreateRegularPad(0, 0, 7, 0, 0, 3, 1);
        var cad = TestGeometryFactory.CreateCadPad(5, "signal", 0, 0, 1, 1);

        var owner = Assert.Single(RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [cad], 0));

        Assert.Equal((5, (1.0 / 3.0) * 100.0), owner);
    }

    [Fact]
    public void OwnerShares_CadEnclosingTriangle_CoversExactlyTheTriangle()
    {
        var regular = new RegularPad(0, 0, 7, new Polygon2(
            [new Point2(0, 0), new Point2(2, 2), new Point2(2, 0)]));
        var cad = TestGeometryFactory.CreateCadPad(5, "signal", 0, 0, 2, 2);

        var owner = Assert.Single(RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [cad], 0));

        Assert.Equal((5, 100.0), owner);
        Assert.Empty(RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [cad], 1));
    }

    [Fact]
    public void OwnerShares_ZeroAreaReference_HasNoOverlap()
    {
        var regular = new RegularPad(0, 0, 7, new Polygon2(
            [new Point2(0, 0), new Point2(2, 2), new Point2(0, 0)]));
        var cad = TestGeometryFactory.CreateCadPad(5, "signal", 0, 0, 2, 2);

        Assert.Empty(RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [cad], 0));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void OwnerShares_NonFiniteRegularAreaReturnsEmpty(double maxX)
    {
        var regular = TestGeometryFactory.CreateRegularPad(0, 0, 7, 0, 0, maxX, 1);
        var cad = TestGeometryFactory.CreateCadPad(5, "signal", 0, 0, 1, 1);

        Assert.Empty(RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, [cad], 0));
    }

    [Fact]
    public void OwnerShares_PreservesNullHandlingAndEmptyInputShortCircuit()
    {
        var regular = TestGeometryFactory.CreateRegularPad(0, 0, 7, 0, 0, 10, 10);
        var cad = TestGeometryFactory.CreateCadPad(5, "signal", 0, 0, 5, 10);

        Assert.Empty(RegularPadOwnerShares.ComputeOwnerInfosForRegular(null!, [], 0));
        Assert.Throws<NullReferenceException>(() =>
            RegularPadOwnerShares.ComputeOwnerInfosForRegular(regular, null!, 0));
        Assert.Throws<NullReferenceException>(() =>
            RegularPadOwnerShares.ComputeOwnerInfosForRegular(null!, [cad], 0));
    }
}
