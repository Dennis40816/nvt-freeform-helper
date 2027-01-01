// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ProjectMissingDxfEditPreservationTests
{
    [AvaloniaFact]
    public async Task MissingDxfClearsPreviousLayerChoicesButKeepsSavedLayerNamesAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        Assert.True(vm.HasCadLayers);
        Assert.NotEmpty(vm.DxfEditLayerOptions);

        var project = new ProjectFile { LastDxfPath = files.PathFor("missing.dxf") };
        project.Settings.Grid.BoundLayerName = "bounds";
        project.Settings.Grid.RegularSourceLayerName = "reference";
        var path = files.PathFor("project.json");
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);

        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);

        Assert.False(vm.HasCadLayers);
        Assert.Empty(vm.LayerToggles);
        Assert.Null(Assert.Single(vm.BoundLayerOptions).Name);
        Assert.Null(Assert.Single(vm.RegularSourceLayerOptions).Name);
        Assert.Empty(vm.DxfEditLayerOptions);
        Assert.Empty(vm.DxfEditTargetLayerName);
        Assert.Empty(vm.DxfEditRotationLayerName);
        Assert.True(await vm.SaveProjectAsync());
        var saved = JsonProjectStore.Load(path);
        Assert.Equal("bounds", saved.Settings.Grid.BoundLayerName);
        Assert.Equal("reference", saved.Settings.Grid.RegularSourceLayerName);
    }

    [AvaloniaFact]
    public async Task MissingDxfKeepsEverySavedEditUntilACadSourceIsOpenedAsync()
    {
        using var files = new LoadingModeTestScope();
        var project = CreateProjectWithDxfEdits(files.PathFor("missing.dxf"));
        var path = files.PathFor("project.json");
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);
        var vm = files.CreateViewModel();

        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);
        await WaitForGridRebuildAsync(vm);

        Assert.Empty(vm.CadPads);
        Assert.StartsWith("Warning: The DXF file was not found:", vm.StatusText, StringComparison.Ordinal);
        Assert.Contains(project.LastDxfPath!, vm.StatusText, StringComparison.Ordinal);
        Assert.Contains("The saved DXF edits are kept", vm.StatusText, StringComparison.Ordinal);
        Assert.Contains("Merged DXF groups could not be restored: 101", vm.StatusText, StringComparison.Ordinal);
        vm.ApplySizingToCells([0], [0], 6m, 7m);
        await WaitForGridRebuildAsync(vm);
        vm.DxfWorkspace.FilterCadPadsByLayer();
        await vm.SaveProjectCommand.ExecuteAsync(null);
        var saved = JsonProjectStore.Load(path);
        AssertDxfEditsEqual(project, saved);
        var resized = Assert.Single(vm.RegularPads, static pad => pad.Row == 0 && pad.Col == 0);
        Assert.Equal(6, resized.Bounds.Width, 6);
        Assert.Equal(7, resized.Bounds.Height, 6);
        var reloaded = files.CreateViewModel();
        Assert.True((await reloaded.LoadProjectFromPathAsync(path)).IsLoaded);
        await WaitForGridRebuildAsync(reloaded);
        var restoredSize = Assert.Single(reloaded.RegularPads, static pad => pad.Row == 0 && pad.Col == 0);
        Assert.Equal(resized.Bounds, restoredSize.Bounds);

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        var cadId = Assert.Single(vm.CadPads).Id;
        await SelectCadPadsAsync(vm, [cadId]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        var withCad = JsonProjectStore.Load(path);
        Assert.Equal(cadId, Assert.Single(withCad.HiddenCadPadIds));
        Assert.Empty(withCad.VisibleDuplicateCadPadIds);
        Assert.Empty(withCad.DxfCadLayerOverrides);
        Assert.Empty(withCad.DxfCadGeometryOverrides);
        Assert.Empty(withCad.DxfCombinedCadGroups);
    }

    /// <summary>Saving without the drawing and opening it again both retain its edits and layer choices.</summary>
    [AvaloniaFact]
    public async Task OpeningRecoveredDxfReplaysSavedEditsBeforePublishingItsLayersAsync()
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel original = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("signal", 0, 0, 10, 20), ("signal", 8, 0, 18, 20), ("sensor", 22, 0, 30, 20), ("reference", 30, 0, 40, 20));
        await SelectCadPadsAsync(original, original.CadPads.Where(pad => pad.Layer == "signal").Select(pad => pad.Id).ToArray());
        original.CombineSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(original);
        int outputId = Assert.Single(original.CadPads, pad => pad.Layer == "signal").Id;
        original.SelectedBoundLayerOption = Assert.Single(original.BoundLayerOptions, option => option.Name == "sensor");
        original.SelectedRegularSourceLayerOption = Assert.Single(original.RegularSourceLayerOptions, option => option.Name == "reference");
        Assert.Single(original.LayerToggles, layer => layer.Name == "sensor").IsSelected = false;
        await WaitForGridRebuildAsync(original);
        Assert.True(await original.SaveProjectAsync());
        string path = files.PathFor("project.json");
        ProjectFile project = JsonProjectStore.Load(path);
        project.DxfRegularMappingOverrides[outputId] = 1;
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);
        string drawing = files.PathFor("input.dxf");
        byte[] content = TestFiles.ReadBytes(drawing);
        File.Delete(drawing);

        FreeformHelperViewModel vm = files.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);
        Assert.Empty(vm.CadPads);
        Assert.True(await vm.SaveProjectAsync());
        ProjectFile missing = JsonProjectStore.Load(path);
        Assert.Equal("sensor", missing.Settings.Grid.BoundLayerName);
        Assert.Equal("reference", missing.Settings.Grid.RegularSourceLayerName);
        Assert.False(Assert.Single(missing.UiSnapshot.View.LayerSelections, layer => layer.Name == "sensor").IsSelected);

        TestFiles.WriteBytes(drawing, content);
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(drawing);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(1, vm.CombinedCadPadCount);
        Assert.Equal(outputId, Assert.Single(vm.CadPads, pad => pad.Layer == "signal").Id);
        Assert.Equal("sensor", vm.SelectedBoundLayerOption.Name);
        Assert.Equal("reference", vm.SelectedRegularSourceLayerOption.Name);
        Assert.False(Assert.Single(vm.LayerToggles, layer => layer.Name == "sensor").IsSelected);
        Assert.True(await vm.SaveProjectAsync());
        ProjectFile recovered = JsonProjectStore.Load(path);
        Assert.Equal(1, recovered.DxfRegularMappingOverrides[outputId]);
        Assert.Equal(outputId, Assert.Single(Assert.Single(recovered.DxfCombinedCadGroups).OutputPads).Id);
    }

    /// <summary>Opening a moved drawing starts with automatic bounds and no reference layer.</summary>
    [AvaloniaFact]
    public async Task OpeningMovedDxfDoesNotInheritLayerChoicesFromPreviousProjectAsync()
    {
        using var previous = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(previous);
        vm.GridAlignmentMode = GridAlignmentMode.FromCadBounds;
        vm.SelectedBoundLayerOption = Assert.Single(vm.BoundLayerOptions, option => option.Name == "alpha");
        vm.SelectedRegularSourceLayerOption = Assert.Single(vm.RegularSourceLayerOptions, option => option.Name == "beta");
        await WaitForGridRebuildAsync(vm);
        Assert.True(await vm.SaveProjectAsync());

        using var next = new LoadingModeTestScope();
        var saved = await DxfCharacterizationWorkspace.OpenAsync(next);
        saved.GridAlignmentMode = GridAlignmentMode.FromCadBounds;
        saved.SelectedBoundLayerOption = Assert.Single(saved.BoundLayerOptions, option => option.Name == "beta");
        saved.SelectedRegularSourceLayerOption = Assert.Single(saved.RegularSourceLayerOptions, option => option.Name == "alpha");
        await WaitForGridRebuildAsync(saved);
        Assert.True(await saved.SaveProjectAsync());
        string drawing = next.PathFor("input.dxf");
        string moved = next.PathFor("moved.dxf");
        TestFiles.CopyOverwriting(drawing, moved);
        File.Delete(drawing);

        Assert.True((await vm.LoadProjectFromPathAsync(next.PathFor("project.json"))).IsLoaded);
        Assert.Empty(vm.CadPads);
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(moved);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Multiple(
            () => Assert.Null(vm.SelectedBoundLayerOption.Name),
            () => Assert.Null(vm.SelectedRegularSourceLayerOption.Name),
            () => Assert.Equal(vm.CadPads.Max(pad => pad.Bounds.MaxX), vm.RegularPads.Max(pad => pad.Bounds.MaxX), 6));
    }

    private static async Task<int[]> SaveMergeAndRemoveDrawingAsync(LoadingModeTestScope files)
    {
        FreeformHelperViewModel original = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("signal", 0, 0, 10, 20), ("signal", 8, 0, 18, 20));
        int[] ids = original.CadPads.Select(static pad => pad.Id).ToArray();
        await SelectCadPadsAsync(original, ids);
        original.CombineSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(original);
        Assert.Equal(1, original.CombinedCadPadCount);
        Assert.True(await original.SaveProjectAsync());
        File.Delete(files.PathFor("input.dxf"));
        return ids;
    }

    /// <summary>A skipped merge leaves its surviving source visible and the warning in the final status.</summary>
    [AvaloniaFact]
    public async Task RecoveringMissingDxfWarnsWhenAMergeSourceIsGoneAsync()
    {
        using var files = new LoadingModeTestScope();
        int[] ids = await SaveMergeAndRemoveDrawingAsync(files);
        string path = files.PathFor("project.json");
        int groupId = Assert.Single(JsonProjectStore.Load(path).DxfCombinedCadGroups).GroupId;
        FreeformHelperViewModel vm = files.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);
        Assert.Empty(vm.CadPads);

        // The scope's default drawing contains only the first of the two source pads.
        string drawing = files.PathFor("input.dxf");
        TestFiles.CopyOverwriting(Assert.IsType<string>(await vm.PickOpenDxfPathAsync!()), drawing);
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(drawing);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Equal(ids[0], Assert.Single(vm.CadPads).Id);
        Assert.Equal(0, vm.CombinedCadPadCount);
        Assert.StartsWith($"Warning: Merged DXF groups could not be restored: {groupId}.", vm.StatusText, StringComparison.Ordinal);
    }

    /// <summary>Hiding a surviving source after a skipped merge persists across project loads.</summary>
    [AvaloniaFact]
    public async Task HidingSurvivingSourceOfSkippedMergeKeepsItHiddenAfterReloadAsync()
    {
        using var files = new LoadingModeTestScope();
        int[] ids = await SaveMergeAndRemoveDrawingAsync(files);
        string path = files.PathFor("project.json");
        Assert.True(JsonProjectStore.Load(path).HiddenCadPadIds.SetEquals(ids));
        FreeformHelperViewModel vm = files.CreateViewModel();
        TestFiles.CopyOverwriting(Assert.IsType<string>(await vm.PickOpenDxfPathAsync!()), files.PathFor("input.dxf"));
        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(ids[0], Assert.Single(vm.CadPads).Id);

        await SelectCadPadsAsync(vm, [ids[0]]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        ProjectFile saved = JsonProjectStore.Load(path);
        Assert.Equal(ids[0], Assert.Single(saved.HiddenCadPadIds));
        Assert.Equal(ids, Assert.Single(saved.DxfCombinedCadGroups).SourceCadIds);

        FreeformHelperViewModel reopened = files.CreateViewModel();
        Assert.True((await reopened.LoadProjectFromPathAsync(path)).IsLoaded);
        await WaitForGridRebuildAsync(reopened);
        Assert.Equal(1, reopened.DeletedCadPadCount);
        Assert.Empty(reopened.CadPads);
    }

    /// <summary>Replacement pads keep their own geometry even when the old merge used the same IDs.</summary>
    [AvaloniaFact]
    public async Task ReplacingMissingDxfDropsUnrestoredMergesBeforeSavingAsync()
    {
        using var files = new LoadingModeTestScope();
        int[] ids = await SaveMergeAndRemoveDrawingAsync(files);
        string path = files.PathFor("project.json");
        ProjectFile project = JsonProjectStore.Load(path);
        project.DxfRegularMappingOverrides[ids[0]] = 1;
        project.Settings.Grid.BoundLayerName = "signal";
        project.Settings.Grid.RegularSourceLayerName = "signal";
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);

        FreeformHelperViewModel vm = files.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);
        Assert.Empty(vm.CadPads);
        string replacement = CreateTempDxfFile(("signal", 0, 0, 5, 10), ("signal", 20, 0, 25, 10));
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(replacement);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(ids, vm.CadPads.Select(static pad => pad.Id));
        Assert.True(await vm.SaveProjectAsync());
        ProjectFile saved = JsonProjectStore.Load(path);
        Assert.Empty(saved.DxfCombinedCadGroups);
        Assert.Empty(saved.DxfRegularMappingOverrides);
        Assert.Null(saved.Settings.Grid.BoundLayerName);
        Assert.Null(saved.Settings.Grid.RegularSourceLayerName);

        FreeformHelperViewModel reopened = files.CreateViewModel();
        Assert.True((await reopened.LoadProjectFromPathAsync(path)).IsLoaded);
        await WaitForGridRebuildAsync(reopened);
        Assert.Equal(0, reopened.CombinedCadPadCount);
        Assert.Equal(vm.CadPads.Select(static pad => pad.Bounds), reopened.CadPads.Select(static pad => pad.Bounds));
    }

    /// <summary>A changed import option must not renumber the pads that the saved edits point at.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoveringMissingDxfParsesItWithTheSavedImportOptionsAsync(bool saveWhileMissing)
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel original = await DxfCharacterizationWorkspace.OpenAsync(files);
        string drawing = files.PathFor("input.dxf");
        // An open polyline ahead of the pads is skipped only while "Only closed polylines" is on.
        string openPolyline = string.Join(Environment.NewLine,
            "0", "LWPOLYLINE", "8", "alpha", "70", "0", "90", "3", "10", "12", "20", "0", "10", "14", "20", "0", "10", "14", "20", "5", "");
        TestFiles.WriteText(drawing, TestFiles.ReadContent(drawing)
            .Replace("ENTITIES" + Environment.NewLine, "ENTITIES" + Environment.NewLine + openPolyline, StringComparison.Ordinal), Encoding.UTF8);
        original.PickOpenDxfPathAsync = () => Task.FromResult<string?>(drawing);
        await original.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(original);
        await SelectCadPadsAsync(original, [Assert.Single(original.CadPads, static pad => pad.Layer == "beta").Id]);
        original.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(original);
        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var expected = original.CadPads.Select(static pad => (pad.Id, pad.Bounds)).ToArray();
        byte[] content = TestFiles.ReadBytes(drawing);
        File.Delete(drawing);

        FreeformHelperViewModel vm = files.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await WaitForGridRebuildAsync(vm);
        vm.ImportOnlyClosedPolylines = false;
        if (saveWhileMissing)
        {
            Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
            Assert.True(JsonProjectStore.Load(files.PathFor("project.json")).UiSnapshot.Import.OnlyClosedPolylines);
        }

        TestFiles.WriteBytes(drawing, content);
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(drawing);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Equal(expected, vm.CadPads.Select(static pad => (pad.Id, pad.Bounds)));
        Assert.True(vm.ImportOnlyClosedPolylines);
    }

    /// <summary>Recovering the drawing restores the project like a load does, so manual Freeform marks stay.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoveringMissingDxfKeepsManualFreeformMarksAsync(bool replayStep2)
    {
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel original = await DxfCharacterizationWorkspace.OpenAsync(files);
        original.AutoReplayStep2AfterProjectLoad = replayStep2;
        int index = original.RegularPads[0].Index;
        original.ApplyCanvasSelection([], [original.RegularPads[0].RegularPadId]);
        original.SetFreeformXCommand.Execute(null);
        Assert.Equal(FreeformType.XWay, original.RegularPads[0].Freeform);
        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        string drawing = files.PathFor("input.dxf");
        byte[] content = TestFiles.ReadBytes(drawing);
        File.Delete(drawing);
        FreeformHelperViewModel vm = files.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await WaitForGridRebuildAsync(vm);

        TestFiles.WriteBytes(drawing, content);
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(drawing);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Equal(FreeformType.XWay, Assert.Single(vm.RegularPads, pad => pad.Index == index).Freeform);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        Assert.Equal(FreeformType.XWay, JsonProjectStore.Load(files.PathFor("project.json")).FreeformOverrides[index]);
    }

    private static ProjectFile CreateProjectWithDxfEdits(string missingPath)
    {
        var project = new ProjectFile
        {
            LastDxfPath = missingPath,
            HiddenCadPadIds = [17],
            VisibleDuplicateCadPadIds = [29],
            DxfCadLayerOverrides = new() { [23] = "manual" },
            DxfCadGeometryOverrides = new()
            {
                [23] = new ProjectCadGeometrySnapshot { Vertices = [new(0, 0), new(2, 1), new(1, 3)] }
            },
            DxfCombinedCadGroups =
            [
                new ProjectDxfCombinedCadGroup
                {
                    GroupId = 101,
                    SourceCadIds = [31, 32],
                    OutputPads =
                    [
                        new ProjectCadPadSnapshot
                        {
                            Id = 77, Name = "combined", Layer = "signal",
                            Vertices = [new Point2(0, 0), new Point2(3, 0), new Point2(0, 3)]
                        }
                    ]
                }
            ],
            CadPadCustomValues = new() { [23] = 2.5 },
            DxfRegularMappingOverrides = new() { [23] = 0 },
            CadOutputFwDiffIndexOverrides = new() { [23] = 37 },
            CadOutputFwDiffIndexAnchorCadPadId = 23,
            CadOutputFwDiffIndexAnchorCadPadByIc = new() { [0] = 23 }
        };
        project.Settings.Grid.XChannels = 2;
        project.Settings.Grid.YChannels = 2;
        project.Settings.Grid.ActiveAreaWidth = 40;
        project.Settings.Grid.ActiveAreaHeight = 20;
        project.Settings.Grid.AlignmentMode = GridAlignmentMode.FromPanelAa;
        project.Settings.Grid.BoundsPaddingRatio = 0;
        project.Settings.View.AutoReplayStep2AfterProjectLoad = false;
        return project;
    }

    private static void AssertDxfEditsEqual(ProjectFile expected, ProjectFile actual)
    {
        Assert.Equal(expected.LastDxfPath, actual.LastDxfPath);
        Assert.True(expected.HiddenCadPadIds.SetEquals(actual.HiddenCadPadIds));
        Assert.True(expected.VisibleDuplicateCadPadIds.SetEquals(actual.VisibleDuplicateCadPadIds));
        Assert.Equal(expected.DxfCadLayerOverrides, actual.DxfCadLayerOverrides);
        var geometry = Assert.Single(actual.DxfCadGeometryOverrides);
        Assert.Equal(23, geometry.Key);
        Assert.Equal(expected.DxfCadGeometryOverrides[23].Vertices, geometry.Value.Vertices);
        var expectedGroup = Assert.Single(expected.DxfCombinedCadGroups);
        var actualGroup = Assert.Single(actual.DxfCombinedCadGroups);
        Assert.Equal(expectedGroup.GroupId, actualGroup.GroupId);
        Assert.Equal(expectedGroup.SourceCadIds, actualGroup.SourceCadIds);
        var expectedOutput = Assert.Single(expectedGroup.OutputPads);
        var actualOutput = Assert.Single(actualGroup.OutputPads);
        Assert.Equal(expectedOutput.Id, actualOutput.Id);
        Assert.Equal(expectedOutput.Name, actualOutput.Name);
        Assert.Equal(expectedOutput.Layer, actualOutput.Layer);
        Assert.Equal(expectedOutput.Vertices, actualOutput.Vertices);
        Assert.Equal(expected.CadPadCustomValues, actual.CadPadCustomValues);
        Assert.Equal(expected.DxfRegularMappingOverrides, actual.DxfRegularMappingOverrides);
        Assert.Equal(expected.CadOutputFwDiffIndexOverrides, actual.CadOutputFwDiffIndexOverrides);
        Assert.Equal(expected.CadOutputFwDiffIndexAnchorCadPadId, actual.CadOutputFwDiffIndexAnchorCadPadId);
        Assert.Equal(expected.CadOutputFwDiffIndexAnchorCadPadByIc, actual.CadOutputFwDiffIndexAnchorCadPadByIc);
    }
}
