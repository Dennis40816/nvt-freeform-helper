using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class NotchToFullDiagnosticParserGuardTests
{
    [Fact]
    public void ToFullDiagnosticRows_HaveAtMostOneParser()
    {
        var pattern = ArchitectureSource.Pattern("""\.Groups\s*\[\s*"reach"\s*\]""");
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => pattern.Matches(source.Text).Select(match => source.Location(match.Index))).ToArray();
        Assert.True(places.Length <= 1, "To Full diagnostic rows must have at most one parser: " + string.Join(", ", places));
    }
}
