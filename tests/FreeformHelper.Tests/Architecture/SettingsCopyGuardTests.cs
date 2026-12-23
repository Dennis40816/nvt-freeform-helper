using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class SettingsCopyGuardTests
{
    [Fact]
    public void HandWrittenSettingsCopies_OnlyGoDown()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"\b(\w+) = source\.\1\b"))
            .Where(static place => place.Contains("AppGeneralPersistenceCoordinator", StringComparison.Ordinal))
            .ToArray();

        // The view is copied with the options of the settings file. The three left copy part of the import settings.
        Assert.True(places.Length == 3, $"{places.Length} places:{Environment.NewLine}{string.Join(Environment.NewLine, places)}");
    }
}
