using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FreeformHelper.Application.Export;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

/// <summary>The shape represented by an artifact row.</summary>
public enum CoordinateArtifactGeometryKind
{
    /// <summary>A single coordinate with no endpoint.</summary>
    Point,
    /// <summary>A start and end coordinate.</summary>
    Line,
    /// <summary>Opposite corners describing a rectangle.</summary>
    Rectangle,
}

/// <summary>Coordinate rows and the bounds used to generate them.</summary>
/// <param name="ActiveAreaBounds">The active-area bounds in world coordinates.</param>
/// <param name="GuideBounds">The guide bounds in world coordinates.</param>
/// <param name="ActiveAreaSourceText">The displayed active-area source.</param>
/// <param name="GuideSourceText">The displayed guide source.</param>
/// <param name="Rows">The rows in recipe order.</param>
public sealed record CoordinateArtifactSnapshot(
    Rect2 ActiveAreaBounds,
    Rect2 GuideBounds,
    string ActiveAreaSourceText,
    string GuideSourceText,
    IReadOnlyList<CoordinateArtifactRow> Rows);

/// <summary>One coordinate artifact for display, copying and export.</summary>
/// <param name="Key">The generated geometry key.</param>
/// <param name="Label">The displayed geometry label.</param>
/// <param name="Kind">The readable shape category.</param>
/// <param name="Recipe">The readable generating recipe.</param>
/// <param name="GeometryKind">The shape used to interpret the coordinates.</param>
/// <param name="SortOrder">The zero-based position in the generated row sequence.</param>
/// <param name="PixelX">The starting X in pixels.</param>
/// <param name="PixelY">The starting Y in pixels, increasing downward.</param>
/// <param name="PixelEndX">The ending X in pixels, or null for a point.</param>
/// <param name="PixelEndY">The ending Y in pixels, or null for a point.</param>
/// <param name="MachineX">The starting X in machine millimeters.</param>
/// <param name="MachineY">The starting Y in machine millimeters, increasing downward.</param>
/// <param name="MachineEndX">The ending X in machine millimeters, or null for a point.</param>
/// <param name="MachineEndY">The ending Y in machine millimeters, or null for a point.</param>
/// <param name="SafeMachineX">The safety-adjusted starting X in machine millimeters.</param>
/// <param name="SafeMachineY">The safety-adjusted starting Y in machine millimeters.</param>
/// <param name="SafeMachineEndX">The safety-adjusted ending X in machine millimeters, or null for a point.</param>
/// <param name="SafeMachineEndY">The safety-adjusted ending Y in machine millimeters, or null for a point.</param>
/// <param name="WorldX">The starting X in world coordinates.</param>
/// <param name="WorldY">The starting Y in world coordinates, increasing upward.</param>
/// <param name="WorldEndX">The ending X in world coordinates, or null for a point.</param>
/// <param name="WorldEndY">The ending Y in world coordinates, or null for a point.</param>
/// <param name="Unit">The unit label for the pixel, machine and world projections.</param>
/// <param name="SourceBoundsText">The formatted world bounds used for the row.</param>
/// <param name="SourceText">The readable origin of the row geometry.</param>
/// <param name="DetailText">The coordinate detail shown for this row.</param>
public sealed record CoordinateArtifactRow(
    string Key,
    string Label,
    string Kind,
    string Recipe,
    CoordinateArtifactGeometryKind GeometryKind,
    int SortOrder,
    double PixelX,
    double PixelY,
    double? PixelEndX,
    double? PixelEndY,
    double MachineX,
    double MachineY,
    double? MachineEndX,
    double? MachineEndY,
    double SafeMachineX,
    double SafeMachineY,
    double? SafeMachineEndX,
    double? SafeMachineEndY,
    double WorldX,
    double WorldY,
    double? WorldEndX,
    double? WorldEndY,
    string Unit,
    string SourceBoundsText,
    string SourceText,
    string DetailText)
{
    /// <summary>The shape label followed by its generating recipe, for display.</summary>
    [JsonIgnore]
    public string KindRecipeText => $"{Kind} - {Recipe}";

    /// <summary>Pixel coordinates formatted to three decimals, with an endpoint when present.</summary>
    [JsonIgnore]
    public string PixelText => FormatCoordinate(PixelX, PixelY, PixelEndX, PixelEndY);

    /// <summary>Raw machine coordinates in millimeters formatted to three decimals.</summary>
    [JsonIgnore]
    public string MachineText => FormatCoordinate(MachineX, MachineY, MachineEndX, MachineEndY);

    /// <summary>Safety-adjusted machine coordinates in millimeters formatted to three decimals.</summary>
    [JsonIgnore]
    public string SafeMachineText => FormatCoordinate(SafeMachineX, SafeMachineY, SafeMachineEndX, SafeMachineEndY);

    /// <summary>World coordinates formatted to three decimals.</summary>
    [JsonIgnore]
    public string WorldText => FormatCoordinate(WorldX, WorldY, WorldEndX, WorldEndY);

    /// <summary>The raw pixel X used to sort artifact rows.</summary>
    [JsonIgnore]
    public double SortPixelX => PixelX;

    /// <summary>The raw pixel Y used to sort artifact rows.</summary>
    [JsonIgnore]
    public double SortPixelY => PixelY;

    /// <summary>The raw machine X in millimeters used to sort artifact rows.</summary>
    [JsonIgnore]
    public double SortMachineX => MachineX;

    /// <summary>The raw machine Y in millimeters used to sort artifact rows.</summary>
    [JsonIgnore]
    public double SortMachineY => MachineY;

    /// <summary>The safety-adjusted machine X in millimeters used to sort artifact rows.</summary>
    [JsonIgnore]
    public double SortSafeMachineX => SafeMachineX;

    /// <summary>The safety-adjusted machine Y in millimeters used to sort artifact rows.</summary>
    [JsonIgnore]
    public double SortSafeMachineY => SafeMachineY;

    private static string FormatCoordinate(double x, double y, double? endX, double? endY)
    {
        var start = FormatPoint(x, y);
        return endX.HasValue && endY.HasValue
            ? string.Create(CultureInfo.InvariantCulture, $"{start} -> {FormatPoint(endX.Value, endY.Value)}")
            : start;
    }

    private static string FormatPoint(double x, double y) =>
        string.Create(CultureInfo.InvariantCulture, $"({x:0.###}, {y:0.###})");
}

