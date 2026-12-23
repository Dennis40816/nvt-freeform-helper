using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class RecordSetterGuardTests
{
    [Fact]
    public void HandWrittenRecordSetters_OnlyGoDown()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"with\s*\{\s*\w+\s*=\s*value\s*\}"))
            .Where(static place => place.Contains("FreeformHelper.UI", StringComparison.Ordinal))
            .ToArray();

        // A new record-backed property goes through OwnerProperty. Lower this number as setters move to it.
        Assert.True(places.Length == 57, $"{places.Length} places:{Environment.NewLine}{string.Join(Environment.NewLine, places)}");
    }
}
