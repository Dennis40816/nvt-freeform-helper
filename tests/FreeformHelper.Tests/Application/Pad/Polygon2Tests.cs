// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Geometry;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class Polygon2Tests
{
    [Theory]
    [InlineData(3, 6)]
    [InlineData(-3, -6)]
    public void SignedAreaPreservesWindingSign(double height, double expectedArea)
    {
        var polygon = new Polygon2([new Point2(0, 0), new Point2(4, 0), new Point2(0, height)]);

        var area = polygon.SignedArea();

        Assert.Equal(expectedArea, area);
    }

    [Theory]
    [InlineData(0, 6)]
    [InlineData(2, 1.5)]
    [InlineData(4, 0)]
    public void IntersectionAreaWithRectKeepsAreaAtRectangleEdges(double minX, double expectedArea)
    {
        var polygon = new Polygon2([new Point2(0, 0), new Point2(4, 0), new Point2(0, 3)]);
        var rectangle = new Rect2(minX, 0, 6, 3);

        var area = Polygon2.IntersectionAreaWithRect(polygon, rectangle);

        Assert.Equal(expectedArea, area);
    }
}
