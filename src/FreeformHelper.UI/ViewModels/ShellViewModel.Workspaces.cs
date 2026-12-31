using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class ShellViewModel
{
    private async Task BuildSimulationWorkspaceAsync()
    {
        var viewModel = await BuildOrBindSimulationWorkspaceAsync(silent: false, overwriteExistingWorkspace: true);
        if (viewModel is null)
        {
            return;
        }

        await ShowSimulationAsync(viewModel);
    }

    private async Task PrewarmSimulationWorkspaceAsync()
    {
        await _simulationWorkspaceBuildGate.WaitAsync();
        try
        {
            await _timingProbe.WorkspaceBuildPauseAsync();
            if (Simulation.HasWorkspace)
            {
                await BuildOrBindSimulationWorkspaceCoreAsync(silent: true, overwriteExistingWorkspace: Simulation.NeedsAutomaticBuild);
                return;
            }

            var session = await FreeformHelper.CreateSimulationWorkspaceSessionAsync(silent: true);
            if (session is not null)
            {
                Simulation.SetBuildFailure(string.Empty);
            }
        }
        finally
        {
            ReleaseWorkspaceBuildGate(_simulationWorkspaceBuildGate);
        }
    }

    private Task BuildCoordinatePlannerWorkspaceAsync() => BuildOrBindCoordinatePlannerWorkspaceAsync(silent: false);

    private Task PrewarmCoordinatePlannerWorkspaceAsync() => BuildOrBindCoordinatePlannerWorkspaceAsync(silent: true);

    private async Task<SimulationWorkspaceViewModel?> BuildOrBindSimulationWorkspaceAsync(bool silent, bool overwriteExistingWorkspace)
    {
        await _simulationWorkspaceBuildGate.WaitAsync();
        try
        {
            await _timingProbe.WorkspaceBuildPauseAsync();
            return await BuildOrBindSimulationWorkspaceCoreAsync(silent, overwriteExistingWorkspace);
        }
        finally
        {
            ReleaseWorkspaceBuildGate(_simulationWorkspaceBuildGate);
        }
    }

    private async Task<SimulationWorkspaceViewModel?> BuildOrBindSimulationWorkspaceCoreAsync(bool silent, bool overwriteExistingWorkspace)
    {
        if (!overwriteExistingWorkspace && Simulation.CurrentWorkspace is not null)
        {
            return Simulation.CurrentWorkspace;
        }

        var session = await FreeformHelper.CreateSimulationWorkspaceSessionAsync(
            silent,
            silent ? null : Simulation.ReportBuildProgress);
        if (session is null)
        {
            Simulation.SetBuildFailure(FreeformHelper.LastSimulationWorkspaceAttemptMessage);
            return null;
        }

        if (!silent)
        {
            Simulation.ReportBuildProgress("Opening simulation workspace...");
        }

        var viewModel = new SimulationWorkspaceViewModel(_simulationWorkspaceUseCase, session) { UiEvents = UiEvents };
        Simulation.UpdateSourceRevision(FreeformHelper.SimulationWorkspaceSourceRevision);
        Simulation.SetBuildFailure(string.Empty);
        Simulation.CurrentWorkspace = viewModel;
        return viewModel;
    }

    private async Task BuildOrBindCoordinatePlannerWorkspaceAsync(bool silent)
    {
        await _coordinatePlannerWorkspaceBuildGate.WaitAsync();
        try
        {
            await _timingProbe.WorkspaceBuildPauseAsync();
            if (silent && CoordinatePlanner.CurrentWorkspace is not null)
            {
                return;
            }

            var session = await FreeformHelper.CreateCoordinatePlannerWorkspaceSessionAsync(silent);
            if (session is null)
            {
                BindCoordinateWorkspace(null);
                return;
            }

            var viewModel = new CoordinatePlannerWorkspaceViewModel(
                _coordinatePlannerWorkspaceUseCase, session, CoordinatePlanner.CustomInputs)
            { UiEvents = UiEvents };
            if (silent)
            {
                BindCoordinateWorkspace(viewModel);
                return;
            }

            await ShowCoordinateAsync(viewModel);
        }
        finally
        {
            ReleaseWorkspaceBuildGate(_coordinatePlannerWorkspaceBuildGate);
        }
    }

    private void BindCoordinateWorkspace(CoordinatePlannerWorkspaceViewModel? workspace)
    {
        if (CoordinatePlanner.CurrentWorkspace is { } previous)
        {
            previous.WorkspacePreferencesChanged -= OnCoordinateWorkspacePreferencesChanged;
        }

        CoordinatePlanner.CurrentWorkspace = workspace;
        if (workspace is not null)
        {
            workspace.WorkspacePreferencesChanged += OnCoordinateWorkspacePreferencesChanged;
            OnCoordinateWorkspacePreferencesChanged(workspace.BuildWorkspacePreferences());
        }
    }

    private void ReleaseWorkspaceBuildGate(SemaphoreSlim gate)
    {
        try
        {
            gate.Release();
        }
        catch (ObjectDisposedException) when (_isDisposed)
        {
            // Closing the shell may dispose the gate while its build is still running.
        }
    }

    private void OnFreeformHelperWorkspaceSourceChanged(object? sender, EventArgs e)
    {
        CoordinatePlanner.UpdateSourceRevision(FreeformHelper.WorkspaceDerivedSourceRevision);
        if (!ReferenceEquals(_coordinateProject, FreeformHelper.ProjectSession.Document))
        {
            _coordinateProject = FreeformHelper.ProjectSession.Document;
            BindCoordinateWorkspace(null);
            CoordinatePlanner.ResetCustomInputs();
        }

        Interlocked.Increment(ref _pendingWorkspaceSourceChangeVersion);
        TryRunWorkspaceSourceChangeDrain();
    }

    private void TryRunWorkspaceSourceChangeDrain()
    {
        if (Interlocked.CompareExchange(ref _workspaceSourceChangeDrainRunning, 1, 0) != 0)
        {
            return;
        }

        BackgroundWork.Run(WorkspaceSourceChangeDrainWorkName, RunWorkspaceSourceChangeDrainAsync);
    }

    private async Task RunWorkspaceSourceChangeDrainAsync()
    {
        // Only a finished pass may start the next one. After out-of-memory the version stays behind, and a
        // restart would run the same work again at once.
        var mayRestart = false;
        try
        {
            while (true)
            {
                var processedVersion = Volatile.Read(ref _processedWorkspaceSourceChangeVersion);
                var targetVersion = Volatile.Read(ref _pendingWorkspaceSourceChangeVersion);
                if (targetVersion <= processedVersion)
                {
                    break;
                }

                // Keep prewarm strictly in background: do not contend with foreground Step5 export.
                if (FreeformHelper.IsNotchExporting)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200), TimeProvider.System, CancellationToken.None);
                    continue;
                }

                Simulation.UpdateSourceRevision(FreeformHelper.SimulationWorkspaceSourceRevision);
                await Simulation.PrewarmWorkspaceAsync();
                await CoordinatePlanner.PrewarmWorkspaceAsync();
                Volatile.Write(
                    ref _processedWorkspaceSourceChangeVersion,
                    Volatile.Read(ref _pendingWorkspaceSourceChangeVersion));
            }

            mayRestart = true;
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            Volatile.Write(
                ref _processedWorkspaceSourceChangeVersion,
                Volatile.Read(ref _pendingWorkspaceSourceChangeVersion));
            _logger.Error(ex, "Derived workspace prewarm failed after workspace source change.");
            mayRestart = true;
        }
        finally
        {
            Volatile.Write(ref _workspaceSourceChangeDrainRunning, 0);
            if (mayRestart &&
                Volatile.Read(ref _processedWorkspaceSourceChangeVersion) <
                Volatile.Read(ref _pendingWorkspaceSourceChangeVersion))
            {
                TryRunWorkspaceSourceChangeDrain();
            }
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _console?.Dispose();
        DetachSimulationSafetyOverviewSync();
        FreeformHelper.WorkspaceDerivedSourceChanged -= OnFreeformHelperWorkspaceSourceChanged;
        if (CoordinatePlanner.CurrentWorkspace is not null)
        {
            CoordinatePlanner.CurrentWorkspace.WorkspacePreferencesChanged -= OnCoordinateWorkspacePreferencesChanged;
        }
        _simulationWorkspaceBuildGate.Dispose();
        _coordinatePlannerWorkspaceBuildGate.Dispose();
    }

    private void OnCoordinateWorkspacePreferencesChanged(CoordinatePlannerWorkspaceViewModel.CoordinatePlannerWorkspacePreferences preferences)
    {
        FreeformHelper.ApplyCoordinatePlannerPreferences(
            preferences.PixelWidth,
            preferences.PixelHeight,
            preferences.PreferredAaOutlineLayerName);
    }
}
