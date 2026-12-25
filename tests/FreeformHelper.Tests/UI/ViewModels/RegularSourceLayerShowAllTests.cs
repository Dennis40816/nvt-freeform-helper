// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using System.Text;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Infrastructure.Dxf;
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
            Toggle(vm, SourceLayer).IsSelected = false;
            var before = await MatchAndExportAsync(vm, Path.Combine(directory.FullName, "before.csv"));
            Assert.NotEmpty(before);
            var match = vm.WorkflowDataForTests.LatestPadMatch;

            vm.SelectAllLayers();
            await vm.WaitForGridRebuildIdleAsync();
            Assert.Same(match, vm.WorkflowDataForTests.LatestPadMatch);
            Assert.Equal(9, vm.DxfWorkspace.VisibleReferencePads?.Count);
            var after = await MatchAndExportAsync(vm, Path.Combine(directory.FullName, "after.csv"));

            Assert.Equal(before.Select(Describe), after.Select(Describe));
            Assert.DoesNotContain(vm.CadPads, static pad => pad.Layer == SourceLayer);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReopeningAProject_PreservesTheReferenceEyeAndNotchRows(bool shown)
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var saver = await LoadWithSourceLayerAsync(directory.FullName);
            var before = await MatchAndExportAsync(saver, Path.Combine(directory.FullName, "before.csv"));
            Toggle(saver, SourceLayer).IsSelected = shown;
            await saver.WaitForGridRebuildIdleAsync();
            var savedPath = Path.Combine(directory.FullName, "saved.json");
            saver.PickSaveProjectPathAsync = () => Task.FromResult<string?>(savedPath);
            Assert.True(await saver.SaveProjectAsync());

            var reopened = await OpenProjectAsync(savedPath, directory.FullName);
            var after = await MatchAndExportAsync(reopened, Path.Combine(directory.FullName, "after.csv"));

            Assert.Equal(shown, Toggle(reopened, SourceLayer).IsSelected);
            Assert.Equal(shown, reopened.DxfWorkspace.VisibleReferencePads is not null);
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
            Assert.True(Toggle(vm, SourceLayer).IsSelected);
            Assert.False(Toggle(vm, "signal").IsSelected);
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
    public async Task ShowAllLayers_TurnsTheBulkToggleOnAndTheNextClickHidesEveryLayer()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await OpenSourceProjectAsync(directory.FullName);
            var notified = new List<string?>();
            vm.PropertyChanged += (_, args) => notified.Add(args.PropertyName);
            await DesignateSourceLayerAsync(vm);
            Assert.True(vm.AreAllCadLayersSelected);
            Assert.Contains(nameof(vm.AreAllCadLayersSelected), notified);

            notified.Clear();
            vm.RegularSourceMode = RegularSourceMode.GeneratedGrid;
            Assert.True(vm.AreAllCadLayersSelected);
            Assert.False(Toggle(vm, SourceLayer).IsReference);
            Assert.Equal(11, vm.CadPads.Count);
            Assert.Contains(nameof(vm.AreAllCadLayersSelected), notified);
            vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;

            vm.DxfWorkspace.ApplyCadLayerBulkToggle(false);
            Assert.True(vm.DxfWorkspace.AreNoCadLayersSelected);
            vm.DxfWorkspace.ApplyCadLayerBulkToggle(true);
            Assert.Equal("All on", vm.DxfWorkspace.CadLayerBulkToggleText);
            Assert.True(Toggle(vm, SourceLayer).IsSelected);
            vm.DxfWorkspace.ApplyCadLayerBulkToggle(false);

            Assert.True(vm.DxfWorkspace.AreNoCadLayersSelected);
            Assert.Empty(vm.CadPads);
            await vm.WaitForGridRebuildIdleAsync();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task ResettingAllSettings_RefreshesTheBulkToggleAndTheCategoryRows()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await LoadWithSourceLayerAsync(directory.FullName);
            Assert.True(vm.AreAllCadLayersSelected);
            var rows = vm.DxfEdit.LayerCategoryRows;
            bool? published = null;
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(vm.AreAllCadLayersSelected)) published = vm.AreAllCadLayersSelected;
            };

            vm.ResetAllSettingsToDefaults();
            await vm.WaitForGridRebuildIdleAsync();

            // Reset changes the source, preserving the eye state.
            Assert.Equal(RegularSourceMode.GeneratedGrid, vm.RegularSourceMode);
            Assert.True(published);
            Assert.Equal(11, vm.CadPads.Count);
            Assert.NotSame(rows, vm.DxfEdit.LayerCategoryRows);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task VisibleDxfExport_IncludesEveryPadOnTheHiddenReferenceLayer()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await LoadWithSourceLayerAsync(directory.FullName);
            Toggle(vm, SourceLayer).IsSelected = false;
            await vm.WaitForGridRebuildIdleAsync();
            var path = Path.Combine(directory.FullName, "visible.dxf");

            await ExportVisibleDxfAsync(vm, path);

            var exported = DxfPadImporter.Import(path).Pads;
            Assert.Equal(9, exported.Count(static pad => pad.Layer == SourceLayer));
            Assert.Equal(2, exported.Count(static pad => pad.Layer == "signal"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task ShowAllLayers_KeepsTheVisibleDxfExportUnchanged()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await LoadWithSourceLayerAsync(directory.FullName);
            Toggle(vm, SourceLayer).IsSelected = false;
            var before = await ExportVisibleDxfAsync(vm, Path.Combine(directory.FullName, "before.dxf"));

            vm.SelectAllLayers();
            await vm.WaitForGridRebuildIdleAsync();
            var after = await ExportVisibleDxfAsync(vm, Path.Combine(directory.FullName, "after.dxf"));

            Assert.Contains(SourceLayer, before, StringComparison.Ordinal);
            Assert.Equal(before, after);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaTheory]
    [InlineData("signal", SourceLayer, 10)]
    [InlineData(SourceLayer, "signal", 8)]
    public async Task MovingAPadAcrossACorrectRegularSourceLayer_IsRejected(string from, string to, int wouldHave)
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await LoadWithSourceLayerAsync(directory.FullName);
            var before = await MatchAsync(vm);
            Assert.NotEmpty(before);
            var cad = vm.CadDocument.Cad;

            MovePad(vm, FirstPadOn(vm, from), to);
            await vm.WaitForGridRebuildIdleAsync();

            Assert.Contains($"needs 9 pads and would have {wouldHave}", vm.StatusText, StringComparison.Ordinal);
            Assert.Same(cad, vm.CadDocument.Cad);
            Assert.Equal(before, await MatchAsync(vm));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task MovingAPadIntoARegularSourceLayerWithAWrongCount_IsAllowedAndRepairsTheGrid()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await OpenSourceProjectAsync(directory.FullName);
            var misplaced = FirstPadOn(vm, SourceLayer);
            MovePad(vm, misplaced, "signal");
            SelectSourceLayer(vm);
            await vm.WaitForGridRebuildIdleAsync();
            Assert.Equal("Needs 9 pads, has 8", Toggle(vm, SourceLayer).ReferenceWarning);
            Assert.Empty(await MatchAsync(vm));

            MovePad(vm, misplaced, SourceLayer);
            await vm.WaitForGridRebuildIdleAsync();

            Assert.Equal(9, vm.RegularPads.Count);
            Assert.Null(Toggle(vm, SourceLayer).ReferenceWarning);
            Assert.NotEmpty(await MatchAsync(vm));
            Assert.DoesNotContain(vm.CadPads, static pad => pad.Layer == SourceLayer);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task RestoringAPadLayerThatBreaksTheRegularSourceCount_IsRejected()
    {
        using var culture = TestCulture.UseEnUs();
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var vm = await OpenSourceProjectAsync(directory.FullName);
            var movedOut = FirstPadOn(vm, SourceLayer);
            var signals = vm.CadPads.Where(static pad => pad.Layer == "signal").Select(static pad => pad.Id).Order().ToArray();
            var movedIn = signals[0];
            var unrelated = signals[1];
            MovePad(vm, unrelated, "aux");
            MovePad(vm, movedOut, "signal");
            MovePad(vm, movedIn, SourceLayer);
            SelectSourceLayer(vm);
            await vm.WaitForGridRebuildIdleAsync();
            var cad = vm.CadDocument.Cad;
            DxfEditChangeListViewModel? changes = null;
            vm.OpenDxfEditChangeListAsync = opened =>
            {
                changes = opened;
                return Task.CompletedTask;
            };
            await vm.OpenMovedDxfEditChangeListCommand.ExecuteAsync(null);
            Assert.NotNull(changes);
            Assert.Equal(3, changes.Rows.Count);

            // The unrelated row would succeed alone. It must not hide why the action was blocked.
            foreach (var row in changes.Rows) row.IsSelected = row.CadPadId == movedIn || row.CadPadId == unrelated;
            changes.ApplySelectedEntriesCommand.Execute(null);

            Assert.Contains("needs 9 pads and would have 8", vm.StatusText, StringComparison.Ordinal);
            Assert.Same(cad, vm.CadDocument.Cad);

            // Restoring all rows keeps nine pads on the source layer, although each step alone would not.
            changes.AreAllVisibleRowsSelected = true;
            changes.ApplySelectedEntriesCommand.Execute(null);
            await vm.WaitForGridRebuildIdleAsync();

            Assert.Empty(changes.Rows);
            var layers = vm.CadDocument.Cad!.Pads.ToDictionary(static pad => pad.Id, static pad => pad.Layer);
            Assert.Equal([SourceLayer, "signal", "signal"], new[] { layers[movedOut], layers[movedIn], layers[unrelated] });
            Assert.Equal(9, vm.RegularPads.Count);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static int FirstPadOn(FreeformHelperViewModel vm, string layer) =>
        vm.CadDocument.Cad!.Pads.First(pad => pad.Layer == layer).Id;

    private static void MovePad(FreeformHelperViewModel vm, int cadPadId, string layer)
    {
        vm.ApplyCanvasSelection([cadPadId], []);
        vm.DxfEditTargetLayerName = layer;
        vm.MoveSelectedCadPadsToLayerCommand.Execute(null);
    }

    private static async Task<string> ExportVisibleDxfAsync(FreeformHelperViewModel vm, string path)
    {
        vm.PickSaveExportPathAsync = (_, _) => Task.FromResult<string?>(path);
        await vm.ExportDxfVisibleCommand.ExecuteAsync(null);
        return await TestFiles.ReadContentAsync(path, TestContext.Current.CancellationToken);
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
        SelectSourceLayer(vm);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.True(Toggle(vm, SourceLayer).IsReference);
        Assert.Equal(9, vm.RegularPads.Count);
    }

    private static void SelectSourceLayer(FreeformHelperViewModel vm)
    {
        vm.SelectedRegularSourceLayerOption = vm.RegularSourceLayerOptions.Single(static option => option.Name == SourceLayer);
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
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
