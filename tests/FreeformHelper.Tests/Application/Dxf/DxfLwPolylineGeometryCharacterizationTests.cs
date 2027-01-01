using System.Globalization;
using System.Text;
using FreeformHelper.Application.Export;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;
using static FreeformHelper.Tests.DxfPadImporterMalformedInputTests;

namespace FreeformHelper.Tests;

/// <summary>
/// Checks polyline arcs and characterizes the unchanged extrusion behavior (issue #64, finding D03).
/// The class joins the serial collection because the importer keeps a process-wide tokenization
/// counter that other tests read.
/// </summary>
[Collection("HeadlessUiSerial")]
public sealed class DxfLwPolylineGeometryCharacterizationTests
{
    private const double SquareSide = 10d;
    private const double HalfCircleArea = Math.PI * 5d * 5d / 2d;

    [Theory]
    [InlineData(1d)]
    [InlineData(-1d)]
    public void Import_SemicircleOnOneSide_AddsOrSubtractsItsArea(double bulge)
    {
        // On a counterclockwise square a positive semicircle extends outwards.
        var set = ImportWithFirstBulge(
            [.. SectionHeader("ENTITIES"), .. ClosedSquare("PAD", 0, 0, SquareSide), .. SectionEnd(), "0", "EOF"],
            bulge);

        Assert.Equal((SquareSide * SquareSide) + (bulge * HalfCircleArea), Assert.Single(set.Pads).Area, 2);
    }

    [Fact]
    public void Import_ResidualBulge_PreservesStraightOutline()
    {
        var lines = new List<string>(
            [.. SectionHeader("ENTITIES"), .. ClosedSquare("PAD", 100, 100, SquareSide), .. SectionEnd(), "0", "EOF"]);
        var expected = Assert.Single(Import(lines).Pads).Polygon.Vertices;
        var actual = Assert.Single(ImportWithFirstBulge(lines, 1e-17).Pads).Polygon.Vertices;

        Assert.Equal(expected.Length, actual.Length);
        Assert.Equal<Point2>(expected, actual);
    }

    [Fact]
    public void Import_TwoSemicirclesIncludingClosingEdge_FormsCircularPad()
    {
        var set = Import([.. SectionHeader("ENTITIES"), .. TwoSemicircles(), .. SectionEnd(), "0", "EOF"]);

        Assert.Equal(2 * HalfCircleArea, Assert.Single(set.Pads).Area, 2);
    }

    [Fact]
    public void Import_ArcOnlyOutlines_PreservesSavedPadIdsAcrossNestedInserts()
    {
        var set = Import(
        [
            .. SectionHeader("BLOCKS"), "0", "BLOCK", "2", "CELL",
            // A repeated closing vertex still leaves only two original vertices.
            "0", "POLYLINE", "70", "1",
            "0", "VERTEX", "10", "0", "20", "0", "42", "1",
            "0", "VERTEX", "10", "10", "20", "0", "42", "1",
            "0", "VERTEX", "10", "0", "20", "0", "0", "SEQEND",
            // The old importer kept this square even though it ignored its curved side.
            .. ClosedSquare("PAD", 12, 0, 2), "42", "1", "0", "ENDBLK",
            "0", "BLOCK", "2", "ROW", "0", "INSERT", "2", "CELL", "0", "ENDBLK", .. SectionEnd(),
            .. SectionHeader("ENTITIES"), .. TwoSemicircles(),
            .. ClosedSquare("PAD", 12, 0, 2), .. ClosedSquare("PAD", 16, 0, 2),
            "0", "INSERT", "2", "ROW", "10", "20", "70", "2", "44", "20",
            .. SectionEnd(), "0", "EOF",
        ]);

        // Saved edits address the four original pads by id. Identify each outline by its right edge.
        Assert.Equal(
            [(0, 14d), (1, 18d), (2, 34d), (3, 54d), (4, 10d), (5, 30d), (6, 50d)],
            set.Pads.Select(static pad => (pad.Id, Math.Round(pad.Bounds.MaxX, 6))));
    }

