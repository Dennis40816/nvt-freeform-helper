using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

/// <summary>Inputs for coordinate generation; machine distances are in millimeters.</summary>
/// <param name="MachineOriginX">The machine X coordinate at the active-area left edge.</param>
/// <param name="MachineOriginY">The machine Y coordinate at the active-area top edge.</param>
/// <param name="MachineWidth">The machine span along X in millimeters.</param>
/// <param name="MachineHeight">The machine span along Y in millimeters.</param>
/// <param name="PixelWidth">The horizontal pixel span, clamped to at least one during computation.</param>
/// <param name="PixelHeight">The vertical pixel span, clamped to at least one during computation.</param>
/// <param name="HorizontalGuideCount">The horizontal guide count in Count mode; nonpositive values produce none.</param>
/// <param name="VerticalGuideCount">The vertical guide count in Count mode; nonpositive values produce none.</param>
/// <param name="CopperPillarDiameter">The pillar diameter in millimeters; negative values use zero radius.</param>
/// <param name="ShowBistRectangle">Whether to generate the central BIST rectangle and its corners.</param>
/// <param name="ShowCustomArray">Whether to generate custom array edges, corners and dots.</param>
/// <param name="CustomArrayColumnCount">The number of array dot columns; nonpositive values produce no dots.</param>
/// <param name="CustomArrayRowCount">The number of array dot rows; nonpositive values produce no dots.</param>
/// <param name="CustomArrayTopLeftMachine">The top-left array reference in machine millimeters.</param>
/// <param name="CustomArrayTopRightMachine">The top-right array reference in machine millimeters.</param>
/// <param name="CustomArrayBottomRightMachine">The bottom-right array reference in machine millimeters.</param>
/// <param name="CustomArrayBottomLeftMachine">The bottom-left array reference in machine millimeters.</param>
/// <param name="HorizontalGuideMode">The position rule for horizontal guides.</param>
/// <param name="VerticalGuideMode">The position rule for vertical guides.</param>
/// <param name="HorizontalGuidePitch">Horizontal-guide spacing along machine Y in millimeters; near-zero spacing produces none in Pitch mode.</param>
/// <param name="VerticalGuidePitch">Vertical-guide spacing along machine X in millimeters; near-zero spacing produces none in Pitch mode.</param>
/// <param name="HorizontalGuideInset">The inset from both Y edges in millimeters, clamped to half the span.</param>
/// <param name="VerticalGuideInset">The inset from both X edges in millimeters, clamped to half the span.</param>
/// <param name="HorizontalGuidePositions">Y offsets from the top edge in millimeters; null or empty produces none in explicit mode.</param>
/// <param name="VerticalGuidePositions">X offsets from the left edge in millimeters; null or empty produces none in explicit mode.</param>
/// <param name="CustomPoints">Additional machine points; null or empty adds none.</param>
/// <param name="CustomPaths">Additional machine paths; null or empty adds none.</param>
public sealed record CoordinatePlannerRequest(
    double MachineOriginX,
    double MachineOriginY,
    double MachineWidth,
    double MachineHeight,
    int PixelWidth,
    int PixelHeight,
    int HorizontalGuideCount,
    int VerticalGuideCount,
    double CopperPillarDiameter,
    bool ShowBistRectangle,
    bool ShowCustomArray,
    int CustomArrayColumnCount,
    int CustomArrayRowCount,
    Point2 CustomArrayTopLeftMachine,
    Point2 CustomArrayTopRightMachine,
    Point2 CustomArrayBottomRightMachine,
    Point2 CustomArrayBottomLeftMachine,
    CoordinateGuideGenerationMode HorizontalGuideMode = CoordinateGuideGenerationMode.Count,
    CoordinateGuideGenerationMode VerticalGuideMode = CoordinateGuideGenerationMode.Count,
    double HorizontalGuidePitch = 0d,
    double VerticalGuidePitch = 0d,
    double HorizontalGuideInset = 0d,
    double VerticalGuideInset = 0d,
    IReadOnlyList<double>? HorizontalGuidePositions = null,
    IReadOnlyList<double>? VerticalGuidePositions = null,
    IReadOnlyList<CoordinateCustomPointRequest>? CustomPoints = null,
    IReadOnlyList<CoordinateCustomPathRequest>? CustomPaths = null);

/// <summary>A user-defined point; a blank key causes computation to skip it.</summary>
/// <param name="Key">A stable recipe key used in generated artifact keys.</param>
/// <param name="Label">The display label; a blank label uses the default text.</param>
/// <param name="MachineX">The X position in machine millimeters.</param>
/// <param name="MachineY">The Y position in machine millimeters, increasing downward.</param>
public sealed record CoordinateCustomPointRequest(
    string Key,
    string Label,
    double MachineX,
    double MachineY);

