using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class SmallUiRuleOwnershipTests
{
    [Fact]
    public void SharedRules_HaveOneOwnerInApplication()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs");
        string[] types =
        [
            "DxfExportWriter", "NotchValidationUseCase", "NotchValidationTraceService",
            "CoordinatePlannerArrayHandleMath", "NotchExportFilterQueryComposer", "LayerFilterUseCase", "LayerFilterResult",
            "IndexRangeText", "DxfCombinedGroupReplay", "CoordinatePlannerRequestBuilder", "CoordinatePlannerGeometryInput",
            "CoordinatePlannerGuideInput", "CoordinatePlannerArrayInput", "CoordinatePlannerActiveAreaResolver",
            "CoordinatePlannerActiveAreaSourceKind", "CoordinatePlannerActiveAreaResolution",
            "ProjectOverrideSavePolicy",
        ];
        foreach (var type in types)
        {
            var declarations = sources.SelectMany(source => source
                .Find(@"\b(?:class|struct|interface|enum|record(?:\s+(?:class|struct))?)\s+@?" + type + @"\b")).ToArray();
            var declaration = Assert.Single(declarations);
            Assert.StartsWith("src/FreeformHelper.Application/", declaration, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void FilterBuilderWindow_DoesNotOwnQueryCompositionHelpers()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .Where(static source => source.Path.StartsWith("src/FreeformHelper.UI/Views/NotchExportFilterBuilderWindow.", StringComparison.Ordinal))
            .ToArray();
        Assert.NotEmpty(sources);
        Assert.Contains(sources, static source => source.Find(@"\bNotchExportFilterQueryComposer\s*\.\s*Build\s*\(").Length > 0);
        // The extracted implementation joined query segments and inspected whitespace for quoting.
        // Guard all window partials against those operations (and a mutable text builder), whatever the helper is called,
        // and keep the two old helper names banned.
        Assert.All(sources, static source => Assert.Empty(source.Find(
            @"\b(?:Append|NeedsQuote)\s*\(|\b(?:string|String)\s*\.\s*Join\s*\(|\b(?:char|Char)\s*\.\s*IsWhiteSpace\s*\(|\bStringBuilder\b")));
    }
}
