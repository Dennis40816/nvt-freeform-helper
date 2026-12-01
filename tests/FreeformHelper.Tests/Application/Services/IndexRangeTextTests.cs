// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class IndexRangeTextTests
{
    [Theory]
    [InlineData(new int[] { }, "-")]
    [InlineData(new int[] { 7 }, "7")]
    [InlineData(new int[] { 1, 2, 3 }, "1-3")]
    [InlineData(new int[] { 1, 2, 3, 7, 9, 10 }, "1-3, 7, 9-10")]
    [InlineData(new int[] { 7, 3, 1, 2 }, "1-3, 7")]
    [InlineData(new int[] { 1, 1, 2, 3, 3, 7, 7 }, "1-3, 7")]
    [InlineData(new int[] { -1, -3, -2, 0, 2 }, "-3-0, 2")]
    [InlineData(new int[] { int.MinValue, int.MinValue + 1, int.MaxValue - 1, int.MaxValue },
        "-2147483648--2147483647, 2147483646-2147483647")]
    public void Format_Indices_ReturnsSortedDistinctRuns(int[] indices, string expected)
    {
        using var culture = TestCulture.UseEnUs();

        Assert.Equal(expected, IndexRangeText.Format(indices));
    }

    [Fact]
    public void Format_NegativeIndices_UsesCurrentCultureForSinglesAndRanges()
    {
        var previous = CultureInfo.CurrentCulture;
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "~";
        try
        {
            CultureInfo.CurrentCulture = culture;

            Assert.Equal("~4, ~2-~1, 2", IndexRangeText.Format([-1, -4, -2, 2]));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
