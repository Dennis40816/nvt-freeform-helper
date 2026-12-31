// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class CoordinatePlannerBuildRefreshBehaviorTests
{
    [AvaloniaFact]
    public async Task OpenCoordinatePlannerCommand_WithoutAPlan_BuildsAndOpensTheCurrentSourceAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        var host = shell.CoordinatePlanner;
        Assert.Null(host.CurrentWorkspace);
        Assert.True(host.HasNoWorkspace);
        Assert.False(host.HasWorkspace);

        await host.OpenCoordinatePlannerCommand.ExecuteAsync(null);

        var workspace = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(host.CurrentWorkspace);
        Assert.True(host.HasWorkspace);
        Assert.False(host.HasNoWorkspace);
        Assert.False(host.IsWorkspaceStale);
        Assert.Equal(vm.WorkspaceDerivedSourceRevision, workspace.SourceRevision);
        Assert.Equal(vm.RegularPads, workspace.RegularPads);
        Assert.NotEmpty(workspace.ArtifactRows);
        Assert.True(shell.IsCoordinateActive);
        Assert.Same(host, shell.CurrentViewModel);
    }

    [AvaloniaFact]
    public async Task OpenCoordinatePlannerCommand_AfterGridChange_RefreshesRowsAndClearsCustomPointsAndPathsAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;
        var host = shell.CoordinatePlanner;
        await host.OpenCoordinatePlannerCommand.ExecuteAsync(null);
        var original = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(host.CurrentWorkspace);
        original.CustomEditor.CustomPointLabelText = "Probe";
        original.AddCustomPointCommand.Execute(null);
        original.CustomEditor.CustomPathLabelText = "Sweep";
        original.AddCustomPathCommand.Execute(null);
        Assert.Single(original.Snapshot.Points, static point => point.Kind == CoordinatePlannerPointKind.CustomPoint);
        Assert.Single(original.Snapshot.Lines, static line => line.Kind == CoordinatePlannerLineKind.CustomPath);
        var originalRows = original.ArtifactRows.ToArray();
        var originalCorner = Assert.Single(originalRows, static row => row.Key == "aa-tr");

        vm.ActiveAreaWidth *= 2m;
        await vm.WaitForGridRebuildIdleAsync();
        await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName);

        Assert.Same(original, host.CurrentWorkspace);
        Assert.True(host.IsWorkspaceStale);
        Assert.Equal("Source changed", host.SourceStatusText);
        Assert.Equal(originalRows, original.ArtifactRows);
        await host.OpenCoordinatePlannerCommand.ExecuteAsync(null);

        var refreshed = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(host.CurrentWorkspace);
        Assert.NotSame(original, refreshed);
        Assert.True(host.HasWorkspace);
        Assert.False(host.IsWorkspaceStale);
        Assert.Equal("Source up to date", host.SourceStatusText);
        Assert.Equal(vm.WorkspaceDerivedSourceRevision, refreshed.SourceRevision);
        Assert.Equal(vm.RegularPads, refreshed.RegularPads);
        Assert.NotEqual(original.Snapshot.ActiveAreaBounds, refreshed.Snapshot.ActiveAreaBounds);
        Assert.False(refreshed.HasCustomArtifacts);
        Assert.Empty(refreshed.CustomRecipeRows);
        Assert.DoesNotContain(refreshed.Snapshot.Points, static point => point.Kind == CoordinatePlannerPointKind.CustomPoint);
        Assert.DoesNotContain(refreshed.Snapshot.Points, static point => point.Kind == CoordinatePlannerPointKind.CustomPathStep);
        Assert.DoesNotContain(refreshed.Snapshot.Lines, static line => line.Kind == CoordinatePlannerLineKind.CustomPath);
        AssertRefreshedCorner(vm, refreshed, originalCorner);
    }

    [AvaloniaFact]
    public async Task ReturningAfterGridChangeExportsCustomInputsAtCurrentPixelsAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;
        await shell.ShowCoordinateCommand.ExecuteAsync(null);
        var original = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(shell.CoordinatePlanner.CurrentWorkspace);
        original.AddCustomPointCommand.Execute(null);
        original.AddCustomPathCommand.Execute(null);
        var recipes = original.CustomRecipeRows.ToArray();
        var point = Assert.Single(original.ArtifactRows, row => row.Key == recipes[0].Key);
        var path = Assert.Single(original.ArtifactRows, row => row.Key == recipes[1].Key);

        shell.ShowWorkspaceCommand.Execute(null);
        vm.ActiveAreaWidth *= 2m;
        await vm.WaitForGridRebuildIdleAsync();
        await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName);
        await shell.ShowCoordinateCommand.ExecuteAsync(null);

        var current = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(shell.CoordinatePlanner.CurrentWorkspace);
        var exports = new List<string>();
        current.RequestSaveTextFileAsync = request =>
        {
            exports.Add(request.Content);
            return Task.FromResult(true);
        };
        await current.ExportArtifactsCsvCommand.ExecuteAsync(null);
        await current.ExportArtifactsJsonCommand.ExecuteAsync(null);

        Assert.Equal(recipes, current.CustomRecipeRows);
        Assert.Equal(point.PixelX / 2, Assert.Single(current.ArtifactRows, row => row.Key == point.Key).PixelX);
        Assert.Equal(path.PixelEndX / 2, Assert.Single(current.ArtifactRows, row => row.Key == path.Key).PixelEndX);
        Assert.Equal(CoordinateArtifactService.ExportCsv(current.ArtifactRows), exports[0]);
        using var json = JsonDocument.Parse(exports[1]);
        var rows = json.RootElement.GetProperty("rows").EnumerateArray();
        JsonElement Row(string key) => Assert.Single(rows, row => row.GetProperty("key").GetString() == key);
        Assert.Equal(point.PixelX / 2, Row(point.Key).GetProperty("pixelX").GetDouble());
        Assert.Equal(path.PixelEndX / 2, Row(path.Key).GetProperty("pixelEndX").GetDouble());
        Assert.False(shell.CoordinatePlanner.IsWorkspaceStale);
    }

    [AvaloniaFact]
    public async Task ReturningAfterProjectLoadSavesOnlyTheNewProjectsCalibrationAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        vm.ApplyAppVisualPreferencesOnProjectLoad = false;
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        await shell.ShowCoordinateCommand.ExecuteAsync(null);
        var original = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(shell.CoordinatePlanner.CurrentWorkspace);
        original.AddCustomPointCommand.Execute(null);
        original.AddCustomPathCommand.Execute(null);
        shell.ShowWorkspaceCommand.Execute(null);

        var next = JsonProjectStore.Load(project.PathFor("project.json"));
        var calibration = next.UiSnapshot.View;
        calibration.CoordinatePixelHeight = (double)original.PixelHeight * 2;
        calibration.CoordinatePreferredAaOutlineLayerName = vm.LayerToggles[0].Name;
        var nextPath = project.PathFor("next.json");
        await new JsonProjectStore().SaveAsync(nextPath, next, TestContext.Current.CancellationToken);
        Assert.True((await vm.LoadProjectFromPathAsync(nextPath)).IsLoaded);
        await shell.ShowCoordinateCommand.ExecuteAsync(null);
        var current = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(shell.CoordinatePlanner.CurrentWorkspace);
        current.PixelWidth += 1m;
        var savedPath = project.PathFor("saved.json");
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(savedPath);
        Assert.True(await vm.SaveProjectAsync());

        var saved = JsonProjectStore.Load(savedPath).UiSnapshot.View;
        Assert.Equal((double)current.PixelWidth, saved.CoordinatePixelWidth);
        Assert.Equal(calibration.CoordinatePixelHeight, saved.CoordinatePixelHeight);
        Assert.Equal(calibration.CoordinatePreferredAaOutlineLayerName, saved.CoordinatePreferredAaOutlineLayerName);
        Assert.Empty(current.CustomRecipeRows);
    }

    [AvaloniaFact]
    public async Task ReturningWithoutActiveCadDoesNotOfferTheOldPlanForExportAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        await shell.ShowCoordinateCommand.ExecuteAsync(null);
        var original = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(shell.CoordinatePlanner.CurrentWorkspace);
        original.AddCustomPointCommand.Execute(null);
        shell.ShowWorkspaceCommand.Execute(null);
        await FreeformHelperViewModelTestBase.SelectCadPadsAsync(vm, vm.CadPads.Select(static pad => pad.Id).ToArray());
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Empty(vm.CadPads);

        await shell.ShowCoordinateCommand.ExecuteAsync(null);

        Assert.Null(shell.CoordinatePlanner.CurrentWorkspace);
        await shell.CoordinatePlanner.OpenCoordinatePlannerCommand.ExecuteAsync(null);
        shell.ShowWorkspaceCommand.Execute(null);
        vm.RestoreAllHiddenCadPadsCommand.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        await shell.ShowCoordinateCommand.ExecuteAsync(null);
        var restored = Assert.IsType<CoordinatePlannerWorkspaceViewModel>(shell.CoordinatePlanner.CurrentWorkspace);
        Assert.Single(restored.Snapshot.Points, static point => point.Kind == CoordinatePlannerPointKind.CustomPoint);
    }

    private static void AssertRefreshedCorner(
        FreeformHelperViewModel vm,
        CoordinatePlannerWorkspaceViewModel workspace,
        CoordinateArtifactRow original)
    {
        var corner = Assert.Single(workspace.ArtifactRows, static row => row.Key == "aa-tr");
        Assert.NotEqual(original.MachineX, corner.MachineX);
        Assert.Equal((double)vm.ActiveAreaWidth, corner.MachineX);
        Assert.Equal(0d, corner.MachineY);
        Assert.Equal(vm.RegularPads.Max(static pad => pad.Bounds.MaxX), corner.WorldX);
        Assert.Equal(vm.RegularPads.Max(static pad => pad.Bounds.MaxY), corner.WorldY);
        Assert.Equal(workspace.PixelWidth, (decimal)corner.PixelX);
    }
}
