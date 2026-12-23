using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class RuntimeQueryArgumentGuardTests
{
    [Fact]
    public void MissingArgumentText_HasOneImplementation()
    {
        var pattern = ArchitectureSource.Pattern("is required for query");
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => pattern.Matches(source.Text).Select(match => source.Location(match.Index))).ToArray();

        var place = Assert.Single(places);
        Assert.Contains("RuntimeQueryCommandArguments.cs", place, StringComparison.Ordinal);
    }

    [Fact]
    public void OptionalIntegerArguments_AreReadThroughOneMethod()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"else\s+if\s*\(\s*\w*[Ee]rror\s*(is\s+not|!=)\s*null\s*\)"))
            .Where(static place => place.Contains("Commands.cs", StringComparison.Ordinal))
            .ToArray();

        Assert.True(places.Length == 0, "Use ReadOptionalInt: " + string.Join(", ", places));
    }
}
