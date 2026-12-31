// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class WorkspaceContractsCharacterizationTests
{
    [AvaloniaFact]
    public async Task PrimaryActionsPreserveIdentityAcrossNavigationAndSuccessfulLoadAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var empty = new FreeformHelperViewModel();
        Assert.Same(empty.OpenDxfCommand, empty.WorkspacePrimaryActionCommand);
        Assert.True(empty.WorkspacePrimaryActionCommand.CanExecute(null));
        var vm = await project.LoadAsync();
        ICommand[] commands = [vm.OpenDxfCommand, vm.MatchCommand, vm.AutoDetectFreeformsCommand, vm.ExportNotchCommand];
        AssertNavigation(vm, commands);
        var release = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PickLoadProjectPathAsync = () => release.Task.WaitAsync(TestContext.Current.CancellationToken);
        var load = vm.LoadProjectCommand.ExecuteAsync(null);
        try
        {
            Assert.Equal(ProjectSessionMode.LoadingProject, vm.SessionMode);
            Assert.All(commands, command => Assert.False(command.CanExecute(null)));
            AssertNavigation(vm, commands);
        }
        finally
        {
            release.TrySetResult(project.PathFor("project.json"));
            await load.WaitAsync(TestContext.Current.CancellationToken);
        }

        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(ProjectSessionMode.Ready, vm.SessionMode);
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));
        AssertNavigation(vm, commands);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task RunEntriesPreserveResultsAndDownstreamInvalidationOrderAsync(int step)
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var ui = await PrepareResultsAsync(project);
        var ipc = await PrepareResultsAsync(project);
        using var uiChanges = new ResultObservation(ui);
        using var ipcChanges = new ResultObservation(ipc);
        using var uiShell = new ShellViewModel(ui) { IsDevPageAvailable = true };
        using var shell = new ShellViewModel(ipc) { IsDevPageAvailable = true };
        var uiWork = new RecordingBackgroundWorkRunner();
        var work = new RecordingBackgroundWorkRunner();
        uiShell.BackgroundWork.Runner = uiWork;
        shell.BackgroundWork.Runner = work;

        await RunUiEntryAsync(ui, step);
        var response = await QueryAsync(shell, "run-step", step);

        Assert.True(response.Ok, response.Error?.Message);
        if (step < 3)
        {
            await uiWork.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName);
            await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName);
        }
        AssertEquivalent(ui, ipc);
        Assert.Equal(uiChanges.Entries, ipcChanges.Entries);
        string[] cleared = step switch
        {
            1 => ["Step2", "Step3", "Step4", "Step5"],
            2 => ["Step3", "Step4", "Step5"],
            3 => ["Step4", "Step5"],
            _ => ["Step5"],
        };
        Assert.Equal(cleared, uiChanges.Entries.Distinct());
        Assert.True(ui.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.Equal(step > 1, ui.GetWorkflowStateSnapshot().HasStep2Result);
    }

    // Step 3 command/IPC clearing and its upstream preservation already have dedicated coverage.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ClearEntriesPreserveUpstreamAndClearInNumericOrderAsync(int step)
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var ui = await PrepareResultsAsync(project);
        var ipc = await PrepareResultsAsync(project);
        var links = ui.MatchLinksForCanvas.ToArray();
        var tags = ui.RegularPads.Select(static pad => pad.Freeform).ToArray();
        var cadSelection = ui.SelectedCadPadIds.ToArray();
        var regularSelection = ui.SelectedRegularPadIndices.ToArray();
        Assert.NotEmpty(cadSelection);
        using var uiChanges = new ResultObservation(ui);
        using var ipcChanges = new ResultObservation(ipc);
        using var shell = new ShellViewModel(ipc) { IsDevPageAvailable = true };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;

        ClearCommand(ui, step).Execute(null);
        var response = await QueryAsync(shell, "clear-step", step);

        Assert.True(response.Ok, response.Error?.Message);
        if (step < 3) await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName);
        AssertEquivalent(ui, ipc);
        Assert.Equal(uiChanges.Entries, ipcChanges.Entries);
        string[] cleared = step switch
        {
            1 => ["Step3", "Step1", "Step2", "Step4", "Step5"],
            2 => ["Step2", "Step3", "Step4", "Step5"],
            4 => ["Step4", "Step5"],
            _ => ["Step5"],
        };
        Assert.Equal(cleared, uiChanges.Entries.Distinct());
        Assert.Equal($"Step {step} result cleared.", ui.StatusText);
        Assert.Equal(cadSelection, ui.SelectedCadPadIds);
        Assert.Equal(regularSelection, ui.SelectedRegularPadIndices);
        if (step > 1) Assert.Equal(links, ui.MatchLinksForCanvas);
        if (step > 2) Assert.Equal(tags, ui.RegularPads.Select(static pad => pad.Freeform));
        Assert.Equal(step > 1, ui.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.Equal(step > 2, ui.GetWorkflowStateSnapshot().HasStep2Result);
        Assert.Equal(step > 3, ui.GetWorkflowStateSnapshot().HasStep3Result);
        Assert.Equal(step == 5, ui.GetWorkflowStateSnapshot().HasStep4Result);
        Assert.Equal("Notch export: not run.", ui.NotchExportSummary);
    }

    [AvaloniaFact]
    public async Task ClearStep1PublishesEmptyPreviewBeforeRemovingMatchesAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await PrepareResultsAsync(project);
        Assert.NotEmpty(vm.NotchCanvasPreviewItems);
        Assert.NotEmpty(vm.MatchLinksForCanvas);
        Assert.Contains(vm.RegularPads, static pad => pad.MatchedCadPadId.HasValue);
        var notifications = new List<string>();
        void Observe(object? sender, PropertyChangedEventArgs args)
        {
            switch (args.PropertyName)
            {
                case nameof(vm.NotchCanvasPreviewItems):
                    Assert.Empty(vm.NotchCanvasPreviewItems);
                    Assert.NotEmpty(vm.MatchLinksForCanvas);
                    notifications.Add("preview");
                    break;
                case nameof(vm.MatchLinksForCanvas):
                    Assert.Empty(vm.NotchCanvasPreviewItems);
                    Assert.Empty(vm.MatchLinksForCanvas);
                    notifications.Add("matches");
                    break;
            }
        }
        vm.PropertyChanged += Observe;
        try
        {
            FreeformHelperViewModelPrivateAccess.Matching(vm).ClearStep1Result();
            Assert.Equal(["preview", "matches"], notifications);
            Assert.All(vm.RegularPads, static pad => Assert.Null(pad.MatchedCadPadId));
        }
        finally
        {
            vm.PropertyChanged -= Observe;
        }
    }

    [AvaloniaFact]
    public async Task ClearStep2PublishesClearedTagsCacheAndOverridesBeforeStatsSourceAndCanvasAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await PrepareResultsAsync(project);
        var regular = Assert.Single(vm.RegularPads, static pad => pad.Freeform == FreeformType.XWay);
        var before = Assert.IsType<RegularPadInspectorSnapshot>(vm.BuildRegularPadInspectorSnapshot(regular.RegularPadId)?.Regular);
        Assert.NotEqual("None", before.FreeformSource);
        Assert.NotEmpty(vm.ProjectSession.Document.FreeformOverrides);
        Assert.True(vm.HasFreeformAutoDetectRows);
        var sourceRevision = vm.SimulationWorkspaceSourceRevision;
        var notifications = new List<string>();
        void ObserveChanging(object? sender, PropertyChangingEventArgs args)
        {
            if (args.PropertyName != nameof(vm.FreeformAutoDetectResult)) return;
            // These mutations have no notifications; the first publication must already expose all three.
            Assert.All(vm.RegularPads, static pad => Assert.Equal(FreeformType.None, pad.Freeform));
            var current = Assert.IsType<RegularPadInspectorSnapshot>(vm.BuildRegularPadInspectorSnapshot(regular.RegularPadId)?.Regular);
            Assert.NotSame(before.RuleTrace, current.RuleTrace);
            Assert.Equal("None", current.FreeformSource);
            Assert.Empty(vm.ProjectSession.Document.FreeformOverrides);
            Assert.True(vm.HasFreeformAutoDetectRows);
            Assert.Equal(sourceRevision, vm.SimulationWorkspaceSourceRevision);
            notifications.Add("statistics-changing");
        }
        void ObserveChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName != nameof(vm.FreeformAutoDetectResult)) return;
            Assert.False(vm.HasFreeformAutoDetectRows);
            Assert.Equal(sourceRevision, vm.SimulationWorkspaceSourceRevision);
            notifications.Add("statistics");
        }
        void ObserveSource(object? sender, EventArgs args)
        {
            Assert.False(vm.HasFreeformAutoDetectRows);
            Assert.Equal(sourceRevision + 1, vm.SimulationWorkspaceSourceRevision);
            notifications.Add("source");
        }
        vm.PropertyChanging += ObserveChanging;
        vm.PropertyChanged += ObserveChanged;
        vm.SimulationWorkspaceSourceChanged += ObserveSource;
        vm.CanvasHost = new SelectionLayerCanvasProbe { Invalidated = () => notifications.Add("canvas") };
        try
        {
            FreeformHelperViewModelPrivateAccess.Matching(vm).ClearStep2Result();
            Assert.Equal(["statistics-changing", "statistics", "source", "canvas"], notifications);
            Assert.NotEmpty(vm.MatchLinksForCanvas);
            Assert.Equal(FreeformAutoDetectResult.NotRunSummary, vm.FreeformAutoDetectResult.Summary);
        }
        finally
        {
            vm.PropertyChanging -= ObserveChanging;
            vm.PropertyChanged -= ObserveChanged;
            vm.SimulationWorkspaceSourceChanged -= ObserveSource;
            vm.CanvasHost = null;
        }
    }

    [AvaloniaFact]
    public async Task LayerRefilterClearsFreeformOverridesWithoutMarkingProjectUnsavedAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await PrepareResultsAsync(project);
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(project.PathFor("saved.json"));
        Assert.True(await vm.SaveProjectAsync());
        Assert.NotEmpty(vm.ProjectSession.Document.FreeformOverrides);

        vm.DxfWorkspace.FilterCadPads(rebuildBounds: false);

        Assert.Empty(vm.ProjectSession.Document.FreeformOverrides);
        Assert.False(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task MatchingTaggingPreviewAndClearPreserveSelectionDirtyAndFitEffectsAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await PrepareResultsAsync(project);
        var host = new SelectionLayerCanvasProbe();
        vm.CanvasHost = host;
        var cadIds = vm.SelectedCadPadIds.ToArray();
        var regular = Assert.Single(vm.RegularPads, pad => pad.MatchedCadPadId == cadIds[0]);
        vm.ApplyCanvasSelection(cadIds, [regular.Index]);
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(project.PathFor("saved.json"));
        await vm.SaveProjectCommand.ExecuteAsync(null);
        Assert.False(vm.HasUnsavedChanges);

        await vm.MatchCommand.ExecuteAsync(null);
        Assert.True(vm.HasUnsavedChanges);
        Assert.Equal(cadIds[0], Assert.Single(vm.NotchCanvasPreviewItems).CadPadId);
        AssertSelectionAndFit();
        await vm.SaveProjectCommand.ExecuteAsync(null);
        Assert.False(vm.HasUnsavedChanges);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        Assert.True(vm.HasUnsavedChanges);
        AssertSelectionAndFit();

        await vm.SaveProjectCommand.ExecuteAsync(null);
        Assert.False(vm.HasUnsavedChanges);
        vm.SetFreeformXCommand.Execute(null);
        Assert.Equal(FreeformType.XWay, regular.Freeform);
        Assert.True(vm.HasUnsavedChanges);
        Assert.Equal(cadIds[0], Assert.Single(vm.NotchCanvasPreviewItems).CadPadId);
        AssertSelectionAndFit();
        await vm.SaveProjectCommand.ExecuteAsync(null);
        var staleItems = vm.NotchCanvasPreviewItems;
        await vm.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview);
        Assert.False(vm.HasUnsavedChanges);
        Assert.NotSame(staleItems, vm.NotchCanvasPreviewItems);
        Assert.NotEmpty(vm.NotchCanvasPreviewItems);
        AssertSelectionAndFit();
        vm.ClearStep1ResultCommand.Execute(null);
        Assert.Empty(vm.NotchCanvasPreviewItems);
        Assert.True(vm.HasUnsavedChanges);
        AssertSelectionAndFit();
        vm.CanvasHost = null;

        void AssertSelectionAndFit()
        {
            Assert.Equal(cadIds, vm.SelectedCadPadIds);
            Assert.Equal(new[] { regular.Index }, vm.SelectedRegularPadIndices);
            Assert.Equal(0, host.FitToContentCount);
            Assert.Equal(0, host.ResetViewCount);
        }
    }

    private static void AssertNavigation(FreeformHelperViewModel vm, ICommand[] commands)
    {
        vm.IsStep1Expanded = true;
        Assert.Same(commands[1], vm.WorkspacePrimaryActionCommand);
        vm.IsStep2Expanded = true;
        Assert.Same(commands[2], vm.WorkspacePrimaryActionCommand);
        vm.IsStep3Expanded = true;
        Assert.Same(commands[3], vm.WorkspacePrimaryActionCommand);
        vm.IsStep5Expanded = true;
        Assert.Same(commands[3], vm.WorkspacePrimaryActionCommand);
        Assert.Same(commands[0], vm.OpenDxfCommand);
    }

    private static async Task<FreeformHelperViewModel> PrepareResultsAsync(SyntheticWorkflowProjectScope project)
    {
        var vm = await project.LoadAsync();
        await vm.MatchCommand.ExecuteAsync(null);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        var cad = Assert.Single(vm.CadPads, static pad => pad.Layer == "signal-a");
        var regular = Assert.Single(vm.RegularPads, pad => pad.MatchedCadPadId == cad.Id);
        vm.ApplyCanvasSelection([], [regular.Index]);
        vm.SetFreeformXCommand.Execute(null);
        vm.EnableToFull = true;
        vm.ShowNotchCanvasPreview = true;
        vm.ApplyCanvasSelection([cad.Id], []);
        Assert.True((await vm.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview)).IsReady);
        Assert.True((await vm.RunWorkflowStepAsync(WorkflowStepId.Step4IndexDiagnostics)).IsReady);
        vm.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(project.PathFor("notch.csv"));
        await vm.ExportNotchCommand.ExecuteAsync(null);
        Assert.NotEqual("Notch export: not run.", vm.NotchExportSummary);
        return vm;
    }

    private static async Task RunUiEntryAsync(FreeformHelperViewModel vm, int step)
    {
        switch (step)
        {
            case 1: await vm.MatchCommand.ExecuteAsync(null); break;
            case 2: await vm.AutoDetectFreeformsCommand.ExecuteAsync(null); break;
            // Preview has no UI command; selection/settings and IPC use the existing preview operation.
            case 3: await vm.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview); break;
            case 4: await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null); break;
        }
    }

    private static ICommand ClearCommand(FreeformHelperViewModel vm, int step) => step switch
    {
        1 => vm.ClearStep1ResultCommand,
        2 => vm.ClearStep2ResultCommand,
        4 => vm.ClearStep4ResultCommand,
        _ => vm.ClearStep5ResultCommand,
    };

    private static Task<RuntimeQueryResponseEnvelope> QueryAsync(ShellViewModel shell, string command, int step) =>
        new RuntimeQueryUseCase(shell).ExecuteAsync(new RuntimeQueryRequest(
            RuntimeQueryProtocol.Version, command,
            new Dictionary<string, string> { ["step"] = step.ToString(CultureInfo.InvariantCulture) }));

    private static void AssertEquivalent(FreeformHelperViewModel expected, FreeformHelperViewModel actual)
    {
        var expectedState = expected.GetWorkflowStateSnapshot();
        var actualState = actual.GetWorkflowStateSnapshot();
        Assert.Equal(expectedState with
        {
            Step1 = actualState.Step1,
            Step2 = actualState.Step2,
            Step3 = actualState.Step3,
            Step4 = actualState.Step4,
            Step5 = actualState.Step5,
        }, actualState);
        // Revision counters belong to each project session; compare every projected result field.
        var expectedResults = new[] { expectedState.Step1, expectedState.Step2, expectedState.Step3, expectedState.Step4, expectedState.Step5 };
        var actualResults = new[] { actualState.Step1, actualState.Step2, actualState.Step3, actualState.Step4, actualState.Step5 };
        foreach (var (expectedResult, actualResult) in expectedResults.Zip(actualResults))
        {
            Assert.Equal(expectedResult with
            {
                InputRevision = actualResult.InputRevision,
                ExecutionRevision = actualResult.ExecutionRevision,
            }, actualResult);
        }
        Assert.Equal(expected.StatusText, actual.StatusText);
        Assert.Equal(expected.MatchLinksForCanvas, actual.MatchLinksForCanvas);
        Assert.Equal(expected.RegularPads.Select(static pad => (pad.RegularPadId, pad.MatchedCadPadId, pad.Freeform)),
            actual.RegularPads.Select(static pad => (pad.RegularPadId, pad.MatchedCadPadId, pad.Freeform)));
        Assert.Equal(expected.NotchCanvasPreviewItems.Select(static item => (item.CadPadId, item.ToRegularRatio, item.ToFullRatio)),
            actual.NotchCanvasPreviewItems.Select(static item => (item.CadPadId, item.ToRegularRatio, item.ToFullRatio)));
        Assert.Equal(expected.DxfRegularMappingSummary, actual.DxfRegularMappingSummary);
        Assert.Equal(expected.NotchExportSummary, actual.NotchExportSummary);
        Assert.Equal(expected.FreeformAutoDetectSummary, actual.FreeformAutoDetectSummary);
        Assert.Equal(expected.FreeformAutoDetectRows.Select(static row => (row.Type, row.Count, row.Total)),
            actual.FreeformAutoDetectRows.Select(static row => (row.Type, row.Count, row.Total)));
        Assert.Equal(expected.ProjectSession.Document.FreeformOverrides.OrderBy(static entry => entry.Key),
            actual.ProjectSession.Document.FreeformOverrides.OrderBy(static entry => entry.Key));
        Assert.Equal(expected.SelectedCadPadIds, actual.SelectedCadPadIds);
        Assert.Equal(expected.SelectedRegularPadIndices, actual.SelectedRegularPadIndices);
        Assert.Equal(expected.HasUnsavedChanges, actual.HasUnsavedChanges);
    }

    private sealed class ResultObservation : IDisposable
    {
        private readonly FreeformHelperViewModel _vm;
        public List<string> Entries { get; } = [];

        public ResultObservation(FreeformHelperViewModel vm)
        {
            _vm = vm;
            vm.PropertyChanged += OnChanged;
        }

        public void Dispose() => _vm.PropertyChanged -= OnChanged;

        private void OnChanged(object? sender, PropertyChangedEventArgs args)
        {
            var cleared = args.PropertyName switch
            {
                nameof(_vm.MatchLinksForCanvas) when _vm.MatchLinksForCanvas.Count == 0 => "Step1",
                nameof(_vm.FreeformAutoDetectSummary) when !_vm.HasFreeformAutoDetectRows => "Step2",
                nameof(_vm.NotchCanvasPreviewItems) when _vm.NotchCanvasPreviewItems.Count == 0 => "Step3",
                nameof(_vm.MappingDiagnosticsResult) when _vm.MappingDiagnosticsResult.Summary == MappingDiagnosticsResult.NotRunSummary => "Step4",
                nameof(_vm.NotchExportSummary) when _vm.NotchExportSummary == "Notch export: not run." => "Step5",
                _ => null,
            };
            if (cleared is not null) Entries.Add(cleared);
        }
    }
}
