using System.Globalization;
using System.Text;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Export;

/// <summary>
/// Exports CAD pads to a minimal ASCII DXF document using LWPOLYLINE entities.
/// </summary>
public static class DxfExportWriter
{
    private static readonly CultureInfo _invariant = CultureInfo.InvariantCulture;

    internal static Action? Formatting { get; set; }

    /// <summary>Formats the selected pads as a complete ASCII DXF document.</summary>
    public static string ExportAscii(IReadOnlyList<CadPad> pads)
    {
        ArgumentNullException.ThrowIfNull(pads);
        Formatting?.Invoke();
        var sb = new StringBuilder(capacity: Math.Max(512, pads.Count * 128));
        AppendDocumentStart(sb);

        foreach (var pad in pads)
        {
            AppendPad(sb, pad);
        }

        AppendDocumentEnd(sb);
        return sb.ToString();
    }

    private static void AppendDocumentStart(StringBuilder sb)
    {
        sb.AppendLine("0");
        sb.AppendLine("SECTION");
        sb.AppendLine("2");
        sb.AppendLine("HEADER");
        sb.AppendLine("0");
        sb.AppendLine("ENDSEC");
        sb.AppendLine("0");
        sb.AppendLine("SECTION");
        sb.AppendLine("2");
        sb.AppendLine("ENTITIES");
    }

    private static void AppendDocumentEnd(StringBuilder sb)
    {
        sb.AppendLine("0");
        sb.AppendLine("ENDSEC");
        sb.AppendLine("0");
        sb.AppendLine("EOF");
    }

    private static void AppendPad(StringBuilder sb, CadPad pad)
    {
        var vertices = NormalizeVertices(pad.Polygon.Vertices);
        if (vertices.Count < 3)
        {
            return;
        }

        sb.AppendLine("0");
        sb.AppendLine("LWPOLYLINE");
        sb.AppendLine("8");
        sb.AppendLine(string.IsNullOrWhiteSpace(pad.Layer) ? "0" : pad.Layer);
        sb.AppendLine("90");
        sb.AppendLine(vertices.Count.ToString(_invariant));
        sb.AppendLine("70");
        sb.AppendLine("1");

        foreach (var vertex in vertices)
        {
            sb.AppendLine("10");
            sb.AppendLine(vertex.X.ToString("0.###########", _invariant));
            sb.AppendLine("20");
            sb.AppendLine(vertex.Y.ToString("0.###########", _invariant));
        }
    }

    /// <summary>Copies export vertices, removing the closing point only when its distance to the first is below 1e-9.</summary>
    public static List<Point2> NormalizeVertices(IReadOnlyList<Point2> source)
    {
        var vertices = source.ToList();
        if (vertices.Count < 2)
        {
            return vertices;
        }

        if (vertices[0].DistanceTo(vertices[^1]) < 1e-9)
        {
            vertices.RemoveAt(vertices.Count - 1);
        }

        return vertices;
    }
}
