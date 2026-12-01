using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class PolygonDrawingGuardTests
{
    [Fact]
    public void PolygonDrawing_HasOneGeometryBuilderAndOneNotchDrawingLoop()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs");
        // Count path construction sites in domain-polygon source, regardless of helper names or return types.
        // Screen-space annotation arrows have no Polygon2 input and remain a separate concept.
        var builders = sources
            .Where(source => ArchitectureSource.Pattern(@"\bPolygon2\b").IsMatch(source.Code))
            .SelectMany(source => source.Find(@"\.\s*BeginFigure\s*\("))
            .ToArray();
        Assert.True(builders.Length == 1,
            "Polygon2 path construction must have one implementation: " + string.Join(", ", builders));

        var notch = Assert.Single(sources, source => source.Path.EndsWith(
            "/PadCanvas.Rendering.NotchPreview.cs", StringComparison.Ordinal));
        Assert.Single(notch.Find(@"\.\s*DrawGeometry\s*\("));
    }
}
