using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class IndexMappingDecisionRowGuardTests
{
    [Fact]
    public void DecisionRows_AreBuiltOnlyFromAnIssueOrAMaskAuditRow()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs").ToArray();

        var places = sources
            .SelectMany(source => source.Find(@"new\s+IndexMappingDecisionRowViewModel\s*\("))
            .ToArray();
        // Inside the class a target-typed "new(" would call the constructor without naming the type.
        var targetTyped = sources
            .SelectMany(source => source.Find(@"(return|=>)\s*new\s*\("))
            .Where(place => place.Contains("IndexMappingDecisionRowViewModel.cs", StringComparison.Ordinal))
            .ToArray();

        // A third constructor call means the field list is being copied again.
        Assert.Equal(2, places.Length);
        Assert.Empty(targetTyped);
    }
}
