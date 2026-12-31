using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed partial class RuntimeQueryUseCaseTests
{
    [Fact]
    public async Task ExecuteAsync_QueryLoadProject_WithoutPath_ReturnsInvalidArguments()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };

        var response = await ExecuteQueryAsync(shell, "load-project");

        Assert.False(response.Ok);
        Assert.Equal("INVALID_ARGUMENTS", response.Error?.Code);
        Assert.Contains("--path", response.Error?.Message, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task ExecuteAsync_QueryLoadProject_KeepsUnsavedEditsUntilTheProjectIsSaved()
    {
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("replacement.json");
        var vm = await files.CreateSavedCadAsync("current.json");
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        await ProjectLoadCharacterizationScope.HideOnlyPadAsync(vm);
        var path = files.PathFor("replacement.json");

        var response = await ExecuteQueryAsync(shell, "load-project", ("path", path));

        Assert.False(response.Ok);
        Assert.Equal("NOT_READY", response.Error?.Code);
        Assert.Contains("save", response.Error?.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(vm.HasUnsavedChanges);
        Assert.Equal(1, vm.DeletedCadPadCount);
        Assert.True(await vm.SaveProjectAsync());
        var retry = await ExecuteQueryAsync(shell, "load-project", ("path", path));
        Assert.True(retry.Ok, retry.Error?.Message);
        Assert.Single(vm.CadPads);
    }

    [AvaloniaFact]
    public async Task ExecuteAsync_QueryLoadProject_KeepsMaskImportedBeforeFirstDxf()
    {
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("replacement.json");
        var vm = files.CreateViewModel();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = 2;
        cascade.YChannels = 1;
        await vm.WaitForGridRebuildIdleAsync();
        var mask = SimulationWorkspaceTestData.WriteSingleFrameCsv();
        vm.PickOpenRegularVisibilityMaskPathAsync = () => Task.FromResult<string?>(mask);
        await vm.ImportRegularVisibilityMaskCommand.ExecuteAsync(null);
        Assert.True(vm.RegularMask.Workflow.Mask.HasLoadedMask, vm.StatusText);

        var response = await ExecuteQueryAsync(shell, "load-project", ("path", files.PathFor("replacement.json")));

        Assert.Equal("NOT_READY", response.Error?.Code);
        Assert.Equal(mask, vm.RegularMask.Workflow.SourcePath);
        Assert.True(vm.HasUnsavedChanges);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecuteAsync_QueryLoadProject_AllowsReloadAfterDiagnosticsOrCancelledSave(bool runDiagnostics)
    {
        using var files = new ProjectLoadCharacterizationScope();
        await files.CreateSavedCadAsync("current.json");
        var vm = files.CreateViewModel();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        var project = ("path", files.PathFor("current.json"));
        var loaded = await ExecuteQueryAsync(shell, "load-project", project);
        Assert.True(loaded.Ok, loaded.Error?.Message);
        Assert.False(vm.HasUnsavedChanges);

        if (runDiagnostics)
        {
            var diagnostics = await ExecuteQueryAsync(shell, "run-step", ("step", "4"));
            Assert.True(diagnostics.Ok, diagnostics.Error?.Message);
        }
        else
        {
            vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(null);
            Assert.False(await vm.SaveProjectAsync());
        }

        var reload = await ExecuteQueryAsync(shell, "load-project", project);

        Assert.True(reload.Ok, $"{reload.Error?.Code} {reload.Error?.Message}");
    }

    [Fact]
    public async Task ExecuteAsync_QueryLoadProject_WithUnreadableProjectFile_ReturnsLoadFailedAndLeavesTheShellEmpty()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var directory = TestFiles.CreateTempDirectory();
        var path = Path.Combine(directory.FullName, "broken-project.json");
        try
        {
            await using (var writer = new StreamWriter(path, append: false))
            {
                await writer.WriteAsync("{");
            }

            var response = await ExecuteQueryAsync(shell, "load-project", ("path", path));

            Assert.False(response.Ok);
            Assert.Equal("LOAD_FAILED", response.Error?.Code);
            Assert.Empty(shell.FreeformHelper.CadPads);
            Assert.Empty(shell.FreeformHelper.RegularPads);
            Assert.Equal(ProjectSessionMode.Ready, shell.FreeformHelper.SessionMode);
        }
        finally
        {
            TestDirectoryCleanup.DeleteBestEffort(directory.FullName);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("5")]
    [InlineData("x")]
    public async Task ExecuteAsync_QueryRunStep_WithMissingOrOutOfRangeStep_ReturnsInvalidArguments(string? step)
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var args = step is null ? Array.Empty<(string, string)>() : [("step", step)];

        var response = await ExecuteQueryAsync(shell, "run-step", args);

        Assert.False(response.Ok);
        Assert.Equal("INVALID_ARGUMENTS", response.Error?.Code);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("4")]
    public async Task ExecuteAsync_QueryRunStep_WithoutAProjectLoaded_ReturnsStepNotReady(string step)
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };

        var response = await ExecuteQueryAsync(shell, "run-step", ("step", step));

        Assert.False(response.Ok);
        Assert.Equal("STEP_NOT_READY", response.Error?.Code);
        Assert.False(string.IsNullOrWhiteSpace(response.Error?.Message));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("6")]
    public async Task ExecuteAsync_QueryClearStep_WithMissingOrOutOfRangeStep_ReturnsInvalidArguments(string? step)
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var args = step is null ? Array.Empty<(string, string)>() : [("step", step)];

        var response = await ExecuteQueryAsync(shell, "clear-step", args);

        Assert.False(response.Ok);
        Assert.Equal("INVALID_ARGUMENTS", response.Error?.Code);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("3")]
    [InlineData("4")]
    [InlineData("5")]
    public async Task ExecuteAsync_QueryClearStep_WithoutAProjectLoaded_SucceedsAndReportsAnEmptyWorkflow(string step)
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };

        var response = await ExecuteQueryAsync(shell, "clear-step", ("step", step));

        Assert.True(response.Ok, $"{response.Error?.Code}:{response.Error?.Message}");
        var root = SerializeToRootElement(response.Data);
        Assert.Equal(int.Parse(step, System.Globalization.CultureInfo.InvariantCulture), root.GetProperty("step").GetInt32());
        var workflow = root.GetProperty("workflow");
        Assert.False(workflow.GetProperty("hasCad").GetBoolean());
        Assert.False(workflow.GetProperty("hasGrid").GetBoolean());
        Assert.False(workflow.GetProperty("hasStep1Result").GetBoolean());
        Assert.False(workflow.GetProperty("hasStep4Result").GetBoolean());
    }
}
