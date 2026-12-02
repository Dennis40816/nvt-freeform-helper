// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using GuideGenerationMode = FreeformHelper.Application.Services.CoordinateGuideGenerationMode;
using UiGuideGenerationMode = FreeformHelper.UI.ViewModels.CoordinatePlannerWorkspaceViewModel.CoordinatePlannerGuideGenerationMode;

namespace FreeformHelper.Tests;

public sealed class CoordinatePlannerRequestBuilderTests
{
    [Fact]
    public void BuildPreservesAllValuesAndAppliesOnlyTheExistingConversions()
    {
        var geometry = new CoordinatePlannerGeometryInput(-1.25m, 2.5m, -3m, 0m, 2.5m, -1.5m, -2m, false);
        var horizontal = new CoordinatePlannerGuideInput(2.5m, GuideGenerationMode.Pitch, -1m, 3.25m, "bad;5 -2 5");
        var vertical = new CoordinatePlannerGuideInput(-0.5m, GuideGenerationMode.ExplicitPositions, 7.5m, -2m, "8,4");
        var array = new CoordinatePlannerArrayInput(true, 2.5m, -0.5m, -1.25m, 2.5m, 30.5m, -4.5m, 50.5m, 60.5m, -7.5m, 80.5m);
        CoordinateCustomPointRequest[] points = [new("p", "Probe", -2d, 3d)];
        CoordinateCustomPathRequest[] paths = [new("s", "Sweep", 1d, 2d, 3d, 4d, 3)];

        var request = CoordinatePlannerRequestBuilder.Build(geometry, horizontal, vertical, array, points, paths);

        var expected = new CoordinatePlannerRequest(
            -1.25d, 2.5d, 0.001d, 0.001d, 3, 1, 3, 0, 0d, false, true, 3, 0,
            new Point2(-1.25d, 2.5d), new Point2(30.5d, -4.5d), new Point2(50.5d, 60.5d), new Point2(-7.5d, 80.5d),
            CoordinateGuideGenerationMode.Pitch, CoordinateGuideGenerationMode.ExplicitPositions, 0d, 7.5d, 3.25d, 0d);
        Assert.Equal(expected, request with
        {
            HorizontalGuidePositions = null,
            VerticalGuidePositions = null,
            CustomPoints = null,
            CustomPaths = null,
        });
        Assert.Equal([5d, 0d, 5d], request.HorizontalGuidePositions);
        Assert.Equal([8d, 4d], request.VerticalGuidePositions);
        Assert.Same(points, request.CustomPoints);
        Assert.Same(paths, request.CustomPaths);
    }