/// <summary>Projects planner geometry into shared display and export rows.</summary>
public static class CoordinateArtifactService
{
    private const string CoordinateUnitText = "pixel/mm/world";

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Builds rows in recipe order. Blank active-area source text uses a default label; blank guide source text uses the active-area label.</summary>
    public static CoordinateArtifactSnapshot BuildSnapshot(
        CoordinatePlannerSnapshot snapshot,
        Rect2 guideBounds,
        string activeAreaSourceText,
        string guideSourceText)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var rows = new List<CoordinateArtifactRow>();
        var sortOrder = 0;
        var activeSource = string.IsNullOrWhiteSpace(activeAreaSourceText)
            ? "AA outline"
            : activeAreaSourceText;
        var guideSource = string.IsNullOrWhiteSpace(guideSourceText)
            ? activeSource
            : guideSourceText;
        var activeBoundsText = FormatBounds(snapshot.ActiveAreaBounds);
        var guideBoundsText = FormatBounds(guideBounds);

        foreach (var point in snapshot.Points.Where(static point => point.Kind == CoordinatePlannerPointKind.AaCorner))
        {
            rows.Add(BuildPointArtifactRow(point, "AA corners", "Point", activeSource, activeBoundsText, sortOrder++));
        }

        foreach (var rect in snapshot.Rectangles)
        {
            rows.Add(BuildRectangleArtifactRow(rect, "BIST rectangle", "Rect", activeSource, activeBoundsText, sortOrder++));
        }