/// <summary>A user-defined path; a blank key causes computation to skip it.</summary>
/// <param name="Key">A stable recipe key used in generated artifact keys.</param>
/// <param name="Label">The display label; a blank label uses the default text.</param>
/// <param name="StartMachineX">The start X in machine millimeters.</param>
/// <param name="StartMachineY">The start Y in machine millimeters.</param>
/// <param name="EndMachineX">The end X in machine millimeters.</param>
/// <param name="EndMachineY">The end Y in machine millimeters.</param>
/// <param name="StepCount">The number of sampled points, including endpoints when greater than one. One gives the midpoint; nonpositive values give none.</param>
public sealed record CoordinateCustomPathRequest(
    string Key,
    string Label,
    double StartMachineX,
    double StartMachineY,
    double EndMachineX,
    double EndMachineY,
    int StepCount);

/// <summary>How guide positions are generated along an axis.</summary>
public enum CoordinateGuideGenerationMode
{
    /// <summary>Distributes the requested number of guides across the inset span.</summary>
    Count,
    /// <summary>Places guides at fixed spacing from the inset edge.</summary>
    Pitch,
    /// <summary>Uses supplied offsets within the inset span.</summary>
    ExplicitPositions,
}

/// <summary>The recipe that produced a planner point.</summary>
public enum CoordinatePlannerPointKind
{
    /// <summary>A corner of the active-area bounds.</summary>
    AaCorner,
    /// <summary>A corner of the central BIST rectangle.</summary>
    BistCorner,
    /// <summary>A reference corner of the custom array.</summary>
    CustomArrayCorner,
    /// <summary>An interpolated point in the custom array.</summary>
    CustomArrayDot,
    /// <summary>A user-supplied machine point.</summary>
    CustomPoint,
    /// <summary>An interpolated point along a custom path.</summary>
    CustomPathStep,
}

/// <summary>The recipe that produced a planner line.</summary>
public enum CoordinatePlannerLineKind
{
    /// <summary>A guide spanning horizontally at a generated Y position.</summary>
    HorizontalGuide,
    /// <summary>A guide spanning vertically at a generated X position.</summary>
    VerticalGuide,
    /// <summary>One boundary edge of the custom array.</summary>
    CustomArrayEdge,
    /// <summary>A user-supplied path between two machine points.</summary>
    CustomPath,
}

/// <summary>The recipe that produced a planner rectangle.</summary>
public enum CoordinatePlannerRectangleKind
{
    /// <summary>The central BIST rectangle.</summary>
    BistCenter,
}

/// <summary>A generated point with raw and safety-adjusted projections.</summary>
/// <param name="Key">The generated point key.</param>
/// <param name="Label">The display label.</param>
/// <param name="Kind">The recipe category.</param>
/// <param name="World">The projected position in world coordinates, with Y increasing upward.</param>
/// <param name="SafeWorld">The safety-adjusted position in world coordinates.</param>
/// <param name="PixelX">The horizontal pixel coordinate from the left edge.</param>
/// <param name="PixelY">The vertical pixel coordinate from the top edge.</param>
/// <param name="MachineX">The horizontal machine coordinate in millimeters.</param>
/// <param name="MachineY">The vertical machine coordinate in millimeters, increasing downward.</param>
/// <param name="SafeMachineX">The safety-adjusted horizontal machine coordinate in millimeters.</param>
/// <param name="SafeMachineY">The safety-adjusted vertical machine coordinate in millimeters.</param>
public sealed record CoordinatePlannerPoint(
    string Key,
    string Label,
    CoordinatePlannerPointKind Kind,
    Point2 World,
    Point2 SafeWorld,
    double PixelX,
    double PixelY,
    double MachineX,
    double MachineY,
    double SafeMachineX,
    double SafeMachineY);

