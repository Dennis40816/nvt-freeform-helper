using Avalonia;
using Avalonia.Media;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.UI.Controls;

internal static class PolygonGeometry
{
    public static StreamGeometry Build(Polygon2 polygon)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var vertices = polygon.Vertices;
        context.BeginFigure(new Point(vertices[0].X, vertices[0].Y), isFilled: true);
        for (var i = 1; i < vertices.Length; i++)
        {
            context.LineTo(new Point(vertices[i].X, vertices[i].Y));
        }
        context.EndFigure(isClosed: true);
        return geometry;
    }
}
