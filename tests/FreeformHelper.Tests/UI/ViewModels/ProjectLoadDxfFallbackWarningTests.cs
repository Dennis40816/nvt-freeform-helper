// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ProjectLoadDxfFallbackWarningTests
{
    [AvaloniaFact]
    public async Task LoadProject_LockedDxfWithoutEmbeddedCopy_KeepsTheCurrentDrawingAndTagsOnSave()
    {
        using var current = new ProjectLoadCharacterizationScope();
        using var other = new LoadingModeTestScope();
        var vm = await current.CreateSavedCadAsync("current.json");
        var index = vm.RegularPads[0].Index;
        vm.ApplyCanvasSelection([], [index]);
        vm.SetFreeformXCommand.Execute(null);
        Assert.True(await vm.SaveProjectAsync());
        var path = current.PathFor("current.json");
        var drawing = JsonProjectStore.Load(path).LastDxfPath;
        await other.SaveWithCadAsync();
        var target = other.PathFor("project.json");
        var otherDrawing = JsonProjectStore.Load(target).LastDxfPath!;

        using (new FileStream(otherDrawing, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var result = await vm.LoadProjectFromPathAsync(target);
            Assert.Equal("LOAD_FAILED", result.Code);
        }

        Assert.True(await vm.SaveProjectAsync());
        var saved = JsonProjectStore.Load(path);
        Assert.Equal(drawing, saved.LastDxfPath);
        Assert.Equal(FreeformType.XWay, saved.FreeformOverrides[index]);
        Assert.Single(vm.CadPads);
    }

    [AvaloniaFact]
    public async Task LoadProject_DxfPathMissing_UsesTheEmbeddedCopyAndWarnsInTheStatusBar()
    {
        using var files = new LoadingModeTestScope();
        var saver = files.CreateViewModel();
        saver.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        await saver.OpenDxfCommand.ExecuteAsync(null);
        Assert.True(await saver.SaveProjectAsync());
        var path = files.PathFor("project.json");
        var dxfPath = JsonProjectStore.Load(path).LastDxfPath;
        Assert.False(string.IsNullOrWhiteSpace(dxfPath));
        File.Delete(dxfPath);
        var vm = files.CreateViewModel();

        var result = await vm.LoadProjectFromPathAsync(path);

        Assert.True(result.IsLoaded);
        Assert.NotEmpty(vm.CadPads);
        Assert.StartsWith("Warning: The DXF file was not found:", vm.StatusText, StringComparison.Ordinal);
        Assert.Contains(dxfPath, vm.StatusText, StringComparison.Ordinal);
        Assert.Contains("Using the DXF copy stored in the project.", vm.StatusText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task LoadProject_FallbackAndSkippedGroupTogether_ShowsBothWarningsInOneStatusMessage()
    {
        using var files = new LoadingModeTestScope();
        var saver = files.CreateViewModel();
        saver.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        await saver.OpenDxfCommand.ExecuteAsync(null);
        Assert.True(await saver.SaveProjectAsync());
        var path = files.PathFor("project.json");
        var project = JsonProjectStore.Load(path);
        var dxfPath = project.LastDxfPath!;
        CadPad source = DxfPadImporter.ImportForCadLoad(dxfPath, new DxfImportOptions()).Cad.Pads[0];
        project.DxfCombinedCadGroups =
        [
            new ProjectDxfCombinedCadGroup
            {
                GroupId = 101,
                SourceCadIds = [source.Id],
                OutputPads =
                [
                    new ProjectCadPadSnapshot
                    {
                        Id = source.Id + 101,
                        Name = "101",
                        Layer = source.Layer,
                        Vertices = [new Point2(0, 0), new Point2(10, 0)]
                    }
                ]
            }
        ];
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);
        File.Delete(dxfPath);
        var vm = files.CreateViewModel();

        var result = await vm.LoadProjectFromPathAsync(path);

        Assert.True(result.IsLoaded);
        Assert.StartsWith("Warning: The DXF file was not found:", vm.StatusText, StringComparison.Ordinal);
        Assert.Contains("Using the DXF copy stored in the project.", vm.StatusText, StringComparison.Ordinal);
        Assert.Contains("Merged DXF groups could not be restored: 101", vm.StatusText, StringComparison.Ordinal);
        Assert.Contains("They stay in the project file.", vm.StatusText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task LoadProject_FallbackThenReadablePathOnTheSameViewModel_ClearsTheFallbackWarning()
    {
        using var files = new LoadingModeTestScope();
        var saver = files.CreateViewModel();
        saver.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        await saver.OpenDxfCommand.ExecuteAsync(null);
        Assert.True(await saver.SaveProjectAsync());
        var path = files.PathFor("project.json");
        var dxfPath = JsonProjectStore.Load(path).LastDxfPath!;
        var dxfBytes = TestFiles.ReadBytes(dxfPath);
        File.Delete(dxfPath);
        var vm = files.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);
        Assert.Contains("Using the DXF copy stored in the project.", vm.StatusText, StringComparison.Ordinal);
        TestFiles.WriteBytes(dxfPath, dxfBytes);

        var result = await vm.LoadProjectFromPathAsync(path);

        Assert.True(result.IsLoaded);
        Assert.DoesNotContain("DXF copy stored in the project", vm.StatusText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task LoadProject_DxfPathReadable_ShowsNoFallbackWarning()
    {
        using var files = new LoadingModeTestScope();
        var saver = files.CreateViewModel();
        saver.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        await saver.OpenDxfCommand.ExecuteAsync(null);
        Assert.True(await saver.SaveProjectAsync());
        var vm = files.CreateViewModel();

        var result = await vm.LoadProjectFromPathAsync(files.PathFor("project.json"));

        Assert.True(result.IsLoaded);
        Assert.NotEmpty(vm.CadPads);
        Assert.DoesNotContain("DXF copy stored in the project", vm.StatusText, StringComparison.Ordinal);
    }
}