    [Fact]
    public void BuildKeepsPositiveGeometryAndZeroCounts()
    {
        var geometry = new CoordinatePlannerGeometryInput(1m, -2m, 100.5m, 50.25m, 720.5m, 1280.5m, 10.5m, true);
        var guide = new CoordinatePlannerGuideInput(0m, GuideGenerationMode.Count, 0m, 0m, string.Empty);

        var request = CoordinatePlannerRequestBuilder.Build(geometry, guide, guide, CreateArray(), [], []);

        Assert.Equal(new CoordinatePlannerRequest(
            1d, -2d, 100.5d, 50.25d, 721, 1281, 0, 0, 10.5d, true, false, 0, 0,
            new Point2(0d, 0d), new Point2(0d, 0d), new Point2(0d, 0d), new Point2(0d, 0d)), request with
            {
                HorizontalGuidePositions = null,
                VerticalGuidePositions = null,
                CustomPoints = null,
                CustomPaths = null,
            });
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<double>>(request.HorizontalGuidePositions));
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<double>>(request.VerticalGuidePositions));
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<CoordinateCustomPointRequest>>(request.CustomPoints));
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<CoordinateCustomPathRequest>>(request.CustomPaths));
    }

    [Fact]
    public void BuildKeepsCastOverflowObservableForPixelsAndCounts()
    {
        var geometry = new CoordinatePlannerGeometryInput(0m, 0m, 100m, 50m, 1000m, 500m, 0m, true);
        var guide = new CoordinatePlannerGuideInput(0m, GuideGenerationMode.Count, 0m, 0m, string.Empty);
        var array = CreateArray();

        Assert.Throws<OverflowException>(() => CoordinatePlannerRequestBuilder.Build(
            geometry with { PixelWidth = decimal.MaxValue }, guide, guide, array, [], []));
        Assert.Throws<OverflowException>(() => CoordinatePlannerRequestBuilder.Build(
            geometry, guide with { Count = decimal.MinValue }, guide, array, [], []));
    }

    [Theory]
    [InlineData(100d, 50d, 1000, 500, 100d, 50d, 1000, 500)]
    [InlineData(-1d, 0d, -2, 0, 0.001d, 0.001d, 1, 1)]
    [InlineData(0.0004d, 0.0002d, 0, -1, 0.001d, 0.001d, 1, 1)]
    public void FromDefaultsPreservesTheConstructorRequestAndOptionalDefaults(
        double width, double height, int pixelWidth, int pixelHeight,
        double expectedWidth, double expectedHeight, int expectedPixelWidth, int expectedPixelHeight)
    {
        var request = CoordinatePlannerRequestBuilder.FromDefaults(width, height, pixelWidth, pixelHeight);

        Assert.Equal(new CoordinatePlannerRequest(
            0d, 0d, expectedWidth, expectedHeight, expectedPixelWidth, expectedPixelHeight, 5, 5, 0d, true, false, 5, 5,
            new Point2(0d, 0d), new Point2(expectedWidth, 0d),
            new Point2(expectedWidth, expectedHeight), new Point2(0d, expectedHeight)), request);
    }

    [Theory]
    [InlineData(UiGuideGenerationMode.Count, CoordinateGuideGenerationMode.Count)]
    [InlineData(UiGuideGenerationMode.Pitch, CoordinateGuideGenerationMode.Pitch)]
    [InlineData(UiGuideGenerationMode.ExplicitPositions, CoordinateGuideGenerationMode.ExplicitPositions)]
    [InlineData((UiGuideGenerationMode)99, CoordinateGuideGenerationMode.Count)]
    public void GuideModeConversionPreservesTheCountFallback(UiGuideGenerationMode mode, CoordinateGuideGenerationMode expected)
    {
        Assert.Equal(expected, CoordinatePlannerGuideModeMapper.ToApplicationGuideMode(mode));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    [InlineData("bad ; + . 1x")]
    public void ParsePositionsIgnoresEmptyAndMalformedTokens(string text)
    {
        Assert.Empty(CoordinatePlannerRequestBuilder.ParsePositions(text));
    }

    [Fact]
    public void ParsePositionsKeepsOrderDuplicatesAndOutOfRangeValuesWithInvariantNumbers()
    {
        using var culture = TestCulture.UseEnUs();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");

        var positions = CoordinatePlannerRequestBuilder.ParsePositions("25;bad\t-5\r\n12.5,25 100 1e1 0");

        Assert.Equal([25d, 0d, 12.5d, 25d, 100d, 10d, 0d], positions);
    }

    [Fact]
    public void ParsePositionsPreservesNonFiniteDoubleParsing()
    {
        var positions = CoordinatePlannerRequestBuilder.ParsePositions("NaN Infinity -Infinity 1e999");

        Assert.Equal([double.NaN, double.PositiveInfinity, 0d, double.PositiveInfinity], positions);
    }

    [Theory]
    [InlineData(-2147483648d, 1, 0)]
    [InlineData(-1.5d, 1, 0)]
    [InlineData(-0.5d, 1, 0)]
    [InlineData(0d, 1, 0)]
    [InlineData(0.49d, 1, 0)]
    [InlineData(0.5d, 1, 1)]
    [InlineData(1.5d, 2, 2)]
    [InlineData(2.5d, 3, 3)]
    [InlineData(2147483647d, int.MaxValue, int.MaxValue)]
    public void IntegerHelpersRoundAwayFromZeroThenApplyTheirDifferentMinimums(
        double value, int positive, int nonNegative)
    {
        Assert.Equal(positive, CoordinatePlannerRequestBuilder.PositiveInt((decimal)value));
        Assert.Equal(nonNegative, CoordinatePlannerRequestBuilder.NonNegativeInt((decimal)value));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IntegerHelpersPreserveOverflowBeforeClamping(bool positive)
    {
        var value = positive ? decimal.MaxValue : decimal.MinValue;

        Assert.Throws<OverflowException>(() => CoordinatePlannerRequestBuilder.PositiveInt(value));
        Assert.Throws<OverflowException>(() => CoordinatePlannerRequestBuilder.NonNegativeInt(value));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IntegerHelpersPreserveOverflowWhenRoundingCrossesTheIntBoundary(bool positive)
    {
        var value = positive ? int.MaxValue + 0.5m : int.MinValue - 0.5m;

        Assert.Throws<OverflowException>(() => CoordinatePlannerRequestBuilder.PositiveInt(value));
        Assert.Throws<OverflowException>(() => CoordinatePlannerRequestBuilder.NonNegativeInt(value));
    }

    [Fact]
    public void BuildPreservesDecimalToDoubleRoundingAcrossAllCoordinates()
    {
        const decimal value = 9007199254740993m;
        const double converted = 9007199254740992d;
        var geometry = new CoordinatePlannerGeometryInput(value, -value, value, value, 1m, 1m, value, true);
        var guide = new CoordinatePlannerGuideInput(0m, GuideGenerationMode.Pitch, value, value, string.Empty);
        var array = new CoordinatePlannerArrayInput(true, 0m, 0m, value, -value, value, -value, value, -value, value, -value);

        var request = CoordinatePlannerRequestBuilder.Build(geometry, guide, guide, array, [], []);

        Assert.Equal(new CoordinatePlannerRequest(
            converted, -converted, converted, converted, 1, 1, 0, 0, converted, true, true, 0, 0,
            new Point2(converted, -converted), new Point2(converted, -converted),
            new Point2(converted, -converted), new Point2(converted, -converted),
            CoordinateGuideGenerationMode.Pitch, CoordinateGuideGenerationMode.Pitch,
            converted, converted, converted, converted), request with
            {
                HorizontalGuidePositions = null,
                VerticalGuidePositions = null,
                CustomPoints = null,
                CustomPaths = null,
            });
    }

    [Theory]
    [InlineData(double.NaN, double.PositiveInfinity, double.NaN, double.PositiveInfinity)]
    [InlineData(double.PositiveInfinity, double.NaN, double.PositiveInfinity, double.NaN)]
    [InlineData(double.NegativeInfinity, double.NegativeInfinity, 0.001d, 0.001d)]
    public void FromDefaultsPreservesNonFiniteDimensions(
        double width, double height, double expectedWidth, double expectedHeight)
    {
        var request = CoordinatePlannerRequestBuilder.FromDefaults(width, height, 1, 1);

        Assert.Equal(new CoordinatePlannerRequest(
            0d, 0d, expectedWidth, expectedHeight, 1, 1, 5, 5, 0d, true, false, 5, 5,
            new Point2(0d, 0d), new Point2(expectedWidth, 0d),
            new Point2(expectedWidth, expectedHeight), new Point2(0d, expectedHeight)), request);
    }

    [Fact]
    public void ParsePositionsTreatsNullAsEmpty()
    {
        Assert.Empty(CoordinatePlannerRequestBuilder.ParsePositions(null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void BuildPreservesNullInputExceptions(int missingInput)
    {
        var geometry = new CoordinatePlannerGeometryInput(0m, 0m, 1m, 1m, 1m, 1m, 0m, true);
        var guide = new CoordinatePlannerGuideInput(0m, GuideGenerationMode.Count, 0m, 0m, string.Empty);

        Assert.Throws<NullReferenceException>(() => CoordinatePlannerRequestBuilder.Build(
            missingInput == 0 ? null! : geometry,
            missingInput == 1 ? null! : guide,
            missingInput == 2 ? null! : guide,
            missingInput == 3 ? null! : CreateArray(), [], []));
    }

    [Fact]
    public void BuildPreservesEveryArrayCornerCoordinateThroughComputation()
    {
        var geometry = new CoordinatePlannerGeometryInput(0m, 0m, 100m, 100m, 1000m, 1000m, 0m, false);
        var guide = new CoordinatePlannerGuideInput(0m, GuideGenerationMode.Count, 0m, 0m, string.Empty);
        var array = new CoordinatePlannerArrayInput(
            true, 2m, 2m, 11.25m, 22.5m, 83.75m, 34.125m, 75.625m, 96.875m, 17.0625m, 68.3125m);

        var request = CoordinatePlannerRequestBuilder.Build(geometry, guide, guide, array, [], []);
        var snapshot = CoordinatePlannerComputationService.BuildSnapshot(new Rect2(0d, 0d, 100d, 100d), request);

        Assert.Equal(
            [("array-tl", 11.25d, 22.5d), ("array-tr", 83.75d, 34.125d),
                ("array-br", 75.625d, 96.875d), ("array-bl", 17.0625d, 68.3125d)],
            snapshot.Points.Where(static point => point.Kind == CoordinatePlannerPointKind.CustomArrayCorner)
                .Select(static point => (point.Key, point.MachineX, point.MachineY)));
    }

    private static CoordinatePlannerArrayInput CreateArray() => new(false, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);
}
