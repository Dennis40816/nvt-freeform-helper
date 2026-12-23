using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class SettingsCopyGuardTests
{
    [Fact]
    public void HandWrittenSettingsCopies_OnlyGoDown()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"\b(\w+) = \w+\.\1\b(?!\s*[.(])"))
            .Where(static place => place.Contains("AppGeneralPersistenceCoordinator", StringComparison.Ordinal))
            .ToArray();

        // The view copies itself. The three lines left copy part of the import settings.
        Assert.True(places.Length == 3, $"{places.Length} places:{Environment.NewLine}{string.Join(Environment.NewLine, places)}");
    }
}
