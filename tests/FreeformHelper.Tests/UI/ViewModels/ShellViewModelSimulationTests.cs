using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ShellViewModelSimulationTests
{
    private const int NullDiffValue = 65535;
    private static readonly int[] _simulationDiffIndices = { 10, 11 };

    [Fact]
    public async Task ShowSimulationCommand_ActivatesSimulationPlaceholderPage_WhenWorkspaceCannotBeBuilt()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };

        await shell.ShowSimulationCommand.ExecuteAsync(null);

        Assert.True(shell.IsSimulationActive);
        Assert.False(shell.IsWorkspaceActive);
        Assert.Same(shell.Simulation, shell.CurrentViewModel);
        Assert.True(shell.Simulation.HasNoWorkspace);
    }

    [Fact]
    public async Task ShowSimulationCommand_ShowsSimulationHostBeforeDelayedBuildCompletes()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Func<Task> buildWorkspace = async () =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
        };
        shell.Simulation.RequestBuildWorkspaceAsync = buildWorkspace;

        var showTask = shell.ShowSimulationCommand.ExecuteAsync(null);
        await entered.Task;

        Assert.True(shell.IsSimulationActive);
        Assert.False(shell.IsWorkspaceActive);
        Assert.Same(shell.Simulation, shell.CurrentViewModel);
        Assert.True(shell.Simulation.IsBuildingWorkspace);

        release.SetResult();
        await showTask;
    }

    [Fact]
    public async Task ShowSimulationAsync_BindsWorkspaceIntoSimulationPage()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var workspaceViewModel = CreateWorkspace(shell.FreeformHelper.SimulationWorkspaceSourceRevision);

        await shell.ShowSimulationAsync(workspaceViewModel);

        Assert.True(shell.IsSimulationActive);
        Assert.Same(shell.Simulation, shell.CurrentViewModel);
        Assert.Same(workspaceViewModel, shell.Simulation.CurrentWorkspace);
        Assert.False(shell.Simulation.IsWorkspaceStale);
    }

    [Fact]
    public async Task ShowSimulationCommand_HealthyWorkspace_BuildsOnlyOnFirstSelection()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var workspace = CreateWorkspace(shell.FreeformHelper.SimulationWorkspaceSourceRevision);
        var buildCount = 0;
        shell.Simulation.RequestBuildWorkspaceAsync = () =>
        {
            buildCount++;
            shell.Simulation.CurrentWorkspace = workspace;
            return Task.CompletedTask;
        };
        Assert.Null(shell.Simulation.CurrentWorkspace);
        Assert.Equal(0, buildCount);

        await shell.ShowSimulationCommand.ExecuteAsync(null);
        await shell.ShowSimulationCommand.ExecuteAsync(null);
        shell.ShowWorkspaceCommand.Execute(null);
        await shell.ShowSimulationCommand.ExecuteAsync(null);

        Assert.Equal(1, buildCount);
        Assert.Same(workspace, shell.Simulation.CurrentWorkspace);
    }

    [Fact]
    public async Task ShowSimulationCommand_RepeatedSelectionWithoutWorkspace_RetriesBuild()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var buildCount = 0;
        shell.Simulation.RequestBuildWorkspaceAsync = () =>
        {
            buildCount++;
            return Task.CompletedTask;
        };
        await shell.ShowSimulationCommand.ExecuteAsync(null);

        await shell.ShowSimulationCommand.ExecuteAsync(null);

        Assert.Equal(2, buildCount);
        Assert.True(shell.Simulation.HasNoWorkspace);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReturningToSimulationKeepsInputsUntilExplicitRefreshAsync(bool useCsv)
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var workspace = CreateWorkspace(shell.FreeformHelper.SimulationWorkspaceSourceRevision);
        await shell.ShowSimulationAsync(workspace);
        if (useCsv)
        {
            workspace.PickOpenDiffCsvPathsAsync = () =>
                Task.FromResult<IReadOnlyList<string>>([SimulationWorkspaceTestData.WriteTwoFrameCsv()]);
            await workspace.ImportCsvCommand.ExecuteAsync(null);
            Assert.True(workspace.HasCsvData);
            workspace.TogglePlaybackCommand.Execute(null);
        }
        else
        {
            workspace.SelectRegularPad(0);
            workspace.SelectedManualValue = 12;
            workspace.ApplySelectedOverrideCommand.Execute(null);
            Assert.True(workspace.HasManualOverrides);
        }

        shell.ShowWorkspaceCommand.Execute(null);
        shell.Simulation.UpdateSourceRevision(workspace.SourceRevision + 1);
        shell.Simulation.RequestBuildWorkspaceAsync = () =>
        {
            shell.Simulation.CurrentWorkspace = CreateWorkspace(shell.Simulation.SourceRevision);
            return Task.CompletedTask;
        };

        await shell.ShowSimulationCommand.ExecuteAsync(null);

        Assert.Same(workspace, shell.Simulation.CurrentWorkspace);
        Assert.True(shell.Simulation.IsWorkspaceStale);
        Assert.Equal(useCsv, workspace.HasCsvData);
        Assert.Equal(!useCsv, workspace.HasManualOverrides);
        Assert.Equal(useCsv, workspace.IsPlaybackRunning);

        await shell.Simulation.OpenSimulationCommand.ExecuteAsync(null);
        Assert.False(workspace.IsPlaybackRunning);
        Assert.NotSame(workspace, shell.Simulation.CurrentWorkspace);
        Assert.False(shell.Simulation.IsWorkspaceStale);
    }

    [Fact]
    public async Task ShowSimulationCommand_RepeatedSelectionWithStaleWorkspace_RebuildsWorkspace()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var revision = shell.FreeformHelper.SimulationWorkspaceSourceRevision;
        await shell.ShowSimulationAsync(CreateWorkspace(revision));
        var refreshedWorkspace = CreateWorkspace(revision + 1);
        shell.Simulation.UpdateSourceRevision(revision + 1);
        var buildCount = 0;
        shell.Simulation.RequestBuildWorkspaceAsync = () =>
        {
            buildCount++;
            shell.Simulation.CurrentWorkspace = refreshedWorkspace;
            return Task.CompletedTask;
        };

        await shell.ShowSimulationCommand.ExecuteAsync(null);

        Assert.Equal(1, buildCount);
        Assert.Same(refreshedWorkspace, shell.Simulation.CurrentWorkspace);
        Assert.False(shell.Simulation.IsWorkspaceStale);
    }

    [AvaloniaTheory]
    [InlineData(100d, false)]
    [InlineData(1000d, true)]
    public async Task ExportRequestsRefreshInsteadOfUsingAnOldAuditAsync(double input, bool exceededCap)
    {
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await files.CreateExportReadyAsync();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = true };
        var grid = TestGeometryFactory.CreateLinearRegularGrid([9, 10]);
        var table = new NotchTable([NotchExportSelectionTestData.CreateLinkedRow(combinePercent: 100)]);
        var session = SimulationWorkspaceTestData.CreateSession(grid, table, vm.SimulationWorkspaceSourceRevision);
        var workspace = SimulationWorkspaceTestData.CreateViewModel(session);
        workspace.GlobalValue = input;
        shell.Simulation.CurrentWorkspace = workspace;
        Assert.Equal(exceededCap, workspace.HasSimulationSafetyViolations);
        shell.Simulation.UpdateSourceRevision(workspace.SourceRevision + 1);
        NotchExportSelectionViewModel? dialog = null;
        vm.OpenNotchExportSelectionAsync = selection =>
        {
            dialog = selection;
            return Task.FromResult<NotchTable?>(selection.BuildSelectedTable());
        };
        var reachedSave = false;
        vm.PickSaveNotchPathAsync = (_, _) =>
        {
            reachedSave = true;
            return Task.FromResult<string?>(null);
        };

        await vm.ExportNotchCommand.ExecuteAsync(null);

        Assert.NotNull(dialog);
        Assert.False(dialog.IsSimulationSafetyClean);
        Assert.False(dialog.TryGetExportBlockMessage(out _, out _));
        Assert.Contains("Refresh Simulation", dialog.SimulationSafetyExportSummaryText, StringComparison.Ordinal);
        Assert.True(reachedSave);
    }

    [Fact]
    public void SimulationSafetyOverview_WhenWorkspaceHasNoCells_UsesNotRunAvailabilityStatus()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var grid = TestGeometryFactory.CreateLinearRegularGrid(Array.Empty<int>());
        var workspaceViewModel = new SimulationWorkspaceViewModel(
            new SimulationWorkspaceUseCase(new NotchApplySimulationReviewUseCase()),
            new SimulationWorkspaceSession(
                grid,
                new NotchTable(Array.Empty<NotchTableRow>()),
                NullDiffValue,
                SourceRevision: shell.FreeformHelper.SimulationWorkspaceSourceRevision,
                ActiveRegularPadIds: new HashSet<int>()));

        shell.Simulation.CurrentWorkspace = workspaceViewModel;

        var snapshot = Assert.IsType<SimulationScenarioSnapshot>(workspaceViewModel.GetSimulationScenarioSnapshot());
        Assert.True(snapshot.SimulationResult.IsSupported);
        Assert.False(snapshot.SafetyAudit.HasCells);
        Assert.Equal("EMS safety: no simulation cells.", workspaceViewModel.SimulationSafetySummaryText);
        Assert.Equal(
            ("Simulation not run", "Simulation not run"),
            (workspaceViewModel.SimulationSafetyStatusText, shell.FreeformHelper.SimulationSafetyOverview.Current.StatusText));
        Assert.False(shell.FreeformHelper.SimulationSafetyOverview.Current.HasAudit);
        Assert.False(shell.FreeformHelper.SimulationSafetyOverview.Current.HasRisk);
    }

    [Fact]
    public async Task SimulationActiveWithoutWorkspace_PrewarmsArtifactsAfterWorkspaceSourceChanges()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };

        await shell.ShowSimulationCommand.ExecuteAsync(null);

        Assert.True(shell.IsSimulationActive);
        Assert.True(shell.Simulation.HasNoWorkspace);

        var prewarmCount = 0;
        shell.Simulation.RequestPrewarmWorkspaceAsync = () =>
        {
            prewarmCount++;
            return Task.CompletedTask;
        };

        shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();

        await WaitForConditionAsync(() => prewarmCount == 1);
        Assert.Equal(1, prewarmCount);
        Assert.True(shell.Simulation.HasNoWorkspace);
        Assert.Null(shell.Simulation.CurrentWorkspace);
    }

    [Fact]
    public async Task WorkspaceSourceChanges_PrewarmsSimulationArtifactsWhenWorkspaceNotCreated()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };

        Assert.True(shell.IsWorkspaceActive);
        Assert.True(shell.Simulation.HasNoWorkspace);

        var prewarmCount = 0;
        shell.Simulation.RequestPrewarmWorkspaceAsync = () =>
        {
            prewarmCount++;
            return Task.CompletedTask;
        };

        shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();

        await WaitForConditionAsync(() => prewarmCount == 1);
        Assert.Equal(1, prewarmCount);
        Assert.True(shell.Simulation.HasNoWorkspace);
        Assert.Null(shell.Simulation.CurrentWorkspace);
        Assert.True(shell.IsWorkspaceActive);
        Assert.False(shell.IsSimulationActive);
    }

    [Fact]
    public async Task WorkspaceSourceChanges_RebuildsStaleSimulationWorkspace_WhenWorkspaceIsPristine()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var grid = TestGeometryFactory.CreateLinearRegularGrid(_simulationDiffIndices);
        var initialWorkspace = new SimulationWorkspaceViewModel(
            new SimulationWorkspaceUseCase(new NotchApplySimulationReviewUseCase()),
            new SimulationWorkspaceSession(
                grid,
                SimulationWorkspaceTestData.CreateSampleTable(),
                NullDiffValue,
                SourceRevision: shell.FreeformHelper.SimulationWorkspaceSourceRevision,
                ActiveRegularPadIds: grid.Pads.Select(static pad => pad.RegularPadId).ToHashSet()));
        shell.Simulation.CurrentWorkspace = initialWorkspace;

        var prewarmCount = 0;
        shell.Simulation.RequestPrewarmWorkspaceAsync = () =>
        {
            prewarmCount++;
            var grid = TestGeometryFactory.CreateLinearRegularGrid(_simulationDiffIndices);
            shell.Simulation.CurrentWorkspace = new SimulationWorkspaceViewModel(
                new SimulationWorkspaceUseCase(new NotchApplySimulationReviewUseCase()),
                new SimulationWorkspaceSession(
                    grid,
                    SimulationWorkspaceTestData.CreateSampleTable(),
                    NullDiffValue,
                    SourceRevision: shell.FreeformHelper.SimulationWorkspaceSourceRevision,
                    ActiveRegularPadIds: grid.Pads.Select(static pad => pad.RegularPadId).ToHashSet()));
            return Task.CompletedTask;
        };

        shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();

        await WaitForConditionAsync(() => prewarmCount == 1);
        Assert.Equal(1, prewarmCount);
        Assert.NotSame(initialWorkspace, shell.Simulation.CurrentWorkspace);
    }

    [Fact]
    public async Task WorkspaceSourceChanges_BurstOnlyPrewarmsOnce()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;
        var grid = TestGeometryFactory.CreateLinearRegularGrid(_simulationDiffIndices);
        shell.Simulation.CurrentWorkspace = new SimulationWorkspaceViewModel(
            new SimulationWorkspaceUseCase(new NotchApplySimulationReviewUseCase()),
            new SimulationWorkspaceSession(
                grid,
                SimulationWorkspaceTestData.CreateSampleTable(),
                NullDiffValue,
                SourceRevision: shell.FreeformHelper.SimulationWorkspaceSourceRevision,
                ActiveRegularPadIds: grid.Pads.Select(static pad => pad.RegularPadId).ToHashSet()));

        var prewarmCount = 0;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        shell.Simulation.RequestPrewarmWorkspaceAsync = () =>
        {
            Interlocked.Increment(ref prewarmCount);
            entered.TrySetResult();
            return release.Task.WaitAsync(TestContext.Current.CancellationToken);
        };

        try
        {
            shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();
            shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();
            shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();

            await entered.Task.WaitAsync(TimeSpan.FromMilliseconds(1200), TestContext.Current.CancellationToken);
            release.SetResult();
            await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName)
                .WaitAsync(TimeSpan.FromMilliseconds(1200), TestContext.Current.CancellationToken);

            Assert.Equal(1, Volatile.Read(ref prewarmCount));
        }
        finally
        {
            release.TrySetResult();
        }
    }

    [Fact]
    public async Task WorkspaceSourceChangeDrain_WhenThePrewarmFails_EndsWithoutRestarting()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;
        var prewarmCount = 0;
        shell.Simulation.RequestPrewarmWorkspaceAsync = () =>
        {
            prewarmCount++;
            throw new InvalidOperationException("prewarm rejected");
        };

        shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();
        await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName);

        Assert.Equal(1, prewarmCount);
    }

    [Fact]
    public async Task WorkspaceSourceChangeDrain_WhenThePrewarmRunsOutOfMemory_PropagatesAndDoesNotRestart()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;
        var failure = (OutOfMemoryException)RuntimeHelpers.GetUninitializedObject(typeof(OutOfMemoryException));
        var prewarmCount = 0;
        shell.Simulation.RequestPrewarmWorkspaceAsync = () =>
        {
            prewarmCount++;
            throw failure;
        };

        shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();
        await Assert.ThrowsAsync<OutOfMemoryException>(() =>
            work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName));

        Assert.Equal(1, prewarmCount);
    }

    [Fact]
    public async Task WorkspaceSourceChangeDrain_AfterOutOfMemory_StartsAgainOnTheNextSourceChange()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;
        var failure = (OutOfMemoryException)RuntimeHelpers.GetUninitializedObject(typeof(OutOfMemoryException));
        var prewarmCount = 0;
        shell.Simulation.RequestPrewarmWorkspaceAsync = () =>
        {
            prewarmCount++;
            if (prewarmCount == 1)
            {
                throw failure;
            }

            return Task.CompletedTask;
        };

        shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();
        await Assert.ThrowsAsync<OutOfMemoryException>(() =>
            work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName));
        Assert.Equal(1, prewarmCount);
        Assert.Equal(1, work.StartedCount(ShellViewModel.WorkspaceSourceChangeDrainWorkName));

        shell.FreeformHelper.NotifySimulationWorkspaceSourceChanged();
        await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName);

        Assert.Equal(2, work.StartedCount(ShellViewModel.WorkspaceSourceChangeDrainWorkName));
        Assert.Equal(2, prewarmCount);
    }

    [AvaloniaFact]
    public async Task LoadProject_BackgroundPrewarm_KeepsProjectClean()
    {
        using var files = new SyntheticWorkflowProjectScope();
        var vm = await files.LoadAsync();
        using var lifetime = new SettingsDraftTestScope(vm);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var shell = new ShellViewModel(vm, new RecordingShellTimingProbe { WorkspaceBuildPause = release.Task })
        {
            IsDevPageAvailable = true,
        };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;

        try
        {
            var result = await vm.LoadProjectFromPathAsync(files.PathFor("project.json"));
            Assert.True(result.IsLoaded, result.Message);
            Assert.False(vm.HasUnsavedChanges);
        }
        finally
        {
            release.TrySetResult();
            await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName)
                .WaitAsync(TestContext.Current.CancellationToken);
        }

        Assert.StartsWith("Simulation ready.", vm.LastSimulationWorkspaceAttemptMessage, StringComparison.Ordinal);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.ShouldPromptSaveOnExit());
    }

    private static async Task WaitForConditionAsync(Func<bool> predicate, int timeoutMs = 1200)
    {
        using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        watchdog.CancelAfter(timeoutMs);
        while (!predicate())
        {
            TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
            if (watchdog.IsCancellationRequested)
            {
                throw new TimeoutException("Condition was not satisfied within timeout.");
            }

            await Task.Yield();
        }
    }

    private static SimulationWorkspaceViewModel CreateWorkspace(int sourceRevision)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid(_simulationDiffIndices);
        return new SimulationWorkspaceViewModel(
            new SimulationWorkspaceUseCase(new NotchApplySimulationReviewUseCase()),
            new SimulationWorkspaceSession(
                grid,
                SimulationWorkspaceTestData.CreateSampleTable(),
                NullDiffValue,
                SourceRevision: sourceRevision,
                ActiveRegularPadIds: grid.Pads.Select(static pad => pad.RegularPadId).ToHashSet()));
    }
}
