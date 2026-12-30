using Avalonia.Headless.XUnit;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

// The tokenization counter is process-wide, so isolate these tests from other DXF readers.
[Collection("HeadlessUiSerial")]
public sealed class OpenDxfSinglePassTests
{
    [Theory]
    [InlineData(0, true, true)]
    [InlineData(0, true, false)]
    [InlineData(0, false, true)]
    [InlineData(0, false, false)]
    [InlineData(1, true, true)]
    [InlineData(1, true, false)]
    [InlineData(1, false, true)]
    [InlineData(1, false, false)]
    [InlineData(2, true, true)]
    [InlineData(2, true, false)]
    [InlineData(2, false, true)]
    [InlineData(2, false, false)]
    [InlineData(3, true, true)]
    [InlineData(3, true, false)]
    [InlineData(3, false, true)]
    [InlineData(3, false, false)]
    public async Task OpenDxfCommand_TokenizesOnce_AndPreservesTwoReadPadsAndCatalog(
        int fixture, bool onlyClosed, bool includeBlocks)
    {
        var path = DxfSinglePassImportTests.WriteTempDxf(fixture);
        try
        {
            var options = new DxfImportOptions
            {
                OnlyClosedPolylines = onlyClosed,
                IncludeBlockPolylines = includeBlocks,
            };
            var beforeBaseline = GetTokenizationCount();
            var expectedPads = DxfPadImporter.Import(path, options);
            var expectedCatalog = DxfLayerCatalogReader.ReadFromPath(path);
            Assert.Equal(2, GetTokenizationCount() - beforeBaseline);

            var vm = new FreeformHelperViewModel
            {
                PickOpenDxfPathAsync = () => Task.FromResult<string?>(path),
                ImportOnlyClosedPolylines = onlyClosed,
                ImportBlockPolylines = includeBlocks,
            };
            await vm.WaitForGridRebuildIdleAsync();

            var beforeOpen = GetTokenizationCount();
            await vm.OpenDxfCommand.ExecuteAsync(null);
            await vm.WaitForGridRebuildIdleAsync();

            if (expectedPads.Pads.Count == 0)
            {
                // A file without usable pads is rejected, so no CAD replaces the empty workspace.
                Assert.Null(FreeformHelperViewModelPrivateAccess.Cad(vm));
            }
            else
            {
                DxfSinglePassImportTests.AssertPadsEqual(expectedPads, FreeformHelperViewModelPrivateAccess.Cad(vm)!);
                var state = FreeformHelperViewModelPrivateAccess.LayerCatalogState(vm);
                DxfSinglePassImportTests.AssertCatalogsEqual(expectedCatalog, state.Catalog);
            }
            Assert.False(vm.IsCadLoadCanvasOverlayVisible);
            Assert.Equal(1, GetTokenizationCount() - beforeOpen);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task OpenDxfCommand_AfterEmbeddedProjectLoad_ReplacesCatalogAndPreservesPathCache()
    {
        var path = DxfSinglePassImportTests.WriteTempDxf(0);
        var embeddedPath = DxfSinglePassImportTests.WriteTempDxf(1);
        var projectPath = TestFiles.NewTempFilePath("dxf-single-pass-project-", ".json");
        try
        {
            var options = new DxfImportOptions();
            var expectedOpenPads = DxfPadImporter.Import(path, options);
            var expectedOpenCatalog = DxfLayerCatalogReader.ReadFromPath(path);
            long beforeEmbeddedBaseline = GetTokenizationCount();
            var expectedEmbeddedPads = DxfPadImporter.Import(embeddedPath, options);
            var expectedEmbeddedCatalog = DxfLayerCatalogReader.ReadFromPath(embeddedPath);
            Assert.Equal(2, GetTokenizationCount() - beforeEmbeddedBaseline);
            await new JsonProjectStore().SaveAsync(projectPath, new ProjectFile
            {
                EmbeddedDxf = TestFiles.ReadBytes(embeddedPath),
                EmbeddedDxfName = Path.GetFileName(embeddedPath),
            }, CancellationToken.None);
            var vm = new FreeformHelperViewModel
            {
                PickOpenDxfPathAsync = () => Task.FromResult<string?>(path),
                PickLoadProjectPathAsync = () => Task.FromResult<string?>(projectPath),
                ImportOnlyClosedPolylines = options.OnlyClosedPolylines,
                ImportBlockPolylines = options.IncludeBlockPolylines,
            };
            await vm.OpenDxfCommand.ExecuteAsync(null);
            await vm.WaitForGridRebuildIdleAsync();

            long beforeProjectLoad = GetTokenizationCount();
            long catalogs = DxfLayerCatalogReader.BuildCount;
            await vm.LoadProjectCommand.ExecuteAsync(null);
            await vm.WaitForGridRebuildIdleAsync();

            Assert.Equal(1, GetTokenizationCount() - beforeProjectLoad);
            Assert.Equal(1, DxfLayerCatalogReader.BuildCount - catalogs);
            var state = FreeformHelperViewModelPrivateAccess.LayerCatalogState(vm);
            DxfSinglePassImportTests.AssertPadsEqual(expectedEmbeddedPads, FreeformHelperViewModelPrivateAccess.Cad(vm)!);
            DxfSinglePassImportTests.AssertCatalogsEqual(expectedEmbeddedCatalog, state.Catalog);

            var beforeReopen = GetTokenizationCount();
            await vm.OpenDxfCommand.ExecuteAsync(null);
            await vm.WaitForGridRebuildIdleAsync();

            Assert.Equal(1, GetTokenizationCount() - beforeReopen);
            DxfSinglePassImportTests.AssertPadsEqual(expectedOpenPads, FreeformHelperViewModelPrivateAccess.Cad(vm)!);
            DxfSinglePassImportTests.AssertCatalogsEqual(expectedOpenCatalog, state.Catalog);

            var openCatalog = state.Catalog;
            state.Clear();
            var beforeCacheLoad = GetTokenizationCount();
            state.TryLoadFromPath(path);
            Assert.Same(openCatalog, state.Catalog);
            Assert.Equal(beforeCacheLoad, GetTokenizationCount());
        }
        finally
        {
            File.Delete(path);
            File.Delete(embeddedPath);
            File.Delete(projectPath);
        }
    }

    [AvaloniaFact]
    public async Task ColdPathProjectUsesTheCatalogBuiltByTheImporterAsync()
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel original = await DxfCharacterizationWorkspace.OpenAsync(files);
        Assert.True(await original.SaveProjectAsync());
        FreeformHelperViewModel vm = files.CreateViewModel();
        long reads = GetTokenizationCount();
        long catalogs = DxfLayerCatalogReader.BuildCount;

        Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(1, GetTokenizationCount() - reads);
        Assert.Equal(1, DxfLayerCatalogReader.BuildCount - catalogs);
        DxfSinglePassImportTests.AssertCatalogsEqual(original.DxfWorkspace.CatalogSource.Catalog, vm.DxfWorkspace.CatalogSource.Catalog);
        DxfSinglePassImportTests.AssertPadsEqual(original.CadDocument.Cad!, vm.CadDocument.Cad!);
    }

    private static long GetTokenizationCount()
    {
        return DxfPadImporter.TokenizationCount;
    }
}