    [Fact]
    public void Import_LegacyQuarterCircleInBlock_AppliesInsertScaleToArc()
    {
        var set = Import(
        [
            .. SectionHeader("BLOCKS"), "0", "BLOCK", "2", "SECTOR",
            "0", "POLYLINE", "70", "1",
            "0", "VERTEX", "10", "0", "20", "0",
            "0", "VERTEX", "10", "5", "20", "0", "42", Number(Math.Tan(Math.PI / 8)),
            "0", "VERTEX", "10", "0", "20", "5",
            "0", "SEQEND", "0", "ENDBLK", .. SectionEnd(),
            .. SectionHeader("ENTITIES"), "0", "INSERT", "2", "SECTOR", "42", "2",
            .. SectionEnd(), "0", "EOF",
        ]);

        // Doubling the height doubles the area of the quarter disk.
        Assert.Equal(HalfCircleArea, Assert.Single(set.Pads).Area, 2);
    }

    [Fact]
    public void Import_StraightRectangleAndTriangle_PreservesExportBytes()
    {
        var straight = new CadPadSet(
        [
            TestGeometryFactory.CreateCadPad(0, "PAD", 0, 0, 8, 2),
            new CadPad(1, "", "PAD", new Polygon2([new(9, 0), new(12, 0), new(10.5, 3)])),
        ]);
        var original = DxfExportWriter.ExportAscii(straight.Pads);
        var lines = original.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).ToList();
        // Explicit zero on one edge, omitted on the rest.
        var imported = ImportWithFirstBulge(lines, 0);

        Assert.Equal(Encoding.UTF8.GetBytes(original), Encoding.UTF8.GetBytes(DxfExportWriter.ExportAscii(imported.Pads)));
        Assert.Equal(FirmwareBytes(straight, NotchAlgorithmVersion.V21), FirmwareBytes(imported, NotchAlgorithmVersion.V21));
        Assert.Equal(FirmwareBytes(straight, NotchAlgorithmVersion.V22), FirmwareBytes(imported, NotchAlgorithmVersion.V22));
    }

    [Fact]
    public void Import_ExtrusionPointingDown_KeepsTheOcsCoordinates()
    {
        // With extrusion (0, 0, -1) the object coordinates are mirrored in x. The square at
        // x = 100..110 is at x = -110..-100 in the world. The importer keeps 100..110.
        var set = Import(
        [
            .. SectionHeader("ENTITIES"), .. ClosedSquare("PAD", 100, 0, SquareSide),
            "210", "0", "220", "0", "230", "-1", .. SectionEnd(), "0", "EOF",
        ]);

        var bounds = Assert.Single(set.Pads).Polygon.Bounds;
        Assert.Equal(100d, bounds.MinX, 6);
        Assert.Equal(110d, bounds.MaxX, 6);
    }

    private static string[] TwoSemicircles() =>
    [
        "0", "LWPOLYLINE", "70", "1", "90", "2",
        "10", "0", "20", "0", "42", "1",
        "10", "10", "20", "0", "42", "1",
    ];

    private static byte[] FirmwareBytes(CadPadSet cad, NotchAlgorithmVersion version)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid([0, 1, 2], cellWidth: 4, cellHeight: 10);
        var settings = new ProjectSettings();
        settings.Notch.EnabledVersions = [version];
        settings.Notch.EnableToFull = false;
        _ = PadMatcher.Match(cad, grid);
        foreach (var pad in grid.Pads)
        {
            pad.Freeform = FreeformType.XWay;
        }

        var table = new NotchTableGenerator().Generate(cad, grid, settings);
        Assert.NotEmpty(table.Rows);
        return Encoding.UTF8.GetBytes(NotchTableExporter.ExportAsCInitializer(table, cad, grid, settings));
    }

    private static CadPadSet ImportWithFirstBulge(List<string> lines, double bulge)
    {
        lines.InsertRange(lines.IndexOf("20") + 2, ["42", Number(bulge)]);
        return Import(lines);
    }

    private static CadPadSet Import(IReadOnlyList<string> lines)
    {
        using var stream = new MemoryStream(ToBytes(lines));
        return DxfPadImporter.Import(stream);
    }

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
