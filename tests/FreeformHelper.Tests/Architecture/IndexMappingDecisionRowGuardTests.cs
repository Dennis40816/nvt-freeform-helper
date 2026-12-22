using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class IndexMappingDecisionRowGuardTests
{
    [Fact]
    public void DecisionRows_AreBuiltOnlyFromAnIssueOrAMaskAuditRow()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"new\s+IndexMappingDecisionRowViewModel\s*\("))
            .ToArray();

        // A third constructor call means the field list is being copied again.
        Assert.True(places.Length <= 2, string.Join(Environment.NewLine, places));
    }
}
