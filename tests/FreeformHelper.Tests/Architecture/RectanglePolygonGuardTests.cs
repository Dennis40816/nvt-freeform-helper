// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class RectanglePolygonGuardTests
{
    [Fact]
    public void HandTypedRectangles_InTests_DoNotGrow()
    {
        // A Polygon2 built from (minX, minY), (maxX, minY), (maxX, maxY), (minX, maxY), the order CreateRect uses.
        // Point lists that are not polygons, such as saved vertices, are not matched.
        const string Start =
            @"(?:new\s+Polygon2\(|\bPolygon2\s+\w+\([^()]*\)\s*=>\s*new\()\s*(?:\[|new(?:\s+Point2)?\s*\[\s*\]\s*\{)\s*";
        const string Point = @"new\s+Point2\(\s*";
        const string Argument = @"(?:[^(),\[\]{}]|\((?>[^()]|\((?<d>)|\)(?<-d>))*(?(d)(?!))\)|\[[^\[\]]*\])+?";
        var pattern =
            Start + Point + $@"(?<x0>{Argument})\s*,\s*(?<y0>{Argument})\s*\)\s*,\s*" +
            Point + $@"(?<x1>{Argument})\s*,\s*\k<y0>\s*\)\s*,\s*" +
            Point + $@"\k<x1>\s*,\s*(?<y1>{Argument})\s*\)\s*,\s*" +
            Point + @"\k<x0>\s*,\s*\k<y1>\s*\)\s*,?\s*[\]}]";

        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs", "tests")
            .SelectMany(source => source.Find(pattern)).ToArray();

        // The shared helper, and one copy in each of four canvas test files that another open pull request edits.
        // Only lower this number.
        Assert.True(places.Length <= 5,
            "Use TestGeometryFactory.CreateRect: " + string.Join(", ", places));
    }
}
