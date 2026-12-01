using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class CsvQuotingGuardTests
{
    [Fact]
    public void CsvQuoteDoubling_HasAtMostOneImplementation()
    {
        var pattern = ArchitectureSource.Pattern("""\.Replace\s*\(\s*"\\""\s*,\s*"\\"\\""\s*[,)]""");
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => pattern.Matches(source.Text).Select(match => source.Location(match.Index))).ToArray();
        Assert.True(places.Length <= 1, "CSV quote doubling must have at most one implementation: " + string.Join(", ", places));
    }
}
