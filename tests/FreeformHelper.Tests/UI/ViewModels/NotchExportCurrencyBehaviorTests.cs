// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchExportCurrencyBehaviorTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExportNotchCommand_TargetCapChangesWhileDialogWaits_DoesNotWriteOldTable(bool saveDialog)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await CreateReadyAsync(files, dxf);
        using var dialog = new SavePathGate();
        NotchTable? reviewedTable = null;
        async Task<NotchTable?> ReviewAsync(NotchExportSelectionViewModel selection)
        {
            reviewedTable = selection.BuildSelectedTable();
            if (!saveDialog) await dialog.PickAsync(string.Empty, string.Empty);
            return reviewedTable;
        }

        vm.OpenNotchExportSelectionAsync = ReviewAsync;
        vm.PickSaveNotchPathAsync = saveDialog
            ? dialog.PickAsync
            : (_, _) => Task.FromResult<string?>(files.CsvExportPath);

        var export = await dialog.StartAndWaitForEntryAsync(() => vm.ExportNotchCommand.ExecuteAsync(null));
        Assert.False(export.IsCompleted);
        AssertCoverage(Assert.IsType<NotchTable>(reviewedTable), 200, 100);
        var settings = vm.CreateSettingsWindowViewModel();
        settings.TargetCoverageCapPercent = 50;
        settings.SaveCommand.Execute(null);
        Assert.Equal(50m, vm.TargetCoverageCapPercent);
        dialog.Release(files.CsvExportPath);
        await export;

        Assert.False(new FileInfo(files.CsvExportPath).Exists, "The stale table must not be written.");
        Assert.Equal("Notch table changed. Export again.", vm.StatusText);
        Assert.Equal(vm.StatusText, vm.NotchExportSummary);
        Assert.Equal(vm.StatusText, vm.NotchExportProgressText);
        Assert.False(vm.IsNotchExporting);

        vm.OpenNotchExportSelectionAsync = selection =>
        {
            var currentTable = selection.BuildSelectedTable();
            AssertCoverage(currentTable, 100, 50);
            return Task.FromResult<NotchTable?>(currentTable);
        };
        vm.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(files.CsvExportPath);
        await vm.ExportNotchCommand.ExecuteAsync(null);
        Assert.NotEmpty(await TestFiles.ReadContentAsync(files.CsvExportPath, TestContext.Current.CancellationToken));
        Assert.StartsWith("CSV review exported: rows=", vm.NotchExportSummary, StringComparison.Ordinal);
    }

    [AvaloniaTheory]
    [InlineData("untouched")]
    [InlineData("file-type")]
    [InlineData("version")]
    [InlineData("pinned-version")]
    public async Task ExportNotchCommand_ConfirmedOutputChoice_WritesFile(string choice)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await CreateReadyAsync(files, dxf);
        vm.EnableV21 = true;
        var cOutput = choice is "file-type" or "pinned-version";
        var cType = Assert.Single(vm.NotchExportFileTypeOptions,
            option => option.Value == FreeformHelperViewModel.NotchExportFileType.Cv22);
        if (choice == "pinned-version") vm.SelectedNotchExportFileTypeOption = cType;
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(files.ExportPath + ".json");
        vm.ConfirmEmbedDxfAsync = () => Task.FromResult(false);
        Assert.True(await vm.SaveProjectAsync());
        var path = cOutput ? files.ExportPath : files.CsvExportPath;
        vm.OpenNotchExportSelectionAsync = selection =>
        {
            if (choice == "file-type") selection.SelectedExportTypeOption = cType;
            if (choice == "version")
                selection.SelectedVersionOption = Assert.Single(selection.VersionOptions,
                    option => option.Value == NotchAlgorithmVersion.V21);
            return Task.FromResult<NotchTable?>(selection.BuildSelectedTable());
        };
        vm.PickSaveNotchPathAsync = (_, extension) =>
        {
            Assert.Equal(cOutput ? "c" : "csv", extension);
            return Task.FromResult<string?>(path);
        };
        using var changes = new LifecycleNotifications(vm, () => vm.IsNotchExporting, () => vm.NotchExportProgress,
            "IsNotchExporting", "NotchExportProgress", "NotchExportProgressText");

        await vm.ExportNotchCommand.ExecuteAsync(null);

        var payload = await TestFiles.ReadContentAsync(path, TestContext.Current.CancellationToken);
        if (cOutput) Assert.Contains("#include \"notch.h\"", payload, StringComparison.Ordinal);
        else Assert.StartsWith("row_number,version,", payload, StringComparison.Ordinal);
        Assert.Equal(!cOutput, vm.EnableV21);
        Assert.Equal(choice != "version", vm.EnableV22);
        Assert.Equal(choice != "untouched", vm.HasUnsavedChanges);
        changes.AssertBusyScope();
        Assert.Equal(1.0, vm.NotchExportProgress);
        Assert.StartsWith(cOutput ? "C v2.2 exported: rows=" : "CSV review exported: rows=",
            vm.NotchExportSummary, StringComparison.Ordinal);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportNotchCommand_SimulationBuildWhileReviewWaits_StillWritesFile(bool silent)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await CreateReadyAsync(files, dxf);
        using var dialog = new SavePathGate();
        async Task<NotchTable?> ReviewAsync(NotchExportSelectionViewModel selection)
        {
            await dialog.PickAsync(string.Empty, string.Empty);
            return selection.BuildSelectedTable();
        }

        vm.OpenNotchExportSelectionAsync = ReviewAsync;
        vm.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(files.CsvExportPath);
        var export = await dialog.StartAndWaitForEntryAsync(() => vm.ExportNotchCommand.ExecuteAsync(null));
        try
        {
            var session = await vm.CreateSimulationWorkspaceSessionAsync(silent);
            Assert.NotNull(session);
            var simulation = new SimulationWorkspaceViewModel(SimulationWorkspaceTestData.CreateUseCase(), session);
            simulation.GlobalValue = 400;
            Assert.True(simulation.GetSimulationSafetyAuditSnapshot().HasCells);
            Assert.False(export.IsCompleted);
            dialog.Release();
            await export;
            Assert.NotEmpty(await TestFiles.ReadContentAsync(files.CsvExportPath, TestContext.Current.CancellationToken));
            Assert.StartsWith("CSV review exported: rows=", vm.NotchExportSummary, StringComparison.Ordinal);
        }
        finally
        {
            dialog.Release();
            await export;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExportNotchCommand_PlaybackExceedsEmsCapDuringDialog_DoesNotWriteFile(bool saveDialog)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await CreateReadyAsync(files, dxf);
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = false };
        var simulation = await ImportPlaybackAsync(shell);

        async Task<NotchTable?> ReviewAsync(NotchExportSelectionViewModel selection)
        {
            Assert.True(selection.HasSimulationSafetyAudit);
            Assert.False(selection.IsExportBlockedBySimulationSafety);
            if (!saveDialog) await PlayToEndAsync(simulation);
            return selection.BuildSelectedTable();
        }

        async Task<string?> PickAsync(string _, string __)
        {
            if (saveDialog) await PlayToEndAsync(simulation);
            return files.CsvExportPath;
        }

        vm.OpenNotchExportSelectionAsync = ReviewAsync;
        vm.PickSaveNotchPathAsync = PickAsync;
        await vm.ExportNotchCommand.ExecuteAsync(null);

        Assert.True(simulation.HasSimulationSafetyViolations);
        Assert.False(File.Exists(files.CsvExportPath), "The current frame exceeds the EMS cap.");
        var stage = saveDialog ? 5 : 3;
        Assert.Contains($"blocked at stage {stage}: Export blocked by EMS safety", vm.NotchExportSummary, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task OpenExportWindow_PlaybackExceedsEmsCap_ShowsRiskBeforeConfirmation()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await CreateReadyAsync(files, dxf);
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = false };
        await using var fixture = new NotchExportSelectionInteractionFixture(vm);
        fixture.Owner.DataContext = shell;
        await HeadlessUiPump.FlushQueueAsync();
        var simulation = await ImportPlaybackAsync(shell);

        var export = vm.ExportNotchCommand.ExecuteAsync(null);
        await HeadlessUiPump.WaitUntilAsync(() => fixture.Owner.OwnedWindows.Count > 0, "Export window did not open.");
        var window = fixture.Window;
        try
        {
            var selection = fixture.Selection;
            Assert.StartsWith("EMS OK", selection.SimulationSafetyExportBadgeText, StringComparison.Ordinal);
            await PlayToEndAsync(simulation);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(simulation.HasSimulationSafetyViolations);
            Assert.StartsWith("EMS risk", selection.SimulationSafetyExportBadgeText, StringComparison.Ordinal);
            Assert.False(selection.IsSimulationSafetyClean);
            Assert.Equal("Export blocked (EMS risk)", NotchExportSelectionInteractionFixture.FindExportButton(window).Content);
        }
        finally
        {
            window.Close();
            await export;
        }
    }

    [AvaloniaFact]
    public async Task ExportNotchCommand_SwitchToSimulationWithHiddenPanel_CancelsExportAndStopsAuditUpdates()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await CreateReadyAsync(files, dxf);
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = false };
        var window = new MainWindow();
        window.SetShellViewModel(shell);
        NotchExportSelectionWindow? review = null;
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var export = vm.ExportNotchCommand.ExecuteAsync(null);
            await HeadlessUiPump.WaitUntilAsync(() => window.OwnedWindows.Count > 0, "Export window did not open.");
            review = Assert.Single(window.OwnedWindows.OfType<NotchExportSelectionWindow>());
            var selection = Assert.IsType<NotchExportSelectionViewModel>(review.DataContext);
            var closed = false;
            review.Closed += (_, _) => closed = true;
            selection.HidePanelForInspectCommand.Execute(null);
            Assert.False(review.IsVisible);
            Assert.False(export.IsCompleted);

            await shell.ShowSimulationCommand.ExecuteAsync(null);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(closed);
            await export.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.False(vm.IsNotchExporting);
            Assert.Equal("CSV review export canceled at stage 3 (row selection).", vm.NotchExportSummary);

            var simulation = Assert.IsType<SimulationWorkspaceViewModel>(shell.Simulation.CurrentWorkspace);
            await ImportFramesAsync(simulation);
            await PlayToEndAsync(simulation);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(simulation.HasSimulationSafetyViolations);
            Assert.False(selection.IsExportBlockedBySimulationSafety);
        }
        finally
        {
            review?.Close();
            vm.HasUnsavedChanges = false;
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task QueryExportNotch_UnsafeFrameOnSimulationPage_DoesNotWriteFile()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await CreateReadyAsync(files, dxf);
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = false };
        var window = new MainWindow();
        window.SetShellViewModel(shell);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            await shell.ShowSimulationCommand.ExecuteAsync(null);
            await HeadlessUiPump.FlushQueueAsync();
            var simulation = Assert.IsType<SimulationWorkspaceViewModel>(shell.Simulation.CurrentWorkspace);
            await ImportFramesAsync(simulation);
            await PlayToEndAsync(simulation);
            Assert.True(shell.IsSimulationActive);
            Assert.True(simulation.HasSimulationSafetyViolations);

            var response = await new RuntimeQueryUseCase(shell).ExecuteAsync(new(
                RuntimeQueryProtocol.Version, "export-notch",
                new Dictionary<string, string> { ["format"] = "c-v22", ["path"] = files.ExportPath }));

            Assert.False(File.Exists(files.ExportPath), "The active Simulation frame exceeds the EMS cap.");
            Assert.False(response.Ok);
            Assert.Equal("STEP_EXECUTION_FAILED", response.Error?.Code);
            Assert.Contains("Export blocked by EMS safety", response.Error?.Message, StringComparison.Ordinal);
        }
        finally
        {
            vm.HasUnsavedChanges = false;
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ExportNotchCommand_PreviewFilterAndHideRestore_StillWritesFile()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        var vm = await CreateReadyAsync(files, dxf);
        await using var fixture = new NotchExportSelectionInteractionFixture(vm);
        await HeadlessUiPump.FlushQueueAsync();
        var open = vm.OpenNotchExportSelectionAsync;
        Assert.NotNull(open);
        using var dialog = new SavePathGate();
        async Task<NotchTable?> ReviewAfterDialogAsync(NotchExportSelectionViewModel selection)
        {
            var pending = open(selection);
            await dialog.PickAsync(string.Empty, string.Empty);
            return await pending;
        }

        vm.OpenNotchExportSelectionAsync = ReviewAfterDialogAsync;
        vm.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(files.CsvExportPath);
        var export = await dialog.StartAndWaitForEntryAsync(() => vm.ExportNotchCommand.ExecuteAsync(null));
        var window = fixture.Window;
        try
        {
            var selection = fixture.Selection;
            var row = Assert.Single(selection.Rows);
            selection.SelectPreviewRowCommand.Execute(row);
            Assert.Contains(row.Row.CadPadId!.Value, vm.SelectedCadPadIds);
            selection.ShowSelectedRowDetailSection = true;
            selection.SearchKeyword = "diff=999999";
            Assert.Empty(selection.Rows);
            selection.ClearSearchKeywordCommand.Execute(null);
            selection.AreAllVisibleRowsSelected = false;
            selection.AreAllVisibleRowsSelected = true;
            selection.HidePanelForInspectCommand.Execute(null);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(window.IsVisible);
            var restore = NotchExportSelectionInteractionFixture.FindButton(fixture.Owner, "Restore Export Notch Rows");
            await NotchExportSelectionInteractionFixture.ClickAsync(restore);
            Assert.True(window.IsVisible);
            Assert.False(export.IsCompleted);
            dialog.Release();
            await NotchExportSelectionInteractionFixture.ClickAsync(
                NotchExportSelectionInteractionFixture.FindExportButton(window));
            await export;
            Assert.NotEmpty(await TestFiles.ReadContentAsync(files.CsvExportPath, TestContext.Current.CancellationToken));
            Assert.StartsWith("CSV review exported: rows=", vm.NotchExportSummary, StringComparison.Ordinal);
        }
        finally
        {
            dialog.Release();
            window.Close();
            await export;
        }
    }

    private static async Task<SimulationWorkspaceViewModel> ImportPlaybackAsync(ShellViewModel shell)
    {
        var session = await shell.FreeformHelper.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(session);
        var simulation = SimulationWorkspaceTestData.CreateViewModel(session);
        shell.Simulation.CurrentWorkspace = simulation;
        await ImportFramesAsync(simulation);
        return simulation;
    }

    private static async Task ImportFramesAsync(SimulationWorkspaceViewModel simulation)
    {
        var csv = TestFiles.WriteTempCsv(
            """
            Xch:"2",Ych:"1"
            timestamp(0:0:0),DiffData:
            100,50
            timestamp(0:0:1),DiffData:
            600,600
            """);
        simulation.PickOpenDiffCsvPathsAsync = () => Task.FromResult<IReadOnlyList<string>>([csv]);
        await simulation.ImportCsvAsync();
        simulation.IsPlaybackLoopEnabled = false;
    }

    private static async Task PlayToEndAsync(SimulationWorkspaceViewModel simulation)
    {
        simulation.TogglePlaybackCommand.Execute(null);
        await HeadlessUiPump.WaitUntilAsync(() => !simulation.IsPlaybackRunning, "Playback did not finish.");
    }

    private static async Task<FreeformHelperViewModel> CreateReadyAsync(
        OperationProgressLifecycleTestScope files, DxfEditingBehaviorTestScope dxf)
    {
        var vm = await files.CreateLoadedAsync();
        vm.RecalcBoundsOnLayerFilter = false;
        vm.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        await FreeformHelperViewModelTests.WaitForGridRebuildAsync(vm);
        await dxf.OpenAsync(vm, ("signal", 0, 0, 15, 10));
        vm.EnableV21 = false;
        vm.EnableV22 = true;
        vm.EnableToRegular = true;
        vm.EnableToFull = true;
        vm.EnableTargetCoverageGuard = true;
        vm.TargetCoverageCapPercent = 120;
        vm.SelectedNotchCompensationModelOption = Assert.Single(vm.NotchCompensationModelOptions,
            option => option.Value == NotchCompensationModel.CurrentGain);
        vm.SelectedNotchExportFileTypeOption = Assert.Single(vm.NotchExportFileTypeOptions,
            option => option.Value == FreeformHelperViewModel.NotchExportFileType.Csv);
        await vm.MatchCommand.ExecuteAsync(null);
        NotchDataEditExportTestScope.Tag(vm, Assert.Single(vm.CadPads).Id, FreeformHelper.Domain.Pads.FreeformType.XWay);
        Assert.Equal(2, vm.RegularPads.Count);
        return vm;
    }

    private static void AssertCoverage(NotchTable table, int combined, int target)
    {
        var node = Assert.IsType<NotchV22Node>(Assert.Single(table.Rows).V22Node);
        Assert.Equal(combined, node.CombinePercent);
        Assert.Equal(target, node.TargetRatioPercent1);
    }
}
