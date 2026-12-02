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

    [Theory]
    [InlineData(0, 2, 6, 2, 2, 8, 18)] // Vertex on the left edge.
    [InlineData(-2, 2, 6, 2, 6, 8, 22.5)] // Edge parallel to the bottom side.
    [InlineData(12, 2, 18, 2, 12, 8, 0)] // Fully outside.
    [InlineData(2, 2, 6, 2, 2, 6, 8)] // Fully inside.
    [InlineData(-2, 4, 4, -2, 4, 4, 14)] // Crosses the bottom-left corner.
    public void IntersectionAreaWithRectPreservesClippingBoundaryCases(
        double ax, double ay, double bx, double by, double cx, double cy, double expectedArea)
    {
        var polygon = new Polygon2([new Point2(ax, ay), new Point2(bx, by), new Point2(cx, cy)]);
        var rectangle = new Rect2(0, 0, 10, 10);

        var area = Polygon2.IntersectionAreaWithRect(polygon, rectangle);

        Assert.Equal(BitConverter.DoubleToInt64Bits(expectedArea), BitConverter.DoubleToInt64Bits(area));
    }
}
