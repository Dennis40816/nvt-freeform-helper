// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class CoordinatePlannerLayerOptionsTests
{
    [ExampleDataFact]
    public async Task CreateCoordinatePlannerWorkspaceSessionAsync_IncludesHiddenLayerOptions()
    {
        var vm = new FreeformHelperViewModel();
        var repoRoot = TestPaths.RepoRoot;
        var projectPath = Path.Combine(repoRoot, "example", "BOE36.35", "project_3635.json");
        using var fixture = ExampleProjectFixture.Create(projectPath);
        vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(fixture.ProjectPath);

        await vm.LoadProjectCommand.ExecuteAsync(null);

        var targetLayer = vm.LayerToggles.FirstOrDefault(static toggle => toggle.IsSelected);
        Assert.NotNull(targetLayer);
        var targetLayerName = targetLayer!.Name;

        targetLayer.IsSelected = false;

        var session = await vm.CreateCoordinatePlannerWorkspaceSessionAsync();

        Assert.NotNull(session);
        Assert.Contains(targetLayerName, session!.VisibleLayerNames, StringComparer.OrdinalIgnoreCase);
    }
}
