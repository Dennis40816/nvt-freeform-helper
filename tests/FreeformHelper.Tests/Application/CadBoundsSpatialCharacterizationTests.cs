// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Runtime.CompilerServices;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CadBoundsSpatialCharacterizationTests
{
    public static IEnumerable<object[]> RectangleCases()
    {
        yield return [Array.Empty<CadPad>(), new Rect2(-1, -1, 1, 1), Array.Empty<int>()];
        CadPad[] ordered = [Cad(90, 6, 6, 8, 8), Cad(70, -8, -8, 8, 8),
            Cad(10, -7, -7, -6, -6), Cad(70, -8, -8, 8, 8), Cad(50, 8, 6, 9, 8)];
        yield return [ordered, new Rect2(-8, -8, 8, 8), new[] { 1, 2, 0, 4 }];
        yield return [ordered, new Rect2(8, 7, 8.5, 7.5), new[] { 0, 1, 4 }];
        yield return [ordered, new Rect2(8, 7, 8, 8), Array.Empty<int>()];
        yield return [ordered, new Rect2(-10, -10, -9, -9), Array.Empty<int>()];
        yield return [new[] { Cad(7, -8, -8, -7, -7), Cad(7, -7.2, -7.2, -6.2, -6.2),
            Cad(80, 7, 7, 8, 8) }, new Rect2(-6.5, -6.5, -6.1, -6.1), Array.Empty<int>()];
        CadPad narrow = Cad(9, -1e-10, -2, 0, 2);
        yield return [new[] { narrow, Cad(9, -1e-10, -1, 0, 1), narrow },
            new Rect2(-1, -3, 1, 3), new[] { 0, 1, 2 }];
        yield return [new[] { Cad(1, -20, -20, -20, -10), Cad(2, -10, -10, -9, -9) },
            new Rect2(-21, -21, 0, 0), new[] { 1 }];
        yield return [new[] { Cad(1, -2, -2, -2, 2) }, new Rect2(-3, -3, 3, 3), Array.Empty<int>()];
        yield return [new[] { Cad(1, double.NaN, -1, double.NaN, 1), Cad(2, -1, -1, 1, 1) },
            new Rect2(-2, -2, 2, 2), new[] { 0, 1 }];
        yield return [new[] { Cad(1, double.NegativeInfinity, -1, double.PositiveInfinity, 1),
            Cad(2, -1, -1, 1, 1) }, new Rect2(-2, -2, 2, 2), new[] { 0, 1 }];
    }

    [Theory]
    [MemberData(nameof(RectangleCases))]
    public void RectangleCandidatesPreserveReferencesAndOrder(CadPad[] pads, Rect2 rectangle, int[] expectedPositions)
    {
        var index = new CadBoundsSpatialIndex(pads);

        Assert.Equal(expectedPositions.Select(position => pads[position]), index.Query(rectangle));
    }

    [Theory]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(16385)]
    public void LargePoolsPreserveBucketOrderAndCompensationThreshold(int count)
    {
        var pads = Enumerable.Range(0, count).Select(i =>
            Cad(count - i, (i % 129) - 70, (i / 129) - 70, (i % 129) - 69.5, (i / 129) - 69.5)).ToArray();
        var context = new NotchV22CompensationService.NotchV22BoundaryQueryContext(pads, 0);
        var regular = TestGeometryFactory.CreateRegularPad(0, 0, 0, -71, -71, 60, 60);

        Assert.Equal(pads, new CadBoundsSpatialIndex(pads).Query(new Rect2(-71, -71, 60, 60)));
        Assert.Equal(count >= 64, BoundaryIndex(context) is not null);
        Assert.Equal(Enumerable.Range(1, count), context.GetStrictOwnerCadPads(regular).Select(pad => pad.Id));
    }

    [Theory]
    [InlineData(63, new[] { 7 })]
    [InlineData(64, new int[0])]
    [InlineData(65, new int[0])]
    public void CompensationThresholdPreservesDuplicateCandidateRejection(int count, int[] expected)
    {
        CadPad[] pads = [Cad(7, -8, -8, -7, -7), Cad(7, -7.2, -7.2, -6.2, -6.2),
            .. Enumerable.Range(0, count - 2).Select(i => Cad(80 + i, 7, 7, 8, 8))];
        var context = new NotchV22CompensationService.NotchV22BoundaryQueryContext(pads, 0);
        var regular = TestGeometryFactory.CreateRegularPad(0, 0, 0, -6.5, -6.5, -6.1, -6.1);

        Assert.Equal(expected, context.GetStrictOwnerCadPads(regular).Select(pad => pad.Id));
        Assert.Equal(expected, context.GetBlockingCadPads(regular, -1).Select(pad => pad.Id));
    }

    [Theory]
    [InlineData(-8, -8, new[] { 1, 2, 3 })]
    [InlineData(0, 0, new[] { 1, 3 })]
    [InlineData(8, 8, new[] { 0, 1, 3 })]
    [InlineData(-8.0001, 0, new int[0])]
    public void CanvasPointCandidatesKeepBucketInsertionOrderAndDuplicates(double x, double y, int[] positions)
    {
        CadPad[] pads = [Cad(90, 6, 6, 8, 8), Cad(70, -8, -8, 8, 8),
            Cad(10, -8, -8, -7.5, -7.5), Cad(70, -8, -8, 8, 8)];
        var index = new CadBoundsSpatialIndex(pads);

        Assert.Equal(positions.Select(position => pads[position]), index.Query(new Point2(x, y)));
    }

    [Fact]
    public void CanvasPointInDegenerateBoundsReturnsAllPadsWithoutFiltering()
    {
        CadPad[] pads = [Cad(9, -2, -2, -2, 2), Cad(9, -2, -1, -2, 1)];
        var index = new CadBoundsSpatialIndex(pads);
        Assert.Equal(pads, index.Query(new Point2(-2, 1)));
        Assert.Empty(index.Query(new Point2(-2, 2)));
        Assert.Empty(index.Query(new Rect2(-3, -3, 3, 3)));
        var nonFinite = new CadBoundsSpatialIndex([Cad(1, double.NaN, -1, double.NaN, 1)]);
        Assert.Empty(nonFinite.Query(new Point2(0, 0)));
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_cadBoundsIndex")]
    private static extern ref CadBoundsSpatialIndex? BoundaryIndex(
        NotchV22CompensationService.NotchV22BoundaryQueryContext context);

    private static CadPad Cad(int id, double minX, double minY, double maxX, double maxY) =>
        TestGeometryFactory.CreateCadPad(id, "PAD", minX, minY, maxX, maxY);
}
