using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class CadMatchDetailTextGuardTests
{
    [Theory]
    [InlineData("""Regular:\s*\{string\.Join""")]
    [InlineData("""\(regId\s*\{""")]
    public void CadMatchDetailFragments_HaveAtMostOneImplementation(string fragment)
    {
        var pattern = ArchitectureSource.Pattern(fragment);
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => pattern.Matches(source.Text).Select(match => source.Location(match.Index))).ToArray();
        Assert.True(places.Length <= 1, "CAD match detail text must have at most one implementation: " + string.Join(", ", places));
    }
}
