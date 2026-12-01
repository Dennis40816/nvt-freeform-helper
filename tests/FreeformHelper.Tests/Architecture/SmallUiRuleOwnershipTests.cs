using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class SmallUiRuleOwnershipTests
{
    [Fact]
    public void SharedRules_HaveOneOwnerInApplication()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs");
        string[] types = ["CoordinatePlannerArrayHandleMath", "NotchExportFilterQueryComposer", "LayerFilterUseCase", "LayerFilterResult"];
        foreach (var type in types)
        {
            var declarations = sources.SelectMany(source => source.Find(@"\b(?:class|record)\s+" + type + @"\b")).ToArray();
            var declaration = Assert.Single(declarations);
            Assert.StartsWith("src/FreeformHelper.Application/", declaration, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void FilterBuilderWindow_DoesNotOwnQueryCompositionHelpers()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .Where(static source => source.Path.StartsWith("src/FreeformHelper.UI/Views/NotchExportFilterBuilderWindow.", StringComparison.Ordinal));
        Assert.All(sources, static source => Assert.Empty(source.Find(@"\b(?:Append|NeedsQuote)\s*\(")));
    }
}
