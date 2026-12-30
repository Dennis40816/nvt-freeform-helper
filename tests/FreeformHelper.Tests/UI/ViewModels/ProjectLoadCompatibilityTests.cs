// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ProjectLoadCompatibilityTests : FreeformHelperViewModelTestBase
{
    [Fact]
    public async Task LoadProject_SkipsACombinedGroupWhoseOutputPadHasTooFewVertices()
    {
        var combinedCount = await LoadProjectWithCombinedGroupsAsync(vertexCounts: [2]);

        Assert.Equal(0, combinedCount);
    }

    [Fact]
    public async Task LoadProject_ReplaysTheValidGroupsAroundAnInvalidOne()
    {
        var combinedCount = await LoadProjectWithCombinedGroupsAsync(vertexCounts: [2, 4]);

        Assert.Equal(1, combinedCount);
    }

    private static async Task<int> LoadProjectWithCombinedGroupsAsync(int[] vertexCounts)
    {
        var dxfPath = CreateTempDxfFile(("L1", 0, 0, 10, 10), ("L1", 8, 0, 18, 10));
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            CadPadSet cad = DxfPadImporter.ImportForCadLoad(dxfPath, new DxfImportOptions()).Cad;
            var sourceCadIds = cad.Pads.Select(static pad => pad.Id).OrderBy(static id => id).ToList();
            var maxCadId = sourceCadIds.Max();
            var project = new ProjectFile { LastDxfPath = dxfPath };
            for (var index = 0; index < vertexCounts.Length; index++)
            {
                project.DxfCombinedCadGroups.Add(CreateCombinedGroup(index + 1, sourceCadIds, maxCadId + 1 + index, vertexCounts[index]));
            }

            var projectPath = Path.Combine(directory.FullName, "combined-groups.json");
            await new JsonProjectStore().SaveAsync(projectPath, project, TestContext.Current.CancellationToken);

            var vm = new FreeformHelperViewModel
            {
                PickLoadProjectPathAsync = () => Task.FromResult<string?>(projectPath),
            };
            await vm.LoadProjectCommand.ExecuteAsync(null);

            return vm.CombinedCadPadCount;
        }
        finally
        {
            File.Delete(dxfPath);
            directory.Delete(recursive: true);
        }
    }

    private static ProjectDxfCombinedCadGroup CreateCombinedGroup(int groupId, List<int> sourceCadIds, int outputPadId, int vertexCount)
    {
        var vertices = new[]
        {
            new Point2(0, 0),
            new Point2(10, 0),
            new Point2(10, 10),
            new Point2(0, 10),
        };

        return new ProjectDxfCombinedCadGroup
        {
            GroupId = groupId,
            SourceCadIds = sourceCadIds,
            OutputPads =
            [
                new ProjectCadPadSnapshot
                {
                    Id = outputPadId,
                    Name = $"COMB_{outputPadId}",
                    Layer = "L1",
                    Vertices = [.. vertices.Take(vertexCount)],
                },
            ],
        };
    }

    [AvaloniaFact]
    public async Task LoadProject_UnknownNumericExportType_KeepsChosenFormatAndStillAcceptsKnownTypeAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        var selected = vm.NotchExportFileTypeOptions.Single(
            static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Cv22);
        vm.SelectedNotchExportFileTypeOption = selected;
        var project = new ProjectFile();
        project.Settings.View.AutoReplayStep2AfterProjectLoad = false;
        project.UiSnapshot.View.NotchExportFileType = "999";
        var path = files.PathFor("project.json");
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);

        await vm.LoadProjectCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Equal(selected, vm.SelectedNotchExportFileTypeOption);
        Assert.False(vm.HasUnsavedChanges);
        project.UiSnapshot.View.NotchExportFileType = "Csv";
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);

        await vm.LoadProjectCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);

        Assert.Equal(FreeformHelperViewModel.NotchExportFileType.Csv, vm.SelectedNotchExportFileTypeOption.Value);
        Assert.False(vm.HasUnsavedChanges);
    }
}
