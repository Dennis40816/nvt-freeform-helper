using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class SettingsSectionParsingGuardTests
{
    [Fact]
    public void SettingsSectionParsingCountCanOnlyGoDown()
    {
        // Ratchet: lower this ceiling when parsing is removed; never increase it.
        const int maxParsers = 1;
        const string sectionType = @"(?:global::)?(?:\w+\s*\.\s*)*SettingsWindowSection\b";
        var parsers = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(
                @"\b(?:TryParse|Parse)\s*(?:<\s*" + sectionType + @"\s*>\s*\(|\(\s*typeof\s*\(\s*" + sectionType + @"\s*\))"))
            .ToArray();

        Assert.True(parsers.Length <= maxParsers,
            $"SettingsWindowSection parsing must have at most {maxParsers} implementation. Found {parsers.Length}: " +
            string.Join(", ", parsers));
    }
}
