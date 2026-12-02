using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class SmallUiRuleOwnershipTests
{
    private static readonly string[] _indexDataRules =
    [
        @"\bScanOrder\s*\.\s*LeftToRight_TopToBottom\b",
        @"\bdecimal\s*\.\s*Truncate\s*\(",
        @"\bBuildSeedDetailsByCadId\s*\(",
        @"\bResolveGridCell\s*\(",
        @"\bResolvePerIcColumns\s*\(",
        @"\bResolveIcIndexForColumn\s*\(",
        @"\bRegularCoverage\s*\?\?",
        @"\banchorsByIc\s*\.\s*Count\b",
        @"\b_cadIcIndexByCadId\s*\.\s*TryGetValue\s*\(\s*legacyAnchorCadId",
        @"\bordered\s*\.\s*Count\s*\(",
        @"\bSelectedCadIds\s*\(\s*\)\s*\.\s*(?:Where|OrderBy)\s*\(",
    ];

    [Fact]
    public void SharedRules_HaveOneOwnerInApplication()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs");
        string[] types =
        [
            "DxfExportWriter", "NotchValidationUseCase", "NotchValidationTraceService",
            "ManualFreeformTagging",
            "CoordinatePlannerArrayHandleMath", "NotchExportFilterQueryComposer", "LayerFilterUseCase", "LayerFilterResult",
            "RegularPadOwnerShares", "GridSourceRules", "GridSourceSelection", "GridBuildService",
            "IndexRangeText", "DxfCombinedGroupReplay", "CoordinatePlannerRequestBuilder", "CoordinatePlannerGeometryInput",
            "CoordinatePlannerGuideInput", "CoordinatePlannerArrayInput", "CoordinatePlannerActiveAreaResolver",
            "CoordinatePlannerActiveAreaSourceKind", "CoordinatePlannerActiveAreaResolution",
            "ProjectOverrideSavePolicy",
            "ManualSizingSnapshot", "ManualSizingResult", "ManualSizingUseCase", "ManualSizingAction", "ManualSizingPlan",
            "SelectionSummaryUseCase", "SelectionSummary", "CascadeIcLayoutRow", "CascadeIcLayout", "CascadeIcLayoutService",
            "SimulationDeltaViolation", "SimulationDeltaViolationService", "SimulationDatasetBuilder",
            "CopperPillarPathReplayProjection",
            "NotchApplySimulationReviewService", "NotchApplySimulationImportedFile",
            "NotchApplySimulationImportedFrame", "NotchApplySimulationImportedDataset", "NotchApplySimulationReviewSnapshot",
            "SimulationImpactProjector", "NotchApplySimulationImpactItemViewModel", "SimulationDiffFlow",
            "DxfIndexAssigner",
            "CadBestMatchSeedService",
            "CadOutputFwDiffIndexShiftService",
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
    public void ManualSizingPartialRules_HaveOneOwnerInApplication()
    {
        var declarations = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"\bclass\s+ManualSizingService\b")).ToArray();

        Assert.InRange(declarations.Length, 1, 4);
        Assert.All(declarations, declaration =>
            Assert.StartsWith("src/FreeformHelper.Application/", declaration, StringComparison.Ordinal));
    }

    [Fact]
    public void AppSettingsDocumentsAndCodec_HaveOneOwnerInInfrastructure()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs");
        string[] types =
        [
            "AppGeneralSettingsCodec", "AppGeneralSettingsDocument",
            "AppGeneralBehaviorSettings", "LegacyAppGeneralSettingsDocument",
        ];
        foreach (var type in types)
        {
            var declarations = sources.SelectMany(source => source
                .Find(@"\bclass\s+@?" + type + @"\b")).ToArray();
            var declaration = Assert.Single(declarations);
            Assert.StartsWith("src/FreeformHelper.Infrastructure/", declaration, StringComparison.Ordinal);
        }

        var uiSources = sources.Where(static source =>
            source.Path.StartsWith("src/FreeformHelper.UI/", StringComparison.Ordinal));
        Assert.All(uiSources, static source => Assert.Empty(source.Find(
            @"\bLooksLikeWhitelistShape\s*\(|\bDeserialize\s*<\s*(?:AppGeneralSettingsDocument|LegacyAppGeneralSettingsDocument)\s*>")));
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

    [Fact]
    public void AppSettingsAndManualTaggingAdapters_DoNotOwnTheRules()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs");
        var store = Assert.Single(sources, static source =>
            source.Path == "src/FreeformHelper.UI/Services/AppGeneralSettingsStore.cs");
        Assert.NotEmpty(store.Find(@"\bAppGeneralSettingsCodec\s*\.\s*ParseDocument\s*\("));
        Assert.Empty(store.Find(
            @"\b(?:JsonDocument|JsonValueKind)\b|\b(?:Deserialize|LooksLikeWhitelistShape|TryGetProperty)\s*(?:<[^>]+>)?\s*\("));
        Assert.Empty(store.Find(@"\b(?:document|legacy)\s*\.\s*(?:View|Import|Behavior|UiSnapshot)\b"));

        var tagging = Assert.Single(sources, static source =>
            source.Path == "src/FreeformHelper.UI/Services/FreeformTaggingUseCase.cs");
        Assert.NotEmpty(tagging.Find(@"\bManualFreeformTagging\s*\.\s*Apply\s*\("));
        Assert.Empty(tagging.Find(@"\b(?:ApplyFreeform|ToHashSet|if|switch|foreach|for|while)\s*\("));
    }

    [Fact]
    public void IndexAssignmentOwnerDoesNotOwnAutoRepairedSourceRules()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs", "src/FreeformHelper.UI/ViewModels/Mapping");
        var owner = Assert.Single(sources, static source =>
            source.Path == "src/FreeformHelper.UI/ViewModels/Mapping/IndexAssignmentOwner.cs");
        Assert.Empty(owner.Find(@"\bCadOutputFwDiffAssignmentDecisionSource\s*\.\s*AutoRepaired\b"));
    }

    [Fact]
    public void IndexAssignmentDataRulesStayInApplication()
    {
        var sources = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs");
        var declarations = sources.SelectMany(source =>
            source.Find(@"\bclass\s+CadOutputFwDiffIndexAssignmentService\b")).ToArray();
        Assert.NotEmpty(declarations);
        Assert.All(declarations, declaration =>
            Assert.StartsWith("src/FreeformHelper.Application/", declaration, StringComparison.Ordinal));

        var owner = Assert.Single(sources, static source =>
            source.Path == "src/FreeformHelper.UI/ViewModels/Mapping/IndexAssignmentOwner.cs");
        Assert.All(_indexDataRules, rule => Assert.Empty(owner.Find(rule)));
    }

    [Fact]
    public void IndexDataOwnershipGuardRejectsUiRuleCopies()
    {
        var copy = new ArchitectureSource("src/FreeformHelper.UI/ViewModels/Mapping/IndexAssignmentOwner.cs", """
            var order = ScanOrder.LeftToRight_TopToBottom;
            var delta = decimal.Truncate(value);
            var seeds = BuildSeedDetailsByCadId(pads);
            var cell = ResolveGridCell(grid, point);
            var columns = ResolvePerIcColumns(settings);
            var ic = ResolveIcIndexForColumn(column, columns);
            var coverage = seed.RegularCoverage ?? 0;
            var hasAnchors = anchorsByIc.Count > 0;
            var visible = _cadIcIndexByCadId.TryGetValue(legacyAnchorCadId.Value, out var anchorIc);
            var unresolved = ordered.Count(pad => !assigned.ContainsKey(pad.Id));
            var selected = SelectedCadIds().Where(assigned.ContainsKey);
            """);

        Assert.All(_indexDataRules, rule => Assert.NotEmpty(copy.Find(rule)));
    }
}
