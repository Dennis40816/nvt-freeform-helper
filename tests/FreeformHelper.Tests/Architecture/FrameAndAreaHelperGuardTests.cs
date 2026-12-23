using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class FrameAndAreaHelperGuardTests
{
    [Fact]
    public void LumaWeightsLiveInTheSharedFrameReader()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs", "tests")
            .SelectMany(source => source.Find(@"0\.299\s*\*"));

        var place = Assert.Single(places);
        Assert.StartsWith("tests/FreeformHelper.Tests/TestInfrastructure/FramePixels.cs:", place, StringComparison.Ordinal);
    }

    [Fact]
    public void NoTestAddsUpRectCoverageByItself()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs", "tests")
            .SelectMany(source => source.Find(@"(\+=\s*|Sum\([^)]*)Polygon2\.IntersectionAreaWithRect"));

        var place = Assert.Single(places);
        Assert.StartsWith("tests/FreeformHelper.Tests/TestInfrastructure/TestGeometryFactory.cs:", place, StringComparison.Ordinal);
    }
}
