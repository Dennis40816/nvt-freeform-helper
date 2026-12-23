// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using System.Text;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class RegularSourceLayerShowAllTests
{
    private const string SourceLayer = "regular";

    [AvaloniaFact]
    public async Task ShowAllLayers_KeepsRegularSourcePadsOutOfMatchAndNotchExport()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await LoadWithSourceLayerAsync(directory.FullName);
            var before = await MatchAndExportAsync(vm, Path.Combine(directory.FullName, "before.csv"));
            Assert.NotEmpty(before);

            vm.SelectAllLayers();
            await vm.WaitForGridRebuildIdleAsync();
            var after = await MatchAndExportAsync(vm, Path.Combine(directory.FullName, "after.csv"));

            Assert.Equal(before.Select(Describe), after.Select(Describe));
            Assert.DoesNotContain(vm.CadPads, static pad => pad.Layer == SourceLayer);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task ReopeningAProjectSavedWithAllLayersShown_HidesTheRegularSourceLayerAgain()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var saver = await LoadWithSourceLayerAsync(directory.FullName);
            var before = await MatchAndExportAsync(saver, Path.Combine(directory.FullName, "before.csv"));
            saver.SelectAllLayers();
            await saver.WaitForGridRebuildIdleAsync();
            var savedPath = Path.Combine(directory.FullName, "saved.json");
            saver.PickSaveProjectPathAsync = () => Task.FromResult<string?>(savedPath);
            Assert.True(await saver.SaveProjectAsync());
            var saved = JsonProjectStore.Load(savedPath);
            Assert.True(saved.UiSnapshot.View.LayerSelections.Single(static layer => layer.Name == SourceLayer).IsSelected);

            var reopened = await OpenProjectAsync(savedPath, directory.FullName);
            var after = await MatchAndExportAsync(reopened, Path.Combine(directory.FullName, "after.csv"));

            Assert.False(reopened.LayerToggles.Single(static toggle => toggle.Name == SourceLayer).IsSelected);
            Assert.DoesNotContain(reopened.CadPads, static pad => pad.Layer == SourceLayer);
            Assert.Equal(before.Select(Describe), after.Select(Describe));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task SoloingTheRegularSourceLayer_MatchesNoneOfItsPads()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await LoadWithSourceLayerAsync(directory.FullName);

            vm.ApplyLayerSelection(Toggle(vm, SourceLayer), soloSelect: true);
            await vm.WaitForGridRebuildIdleAsync();
            var links = await MatchAsync(vm);

            Assert.DoesNotContain(vm.CadPads, static pad => pad.Layer == SourceLayer);
            Assert.Empty(links);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task EnablingALayerCategory_KeepsRegularSourcePadsOutOfMatch()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await LoadWithSourceLayerAsync(directory.FullName);
            var before = await MatchAsync(vm);
            Assert.NotEmpty(before);

            vm.DxfWorkspace.ApplyLayerCategorySelection(FreeformHelperViewModel.DxfLayerCategory.Polyline, isSelected: true);
            await vm.WaitForGridRebuildIdleAsync();
            var after = await MatchAsync(vm);

            Assert.DoesNotContain(vm.CadPads, static pad => pad.Layer == SourceLayer);
            Assert.Equal(before, after);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task UndoingALayerChange_KeepsRegularSourcePadsOutOfMatch()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var baseline = await LoadWithSourceLayerAsync(directory.CreateSubdirectory("baseline").FullName);
            var before = await MatchAsync(baseline);

            // The undo snapshot is taken while every layer is shown, before the source layer is designated.
            var vm = await OpenSourceProjectAsync(directory.CreateSubdirectory("undo").FullName);
            vm.ApplyLayerSelection(Toggle(vm, "signal"), soloSelect: false);
            await vm.WaitForGridRebuildIdleAsync();
            await DesignateSourceLayerAsync(vm);

            vm.Undo();
            await vm.WaitForGridRebuildIdleAsync();
            Assert.Equal(RegularSourceMode.FromDxfLayer, vm.RegularSourceMode);
            Assert.True(Toggle(vm, "signal").IsSelected);
            var after = await MatchAsync(vm);

            Assert.DoesNotContain(vm.CadPads, static pad => pad.Layer == SourceLayer);
            Assert.Equal(before, after);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task MovingAPadIntoTheRegularSourceLayer_KeepsItsPadsOutOfMatch()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await LoadWithSourceLayerAsync(directory.FullName);
            var moved = vm.CadPads[0].Id;

            vm.ApplyCanvasSelection([moved], []);
            vm.DxfEditTargetLayerName = SourceLayer;
            vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
            await vm.WaitForGridRebuildIdleAsync();
            var after = await MatchAsync(vm);

            // The source layer now holds one pad more than the panel has cells, so no grid is built.
            Assert.Empty(after);
            Assert.DoesNotContain(vm.CadPads, static pad => pad.Layer == SourceLayer);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static LayerToggle Toggle(FreeformHelperViewModel vm, string layer) =>
        vm.LayerToggles.Single(toggle => toggle.Name == layer);

    private static async Task<IReadOnlyList<string>> MatchAsync(FreeformHelperViewModel vm)
    {
        await vm.MatchCommand.ExecuteAsync(null);
        return [.. vm.WorkflowDataForTests.LatestPadMatch.Links
            .Select(static link => $"{link.CadPadId}>{link.RegularPadId}")
            .Order(StringComparer.Ordinal)];
    }

    private static string Describe(NotchTableRow row) =>
        $"{row.Version}/{row.IcIndex}/{row.DiffIndex}/{row.RegularPadIndex}/{row.CadPadId}/{string.Join(",", row.Values)}";

    private static async Task<IReadOnlyList<NotchTableRow>> MatchAndExportAsync(FreeformHelperViewModel vm, string path)
    {
        await vm.MatchCommand.ExecuteAsync(null);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        vm.OpenNotchExportSelectionAsync = null;
        vm.SelectedNotchExportFileTypeOption = vm.NotchExportFileTypeOptions
            .First(static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Csv);
        vm.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(path);
        await vm.ExportNotchCommand.ExecuteAsync(null);
        Assert.True(File.Exists(path), $"{vm.StatusText} | {vm.NotchExportSummary}");
        return [.. Assert.IsType<NotchTable>(vm.NotchCacheForTests.LastGeneratedTable).Rows];
    }

    // A 3x3 panel: the source layer holds one pad per cell, and two signal pads cover parts of two cells each.
    private static async Task<FreeformHelperViewModel> LoadWithSourceLayerAsync(string directory)
    {
        var vm = await OpenSourceProjectAsync(directory);
        await DesignateSourceLayerAsync(vm);
        return vm;
    }

    private static async Task DesignateSourceLayerAsync(FreeformHelperViewModel vm)
    {
        vm.SelectedRegularSourceLayerOption = vm.RegularSourceLayerOptions.Single(static option => option.Name == SourceLayer);
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        await vm.WaitForGridRebuildIdleAsync();

        Assert.False(Toggle(vm, SourceLayer).IsSelected);
        Assert.Equal(9, vm.RegularPads.Count);
    }

    private static async Task<FreeformHelperViewModel> OpenSourceProjectAsync(string directory)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var projectPath = Path.Combine(directory, "project.json");
        var project = new ProjectFile
        {
            EmbeddedDxfName = "synthetic.dxf",
            EmbeddedDxf = Encoding.UTF8.GetBytes(BuildDxf()),
            Settings = new ProjectSettings
            {
                Grid = new GridSettings
                {
                    XChannels = 3,
                    YChannels = 3,
                    ActiveAreaWidth = 30,
                    ActiveAreaHeight = 30,
                    AlignmentMode = GridAlignmentMode.FromPanelAa,
                },
                Notch = new NotchSettings
                {
                    ComputationMode = NotchComputationMode.CadAllocation,
                    EnabledVersions = new HashSet<NotchAlgorithmVersion> { NotchAlgorithmVersion.V22 },
                    LinkVersionThresholds = false,
                    ThresholdPercentV22 = 0,
                },
            },
            UiSnapshot = new ProjectUiSnapshot
            {
                Grid = new UiGridSnapshot
                {
                    CascadeCount = 1,
                    IcX = [3],
                    IcY = [3],
                    TotalX = 3,
                    TotalY = 3,
                    ActiveAreaWidthMm = 30,
                    ActiveAreaHeightMm = 30,
                    GridPaddingPercent = 0,
                    AlignmentMode = nameof(GridAlignmentMode.FromPanelAa),
                },
                View = new UiViewSnapshot { NotchPreviewAutoPlayEnabled = false },
            },
        };
        await new JsonProjectStore().SaveAsync(projectPath, project, TestContext.Current.CancellationToken);
        return await OpenProjectAsync(projectPath, directory);
    }

    private static async Task<FreeformHelperViewModel> OpenProjectAsync(string projectPath, string directory)
    {
        var vm = new FreeformHelperViewModel(new AppGeneralSettingsStore(Path.Combine(directory, "app.json")))
        {
            PickLoadProjectPathAsync = () => Task.FromResult<string?>(projectPath),
            NotchPreviewAutoPlayEnabled = false,
        };
        await vm.LoadProjectCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();
        return vm;
    }

    private static string BuildDxf()
    {
        var builder = new StringBuilder("0\nSECTION\n2\nENTITIES\n");
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                AppendPad(builder, SourceLayer, column * 10, row * 10, (column + 1) * 10, (row + 1) * 10);
            }
        }

        // Each signal pad straddles two cells, so both exports have rows to generate.
        AppendPad(builder, "signal", 4, 12, 16, 18);
        AppendPad(builder, "signal", 14, 22, 26, 28);
        return builder.Append("0\nENDSEC\n0\nEOF\n").ToString();
    }

    private static void AppendPad(StringBuilder builder, string layer, int minX, int minY, int maxX, int maxY)
    {
        builder.Append("0\nLWPOLYLINE\n8\n").AppendLine(layer);
        builder.Append("70\n1\n90\n4\n");
        foreach (var (x, y) in new[] { (minX, minY), (maxX, minY), (maxX, maxY), (minX, maxY) })
        {
            builder.AppendLine("10").AppendLine(x.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("20").AppendLine(y.ToString(CultureInfo.InvariantCulture));
        }
    }
}