/// <summary>A generated line with raw and safety-adjusted endpoints.</summary>
/// <param name="Key">The generated line key.</param>
/// <param name="Label">The display label.</param>
/// <param name="Kind">The recipe category.</param>
/// <param name="StartWorld">The raw start in world coordinates.</param>
/// <param name="EndWorld">The raw end in world coordinates.</param>
/// <param name="SafeStartWorld">The safety-adjusted start in world coordinates.</param>
/// <param name="SafeEndWorld">The safety-adjusted end in world coordinates.</param>
/// <param name="StartPixelX">The start X coordinate in pixels.</param>
/// <param name="StartPixelY">The start Y coordinate in pixels, increasing downward.</param>
/// <param name="EndPixelX">The end X coordinate in pixels.</param>
/// <param name="EndPixelY">The end Y coordinate in pixels, increasing downward.</param>
/// <param name="StartMachineX">The start X coordinate in millimeters.</param>
/// <param name="StartMachineY">The start Y coordinate in millimeters, increasing downward.</param>
/// <param name="EndMachineX">The end X coordinate in millimeters.</param>
/// <param name="EndMachineY">The end Y coordinate in millimeters, increasing downward.</param>
/// <param name="SafeStartMachineX">The safety-adjusted start X in millimeters.</param>
/// <param name="SafeStartMachineY">The safety-adjusted start Y in millimeters.</param>
/// <param name="SafeEndMachineX">The safety-adjusted end X in millimeters.</param>
/// <param name="SafeEndMachineY">The safety-adjusted end Y in millimeters.</param>
public sealed record CoordinatePlannerLine(
    string Key,
    string Label,
    CoordinatePlannerLineKind Kind,
    Point2 StartWorld,
    Point2 EndWorld,
    Point2 SafeStartWorld,
    Point2 SafeEndWorld,
    double StartPixelX,
    double StartPixelY,
    double EndPixelX,
    double EndPixelY,
    double StartMachineX,
    double StartMachineY,
    double EndMachineX,
    double EndMachineY,
    double SafeStartMachineX,
    double SafeStartMachineY,
    double SafeEndMachineX,
    double SafeEndMachineY);

/// <summary>A generated rectangle with raw and safety-adjusted edges.</summary>
/// <param name="Key">The generated rectangle key.</param>
/// <param name="Label">The display label.</param>
/// <param name="Kind">The recipe category.</param>
/// <param name="WorldBounds">The raw rectangle in world coordinates.</param>
/// <param name="SafeWorldBounds">The safety-adjusted rectangle in world coordinates.</param>
/// <param name="PixelLeft">The left edge in pixels.</param>
/// <param name="PixelTop">The top edge in pixels, increasing downward.</param>
/// <param name="PixelRight">The right edge in pixels.</param>
/// <param name="PixelBottom">The bottom edge in pixels, increasing downward.</param>
/// <param name="MachineLeft">The left edge in machine millimeters.</param>
/// <param name="MachineTop">The top edge in machine millimeters, increasing downward.</param>
/// <param name="MachineRight">The right edge in machine millimeters.</param>
/// <param name="MachineBottom">The bottom edge in machine millimeters, increasing downward.</param>
/// <param name="SafeMachineLeft">The safety-adjusted left edge in machine millimeters.</param>
/// <param name="SafeMachineTop">The safety-adjusted top edge in machine millimeters.</param>
/// <param name="SafeMachineRight">The safety-adjusted right edge in machine millimeters.</param>
/// <param name="SafeMachineBottom">The safety-adjusted bottom edge in machine millimeters.</param>
public sealed record CoordinatePlannerRectangle(
    string Key,
    string Label,
    CoordinatePlannerRectangleKind Kind,
    Rect2 WorldBounds,
    Rect2 SafeWorldBounds,
    double PixelLeft,
    double PixelTop,
    double PixelRight,
    double PixelBottom,
    double MachineLeft,
    double MachineTop,
    double MachineRight,
    double MachineBottom,
    double SafeMachineLeft,
    double SafeMachineTop,
    double SafeMachineRight,
    double SafeMachineBottom);

/// <summary>Geometry ready for the coordinate planner and artifact exports.</summary>
/// <param name="ActiveAreaBounds">The active-area bounds in world coordinates.</param>
/// <param name="CopperPillarRadiusMachine">The nonnegative pillar radius in machine millimeters.</param>
/// <param name="WorldPillarRadiusX">The pillar radius projected onto the world X axis.</param>
/// <param name="WorldPillarRadiusY">The pillar radius projected onto the world Y axis.</param>
/// <param name="Points">Generated corners, array dots and custom points.</param>
/// <param name="Lines">Generated guides, array edges and custom paths.</param>
/// <param name="Rectangles">Generated BIST rectangles; empty when disabled.</param>
public sealed record CoordinatePlannerSnapshot(
    Rect2 ActiveAreaBounds,
    double CopperPillarRadiusMachine,
    double WorldPillarRadiusX,
    double WorldPillarRadiusY,
    IReadOnlyList<CoordinatePlannerPoint> Points,
    IReadOnlyList<CoordinatePlannerLine> Lines,
    IReadOnlyList<CoordinatePlannerRectangle> Rectangles);