        foreach (var point in snapshot.Points.Where(static point => point.Kind == CoordinatePlannerPointKind.BistCorner))
        {
            rows.Add(BuildPointArtifactRow(point, "BIST rectangle", "Point", activeSource, activeBoundsText, sortOrder++));
        }

        foreach (var line in snapshot.Lines.Where(static line => line.Kind == CoordinatePlannerLineKind.HorizontalGuide))
        {
            rows.Add(BuildLineArtifactRow(line, "Horizontal guides", "Line", guideSource, guideBoundsText, sortOrder++));
        }

        foreach (var line in snapshot.Lines.Where(static line => line.Kind == CoordinatePlannerLineKind.VerticalGuide))
        {
            rows.Add(BuildLineArtifactRow(line, "Vertical guides", "Line", guideSource, guideBoundsText, sortOrder++));
        }

        AddCustomArtifactRows(rows, snapshot, activeBoundsText, ref sortOrder);

        return new CoordinateArtifactSnapshot(
            snapshot.ActiveAreaBounds,
            guideBounds,
            activeSource,
            guideSource,
            rows);
    }

    private static void AddCustomArtifactRows(
        List<CoordinateArtifactRow> rows,
        CoordinatePlannerSnapshot snapshot,
        string activeBoundsText,
        ref int sortOrder)
    {
        foreach (var line in snapshot.Lines.Where(static line => line.Kind == CoordinatePlannerLineKind.CustomArrayEdge))
        {
            rows.Add(BuildLineArtifactRow(line, "4-point array", "Line", "4-point array reference", activeBoundsText, sortOrder++));
        }

        foreach (var point in snapshot.Points.Where(static point => point.Kind == CoordinatePlannerPointKind.CustomArrayCorner))
        {
            rows.Add(BuildPointArtifactRow(point, "4-point array", "Point", "4-point array reference", activeBoundsText, sortOrder++));
        }

        foreach (var point in snapshot.Points.Where(static point => point.Kind == CoordinatePlannerPointKind.CustomArrayDot))
        {
            rows.Add(BuildPointArtifactRow(point, "4-point array", "Dot", "4-point array reference", activeBoundsText, sortOrder++));
        }

        foreach (var point in snapshot.Points.Where(static point => point.Kind == CoordinatePlannerPointKind.CustomPoint))
        {
            rows.Add(BuildPointArtifactRow(point, "Custom point", "Point", "Custom coordinate recipe", activeBoundsText, sortOrder++));
        }

        foreach (var line in snapshot.Lines.Where(static line => line.Kind == CoordinatePlannerLineKind.CustomPath))
        {
            rows.Add(BuildLineArtifactRow(line, "Custom path", "Path", "Custom coordinate recipe", activeBoundsText, sortOrder++));
        }

        foreach (var point in snapshot.Points.Where(static point => point.Kind == CoordinatePlannerPointKind.CustomPathStep))
        {
            rows.Add(BuildPointArtifactRow(point, "Custom path", "Step", "Custom coordinate recipe", activeBoundsText, sortOrder++));
        }
    }

    /// <summary>Exports all snapshot rows as CSV with a header.</summary>
    public static string ExportCsv(CoordinateArtifactSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return ExportCsv(snapshot.Rows);
    }

    /// <summary>Exports rows in enumeration order as CSV with a header. Empty input yields the header only.</summary>
    public static string ExportCsv(IEnumerable<CoordinateArtifactRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var builder = new StringBuilder();
        builder.AppendLine("key,label,kind,recipe,geometry,pixel_x,pixel_y,pixel_end_x,pixel_end_y,machine_x,machine_y,machine_end_x,machine_end_y,safe_machine_x,safe_machine_y,safe_machine_end_x,safe_machine_end_y,world_x,world_y,world_end_x,world_end_y,unit,source_bounds,source,detail");
        foreach (var row in rows)
        {
            CsvField.Append(builder, row.Key);
            CsvField.Append(builder, row.Label);
            CsvField.Append(builder, row.Kind);
            CsvField.Append(builder, row.Recipe);
            CsvField.Append(builder, row.GeometryKind.ToString());
            AppendCsvCell(builder, row.PixelX);
            AppendCsvCell(builder, row.PixelY);
            AppendCsvCell(builder, row.PixelEndX);
            AppendCsvCell(builder, row.PixelEndY);
            AppendCsvCell(builder, row.MachineX);
            AppendCsvCell(builder, row.MachineY);
            AppendCsvCell(builder, row.MachineEndX);
            AppendCsvCell(builder, row.MachineEndY);
            AppendCsvCell(builder, row.SafeMachineX);
            AppendCsvCell(builder, row.SafeMachineY);
            AppendCsvCell(builder, row.SafeMachineEndX);
            AppendCsvCell(builder, row.SafeMachineEndY);
            AppendCsvCell(builder, row.WorldX);
            AppendCsvCell(builder, row.WorldY);
            AppendCsvCell(builder, row.WorldEndX);
            AppendCsvCell(builder, row.WorldEndY);
            CsvField.Append(builder, row.Unit);
            CsvField.Append(builder, row.SourceBoundsText);
            CsvField.Append(builder, row.SourceText);
            CsvField.Append(builder, row.DetailText, endOfRow: true);
        }

        return builder.ToString();
    }

    /// <summary>Exports the snapshot as indented JSON with textual geometry kinds.</summary>
    public static string ExportJson(CoordinateArtifactSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return JsonSerializer.Serialize(snapshot, _jsonOptions);
    }

    /// <summary>Returns a tab-separated display table with a header. Empty input yields the header only.</summary>
    public static string ExportClipboardTable(IEnumerable<CoordinateArtifactRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var builder = new StringBuilder();
        builder.AppendLine("Label\tKind\tRecipe\tPixel\tMachine\tSafe machine\tWorld\tSource bounds\tSource");
        foreach (var row in rows)
        {
            builder
                .Append(row.Label).Append('\t')
                .Append(row.Kind).Append('\t')
                .Append(row.Recipe).Append('\t')
                .Append(row.PixelText).Append('\t')
                .Append(row.MachineText).Append('\t')
                .Append(row.SafeMachineText).Append('\t')
                .Append(row.WorldText).Append('\t')
                .Append(row.SourceBoundsText).Append('\t')
                .Append(row.SourceText)
                .AppendLine();
        }

        return builder.ToString();
    }

    private static CoordinateArtifactRow BuildPointArtifactRow(
        CoordinatePlannerPoint point,
        string recipe,
        string kind,
        string sourceText,
        string sourceBoundsText,
        int sortOrder)
    {
        var pixelText = FormatPoint(point.PixelX, point.PixelY);
        var machineText = FormatPoint(point.MachineX, point.MachineY);
        var safeMachineText = FormatPoint(point.SafeMachineX, point.SafeMachineY);
        var worldText = FormatPoint(point.World.X, point.World.Y);

        return new CoordinateArtifactRow(
            point.Key,
            point.Label,
            kind,
            recipe,
            CoordinateArtifactGeometryKind.Point,
            sortOrder,
            point.PixelX,
            point.PixelY,
            null,
            null,
            point.MachineX,
            point.MachineY,
            null,
            null,
            point.SafeMachineX,
            point.SafeMachineY,
            null,
            null,
            point.World.X,
            point.World.Y,
            null,
            null,
            CoordinateUnitText,
            sourceBoundsText,
            sourceText,
            $"Pixel {pixelText}; machine {machineText}; safe {safeMachineText}; world {worldText}.");
    }

    private static CoordinateArtifactRow BuildLineArtifactRow(
        CoordinatePlannerLine line,
        string recipe,
        string kind,
        string sourceText,
        string sourceBoundsText,
        int sortOrder)
    {
        var pixelText = FormatSegment(line.StartPixelX, line.StartPixelY, line.EndPixelX, line.EndPixelY);
        var machineText = FormatSegment(line.StartMachineX, line.StartMachineY, line.EndMachineX, line.EndMachineY);
        var safeMachineText = FormatSegment(line.SafeStartMachineX, line.SafeStartMachineY, line.SafeEndMachineX, line.SafeEndMachineY);
        var worldText = FormatSegment(line.StartWorld.X, line.StartWorld.Y, line.EndWorld.X, line.EndWorld.Y);

        return new CoordinateArtifactRow(
            line.Key,
            line.Label,
            kind,
            recipe,
            CoordinateArtifactGeometryKind.Line,
            sortOrder,
            line.StartPixelX,
            line.StartPixelY,
            line.EndPixelX,
            line.EndPixelY,
            line.StartMachineX,
            line.StartMachineY,
            line.EndMachineX,
            line.EndMachineY,
            line.SafeStartMachineX,
            line.SafeStartMachineY,
            line.SafeEndMachineX,
            line.SafeEndMachineY,
            line.StartWorld.X,
            line.StartWorld.Y,
            line.EndWorld.X,
            line.EndWorld.Y,
            CoordinateUnitText,
            sourceBoundsText,
            sourceText,
            $"Source {sourceText}; bounds {sourceBoundsText}; pixel {pixelText}; machine {machineText}; safe {safeMachineText}; world {worldText}.");
    }

    private static CoordinateArtifactRow BuildRectangleArtifactRow(
        CoordinatePlannerRectangle rect,
        string recipe,
        string kind,
        string sourceText,
        string sourceBoundsText,
        int sortOrder)
    {
        var pixelText = FormatSegment(rect.PixelLeft, rect.PixelTop, rect.PixelRight, rect.PixelBottom);
        var machineText = FormatSegment(rect.MachineLeft, rect.MachineTop, rect.MachineRight, rect.MachineBottom);
        var safeMachineText = FormatSegment(rect.SafeMachineLeft, rect.SafeMachineTop, rect.SafeMachineRight, rect.SafeMachineBottom);
        var worldText = FormatSegment(rect.WorldBounds.MinX, rect.WorldBounds.MaxY, rect.WorldBounds.MaxX, rect.WorldBounds.MinY);

        return new CoordinateArtifactRow(
            rect.Key,
            rect.Label,
            kind,
            recipe,
            CoordinateArtifactGeometryKind.Rectangle,
            sortOrder,
            rect.PixelLeft,
            rect.PixelTop,
            rect.PixelRight,
            rect.PixelBottom,
            rect.MachineLeft,
            rect.MachineTop,
            rect.MachineRight,
            rect.MachineBottom,
            rect.SafeMachineLeft,
            rect.SafeMachineTop,
            rect.SafeMachineRight,
            rect.SafeMachineBottom,
            rect.WorldBounds.MinX,
            rect.WorldBounds.MaxY,
            rect.WorldBounds.MaxX,
            rect.WorldBounds.MinY,
            CoordinateUnitText,
            sourceBoundsText,
            sourceText,
            $"Source {sourceText}; bounds {sourceBoundsText}; pixel {pixelText}; machine {machineText}; safe {safeMachineText}; world {worldText}.");
    }

    private static void AppendCsvCell(StringBuilder builder, double value, bool endOfRow = false) =>
        CsvField.Append(builder, FormatNumber(value), endOfRow);

    private static void AppendCsvCell(StringBuilder builder, double? value, bool endOfRow = false) =>
        CsvField.Append(builder, value.HasValue ? FormatNumber(value.Value) : string.Empty, endOfRow);

    private static string FormatBounds(Rect2 bounds) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"({bounds.MinX:0.###}, {bounds.MinY:0.###}) -> ({bounds.MaxX:0.###}, {bounds.MaxY:0.###})");

    private static string FormatPoint(double x, double y) =>
        string.Create(CultureInfo.InvariantCulture, $"({x:0.###}, {y:0.###})");

    private static string FormatSegment(double startX, double startY, double endX, double endY) =>
        string.Create(CultureInfo.InvariantCulture, $"({startX:0.###}, {startY:0.###}) -> ({endX:0.###}, {endY:0.###})");

    private static string FormatNumber(double value) =>
        value.ToString("0.######", CultureInfo.InvariantCulture);
}
