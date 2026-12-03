// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

/// <summary>Converts editor values into normalized coordinate-generation inputs.</summary>
public static class CoordinatePlannerRequestBuilder
{
    /// <summary>Builds a request with positive spans and pixel sizes, nonnegative counts and distances, and parsed explicit offsets.</summary>
    public static CoordinatePlannerRequest Build(
        CoordinatePlannerGeometryInput geometry,
        CoordinatePlannerGuideInput horizontal,
        CoordinatePlannerGuideInput vertical,
        CoordinatePlannerArrayInput array,
        IReadOnlyList<CoordinateCustomPointRequest> points,
        IReadOnlyList<CoordinateCustomPathRequest> paths)
    {
        return new CoordinatePlannerRequest(
            MachineOriginX: (double)geometry.MachineOriginX,
            MachineOriginY: (double)geometry.MachineOriginY,
            MachineWidth: Math.Max(0.001, (double)geometry.MachineWidth),
            MachineHeight: Math.Max(0.001, (double)geometry.MachineHeight),
            PixelWidth: PositiveInt(geometry.PixelWidth),
            PixelHeight: PositiveInt(geometry.PixelHeight),
            HorizontalGuideCount: NonNegativeInt(horizontal.Count),
            VerticalGuideCount: NonNegativeInt(vertical.Count),
            CopperPillarDiameter: Math.Max(0d, (double)geometry.CopperPillarDiameter),
            ShowBistRectangle: geometry.ShowBistRectangle,
            ShowCustomArray: array.ShowCustomArray,
            CustomArrayColumnCount: NonNegativeInt(array.ColumnCount),
            CustomArrayRowCount: NonNegativeInt(array.RowCount),
            CustomArrayTopLeftMachine: new Point2((double)array.TopLeftMachineX, (double)array.TopLeftMachineY),
            CustomArrayTopRightMachine: new Point2((double)array.TopRightMachineX, (double)array.TopRightMachineY),
            CustomArrayBottomRightMachine: new Point2((double)array.BottomRightMachineX, (double)array.BottomRightMachineY),
            CustomArrayBottomLeftMachine: new Point2((double)array.BottomLeftMachineX, (double)array.BottomLeftMachineY),
            HorizontalGuideMode: horizontal.Mode,
            VerticalGuideMode: vertical.Mode,
            HorizontalGuidePitch: Math.Max(0d, (double)horizontal.Pitch),
            VerticalGuidePitch: Math.Max(0d, (double)vertical.Pitch),
            HorizontalGuideInset: Math.Max(0d, (double)horizontal.Inset),
            VerticalGuideInset: Math.Max(0d, (double)vertical.Inset),
            HorizontalGuidePositions: ParsePositions(horizontal.Positions),
            VerticalGuidePositions: ParsePositions(vertical.Positions),
            CustomPoints: points,
            CustomPaths: paths);
    }

    /// <summary>Creates a default request with a zero machine origin, five guides on each axis, BIST enabled and the custom array disabled. Spans and pixel sizes are raised to their minimums.</summary>
    public static CoordinatePlannerRequest FromDefaults(double width, double height, int pixelWidth, int pixelHeight)
    {
        return new CoordinatePlannerRequest(
            0d,
            0d,
            Math.Max(0.001, width),
            Math.Max(0.001, height),
            Math.Max(1, pixelWidth),
            Math.Max(1, pixelHeight),
            5,
            5,
            0d,
            true,
            false,
            5,
            5,
            new Point2(0d, 0d),
            new Point2(Math.Max(0.001, width), 0d),
            new Point2(Math.Max(0.001, width), Math.Max(0.001, height)),
            new Point2(0d, Math.Max(0.001, height)));
    }

    /// <summary>Parses invariant floating-point offsets separated by commas, semicolons or whitespace. Ignores invalid tokens and raises negative offsets to zero; blank text yields none.</summary>
    public static double[] ParsePositions(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<double>();
        }

        return text
            .Split([',', ';', ' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static part => double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? (double?)value : null)
            .Where(static value => value.HasValue)
            .Select(static value => Math.Max(0d, value!.Value))
            .ToArray();
    }

    /// <summary>Rounds to an integer away from zero at midpoints and raises the result to at least one.</summary>
    public static int PositiveInt(decimal value)
    {
        var rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
        return Math.Max(1, rounded);
    }

    /// <summary>Rounds to an integer away from zero at midpoints and raises negative results to zero.</summary>
    public static int NonNegativeInt(decimal value)
    {
        var rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
        return Math.Max(0, rounded);
    }
}

/// <summary>Unnormalized geometry values from the coordinate editor.</summary>
/// <param name="MachineOriginX">The machine X origin in millimeters.</param>
/// <param name="MachineOriginY">The machine Y origin in millimeters, increasing downward.</param>
/// <param name="MachineWidth">The machine X span in millimeters.</param>
/// <param name="MachineHeight">The machine Y span in millimeters.</param>
/// <param name="PixelWidth">The horizontal pixel span before integer rounding.</param>
/// <param name="PixelHeight">The vertical pixel span before integer rounding.</param>
/// <param name="CopperPillarDiameter">The pillar diameter in millimeters.</param>
/// <param name="ShowBistRectangle">Whether to generate BIST geometry.</param>
public sealed record CoordinatePlannerGeometryInput(
    decimal MachineOriginX,
    decimal MachineOriginY,
    decimal MachineWidth,
    decimal MachineHeight,
    decimal PixelWidth,
    decimal PixelHeight,
    decimal CopperPillarDiameter,
    bool ShowBistRectangle);

/// <summary>Unnormalized guide values from one axis of the editor.</summary>
/// <param name="Count">The requested guide count before integer rounding.</param>
/// <param name="Mode">The rule used to place guides.</param>
/// <param name="Pitch">The spacing in machine millimeters.</param>
/// <param name="Inset">The inset from both axis edges in millimeters.</param>
/// <param name="Positions">Separated machine offsets in millimeters; blank text supplies none.</param>
public sealed record CoordinatePlannerGuideInput(
    decimal Count,
    CoordinateGuideGenerationMode Mode,
    decimal Pitch,
    decimal Inset,
    string Positions);

/// <summary>Unnormalized custom-array values from the coordinate editor.</summary>
/// <param name="ShowCustomArray">Whether to generate the array geometry.</param>
/// <param name="ColumnCount">The dot column count before integer rounding.</param>
/// <param name="RowCount">The dot row count before integer rounding.</param>
/// <param name="TopLeftMachineX">The top-left X in machine millimeters.</param>
/// <param name="TopLeftMachineY">The top-left Y in machine millimeters.</param>
/// <param name="TopRightMachineX">The top-right X in machine millimeters.</param>
/// <param name="TopRightMachineY">The top-right Y in machine millimeters.</param>
/// <param name="BottomRightMachineX">The bottom-right X in machine millimeters.</param>
/// <param name="BottomRightMachineY">The bottom-right Y in machine millimeters.</param>
/// <param name="BottomLeftMachineX">The bottom-left X in machine millimeters.</param>
/// <param name="BottomLeftMachineY">The bottom-left Y in machine millimeters.</param>
public sealed record CoordinatePlannerArrayInput(
    bool ShowCustomArray,
    decimal ColumnCount,
    decimal RowCount,
    decimal TopLeftMachineX,
    decimal TopLeftMachineY,
    decimal TopRightMachineX,
    decimal TopRightMachineY,
    decimal BottomRightMachineX,
    decimal BottomRightMachineY,
    decimal BottomLeftMachineX,
    decimal BottomLeftMachineY);
