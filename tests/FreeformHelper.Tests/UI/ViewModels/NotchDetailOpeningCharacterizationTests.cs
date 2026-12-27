// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Globalization;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.NotchGenerationCharacterizationTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchDetailOpeningCharacterizationTests
{
    private static readonly (string Key, string Value)[] _previewStepArguments = [("step", "3")];

    [AvaloniaFact]
    public async Task DetailUsesFirstSelectedCadAndExplainsBeforeDialogClosesAsync()
    {
        using var files = new WorkspaceCompatibilityTestScope();
        var (vm, _) = await CreateWorkspaceAsync(files);
        var selected = vm.CadPads.Select(pad => pad.Id).Reverse().ToArray();
        vm.ApplyCanvasSelection(selected, Array.Empty<int>());
        var close = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        NotchDetailViewModel? opened = null;
        Task explanation = Task.CompletedTask;
        vm.OpenNotchDetailAsync = detail =>
        {
            opened = detail;
            explanation = ObserveExplanationAsync(detail);
            return close.Task.WaitAsync(TestContext.Current.CancellationToken);
        };

        var command = vm.ShowNotchDetailCommand.ExecuteAsync(null);
        try
        {
            var detail = Assert.IsType<NotchDetailViewModel>(opened);
            // "First" is the first of the accepted selection set, not the first id the canvas passed in.
            Assert.Equal(vm.SelectedCadPadIds.First(), detail.CadPad.Id);
            Assert.Equal(selected.Order(), vm.SelectedCadPadIds.Order());
            await explanation;
            Assert.NotEqual("Working out rows...", detail.ExplanationMessage);
            Assert.NotEmpty(detail.Sources);
            Assert.False(command.IsCompleted);
        }
        finally
        {
            close.TrySetResult();
            await command;
        }
    }

    /// <summary>Checks the guard when the two ICs use the same local diff. An electrode of a later IC must not count
    /// as original coverage on the first IC. The second case is the control: a later IC keeps its own cap.</summary>
    [AvaloniaTheory]
    [InlineData(2, 0d, 15d, 30d, 0, 150, 50)]
    [InlineData(3, 30d, 45d, 50d, 1, 130, 30)]
    public async Task DetailAndGenerationAgreeOnCoverageForTheSameLocalDiffAcrossIcsAsync(
        int channels, double sourceMinX, double sourceMaxX, double electrodeMinX,
        int expectedIc, int expectedSource, int expectedShare)
    {
        using var files = new OperationProgressLifecycleTestScope();
        using var dxf = new DxfEditingBehaviorTestScope();
        FreeformHelperViewModel vm = await files.CreateWithoutDxfAsync();
        vm.RecalcBoundsOnLayerFilter = false;
        vm.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        vm.ActiveAreaWidth = channels * 20;
        vm.ActiveAreaHeight = 10;
        vm.GridPaddingPercent = 0;
        vm.CascadeNum = 2;
        vm.SelectedScanOrder = ScanOrder.LeftToRight_TopToBottom;
        foreach (CascadeIcSetting ic in vm.CascadeIcSettings)
        {
            ic.XChannels = channels;
            ic.YChannels = 1;
        }

        await vm.WaitForGridRebuildIdleAsync();
        // Cells are 10 wide. The source spills half a cell to the right; the electrode fills one cell of the second IC.
        await dxf.OpenAsync(vm, ("signal", sourceMinX, 0, sourceMaxX, 10), ("signal", electrodeMinX, 0, electrodeMinX + 10, 10));
        vm.EnableV22 = true;
        vm.EnableV21 = false;
        vm.SelectedNotchCompensationModelOption = Assert.Single(vm.NotchCompensationModelOptions,
            static option => option.Value == NotchCompensationModel.CurrentGain);
        vm.EnableToRegular = true;
        vm.EnableToFull = false;
        vm.EnableTargetCoverageGuard = true;
        vm.TargetCoverageCapPercent = 130;
        await vm.MatchCommand.ExecuteAsync(null);
        int source = NotchDataEditExportTestScope.FirstCadId(vm);
        int electrode = Assert.Single(vm.CadPads, pad => pad.Id != source).Id;
        vm.SetCadOutputFwDiffIndexOverride(source, 0);
        vm.SetCadOutputFwDiffIndexOverride(electrode, 1);
        Assert.True(vm.TryGetCadIcIndex(electrode, out int icIndex));
        Assert.Equal(1, icIndex);
        Assert.True(vm.TryGetCadOutputFwDiffIndex(electrode, out int diff));
        Assert.Equal(1, diff);
        NotchDataEditExportTestScope.Tag(vm, source, FreeformType.XWay);
        vm.ApplyCanvasSelection([source], []);
        NotchDetailViewModel? opened = null;
        vm.OpenNotchDetailAsync = detail =>
        {
            opened = detail;
            return Task.CompletedTask;
        };

        await vm.ShowNotchDetailCommand.ExecuteAsync(null);
        await GenerateAsync(vm);

        NotchTableRow row = Assert.Single(Assert.IsType<NotchTable>(vm.NotchCacheForTests.LastGeneratedTable).Rows);
        Assert.Equal(expectedIc, row.IcIndex);
        Assert.Equal(diff, row.Values[2]);
        Assert.Equal(expectedShare, row.Values[3]);
        Assert.Equal(expectedSource, row.Values[1]);
        Assert.NotNull(opened);
        Assert.Equal(row.Values, Assert.Single(Assert.Single(opened.Sources).Rows).Values.Select(static value => value.Value));
    }

    [AvaloniaFact]
    public async Task DetailSettingsSnapshotDoesNotPublishDirtyStateOrUndoAsync()
    {
        using var files = new WorkspaceCompatibilityTestScope();
        var (vm, prewarm) = await CreateWorkspaceAsync(files);
        vm.LinkNotchThresholds = false;
        vm.NotchThresholdPercent = 12m;
        vm.ApplyCanvasSelection([vm.CadPads[0].Id], Array.Empty<int>());
        // A running prewarm marks the project unsaved, so reset only after it has finished.
        await WaitForPrewarmAsync(prewarm);
        ResetEditState(vm);
        var dirtyChanges = new List<bool>();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(vm.HasUnsavedChanges)) dirtyChanges.Add(vm.HasUnsavedChanges);
        };
        var close = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.OpenNotchDetailAsync = _ => close.Task.WaitAsync(TestContext.Current.CancellationToken);

        var command = vm.ShowNotchDetailCommand.ExecuteAsync(null);
        close.SetResult();
        await command;

        Assert.Empty(dirtyChanges);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
        Assert.Equal(12m, vm.NotchThresholdPercent);
    }

    [AvaloniaFact]
    public async Task DetailPendingDialogFaultPropagatesAndKeepsAcceptedResultsAsync()
    {
        var failure = new InvalidOperationException("Detail failed after opening.");
        await AssertDialogFailureAsync(close => close.SetException(failure), error => Assert.Same(failure, error));
    }

    [AvaloniaFact]
    public async Task DetailPendingDialogCancellationPropagatesAndKeepsAcceptedResultsAsync()
    {
        var cancellationToken = new CancellationToken(canceled: true);
        await AssertDialogFailureAsync(close => close.SetCanceled(cancellationToken), error =>
        {
            var canceled = Assert.IsAssignableFrom<OperationCanceledException>(error);
            Assert.Equal(cancellationToken, canceled.CancellationToken);
        });
    }

    [AvaloniaFact]
    public async Task DetailOldDialogCompletionPreservesReplacementProjectAndOpeningSnapshotAsync()
    {
        using var files = new WorkspaceCompatibilityTestScope();
        var replacement = await files.SaveProjectAsync("replacement", replacement: false, preview: true);
        var (vm, prewarm) = await CreateWorkspaceAsync(files);
        var selected = vm.CadPads[1];
        vm.ApplyCanvasSelection([selected.Id], Array.Empty<int>());
        var close = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        NotchDetailViewModel? opened = null;
        vm.OpenNotchDetailAsync = detail => { opened = detail; return close.Task.WaitAsync(TestContext.Current.CancellationToken); };
        var command = vm.ShowNotchDetailCommand.ExecuteAsync(null);
        try
        {
            var detail = Assert.IsType<NotchDetailViewModel>(opened);
            Assert.False(command.IsCompleted);
            await WorkspaceCompatibilityTestScope.LoadAsync(vm, replacement);
            // The background prewarm publishes the replacement project's table and marks the project unsaved,
            // so wait until it has finished and then reset the edit state.
            await WaitForPrewarmAsync(prewarm);
            ResetEditState(vm);
            var status = vm.StatusText;
            var revision = vm.SimulationWorkspaceSourceRevision;
            var table = vm.NotchCacheForTests.LastGeneratedTable;
            // The load clears the old project's table, so a table here is the replacement project's.
            Assert.NotNull(table);
            var preview = vm.NotchCanvasPreviewItems;
            var drains = prewarm.StartedCount(ShellViewModel.WorkspaceSourceChangeDrainWorkName);
            close.SetResult();
            await command;

            Assert.Equal(selected.Id, detail.CadPad.Id);
            Assert.Equal(96, detail.CadPad.Area);
            Assert.Equal(48, Assert.Single(vm.CadPads).Area);
            Assert.NotEmpty(detail.Sources);
            Assert.Equal(status, vm.StatusText);
            Assert.Equal(revision, vm.SimulationWorkspaceSourceRevision);
            Assert.Empty(vm.SelectedCadPadIds);
            Assert.Same(preview, vm.NotchCanvasPreviewItems);
            Assert.Empty(vm.NotchCanvasPreviewItems);
            Assert.Same(table, vm.NotchCacheForTests.LastGeneratedTable);
            Assert.False(vm.HasUnsavedChanges);
            Assert.Equal(drains, prewarm.StartedCount(ShellViewModel.WorkspaceSourceChangeDrainWorkName));
        }
        finally
        {
            close.TrySetResult();
            await command;
        }
    }

    [AvaloniaFact]
    public async Task DetailPreviewAndRuntimeQueryKeepTheSameResolvedResultAsync()
    {
        using var files = new WorkspaceCompatibilityTestScope();
        var (vm, _) = await CreateWorkspaceAsync(files);
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = false };
        var query = new RuntimeQueryUseCase(shell);
        var cad = vm.CadPads[1];
        vm.ApplyCanvasSelection([cad.Id], Array.Empty<int>());
        await WorkspaceCompatibilityTestScope.QueryAsync(query, "run-step", _previewStepArguments);
        var preview = Assert.Single(vm.NotchCanvasPreviewItems);
        var resolved = vm.GetCadV22ResolvedResult(cad.Id);
        Assert.NotNull(resolved);
        var close = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        NotchDetailViewModel? opened = null;
        vm.OpenNotchDetailAsync = detail => { opened = detail; return close.Task.WaitAsync(TestContext.Current.CancellationToken); };
        var command = vm.ShowNotchDetailCommand.ExecuteAsync(null);
        try
        {
            var detail = Assert.IsType<NotchDetailViewModel>(opened);
            var notch = await WorkspaceCompatibilityTestScope.QueryAsync(query, "notch",
                ("cad-id", cad.Id.ToString(CultureInfo.InvariantCulture)));
            Assert.Equal(cad.Id, preview.CadPadId);
            Assert.Equal(cad.Id, detail.CadPad.Id);
            Assert.Equal(resolved.Compensation.CombinedRatio, detail.CombinedRatio);
            Assert.Equal(resolved.Compensation.ToFullPolygons, detail.ToFullPolygons);
            Assert.Equal(preview.ToFullRatio, notch.GetProperty("ratios").GetProperty("toFullRatio").GetDouble());
            Assert.Equal(detail.ToFullRatioText,
                notch.GetProperty("ratios").GetProperty("display").GetProperty("toFullRatioText").GetString());
            Assert.Same(resolved, vm.GetCadV22ResolvedResult(cad.Id));
        }
        finally
        {
            close.TrySetResult();
            await command;
        }
    }

    private static async Task AssertDialogFailureAsync(Action<TaskCompletionSource> complete, Action<Exception?> assertFailure)
    {
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await CreateReadyAsync(files);
        await GenerateAsync(vm);
        AnalyzeFirstGeneratedRegular(vm);
        vm.ApplyCanvasSelection([vm.CadPads[0].Id], Array.Empty<int>());
        ResetEditState(vm);
        var table = vm.NotchCacheForTests.LastGeneratedTable;
        var preview = vm.NotchCanvasPreviewItems;
        var validation = vm.NotchValidationItems;
        var status = vm.StatusText;
        var close = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        NotchDetailViewModel? opened = null;
        Task explanation = Task.CompletedTask;
        vm.OpenNotchDetailAsync = detail =>
        {
            opened = detail;
            explanation = ObserveExplanationAsync(detail);
            return close.Task.WaitAsync(TestContext.Current.CancellationToken);
        };
        var command = vm.ShowNotchDetailCommand.ExecuteAsync(null);
        try
        {
            Assert.IsType<NotchDetailViewModel>(opened);
            Assert.False(command.IsCompleted);
            complete(close);
            var error = await Record.ExceptionAsync(() => command.WaitAsync(TestContext.Current.CancellationToken));
            await explanation;

            assertFailure(error);
            Assert.Same(table, vm.NotchCacheForTests.LastGeneratedTable);
            Assert.Same(preview, vm.NotchCanvasPreviewItems);
            Assert.Same(validation, vm.NotchValidationItems);
            Assert.Equal(status, vm.StatusText);
            Assert.False(vm.IsNotchExporting);
            Assert.False(vm.HasUnsavedChanges);
            Assert.False(vm.CanUndo);
        }
        finally
        {
            close.TrySetResult();
            await Record.ExceptionAsync(() => command.WaitAsync(TestContext.Current.CancellationToken));
            await explanation;
        }
    }

    private static async Task<(FreeformHelperViewModel Vm, RecordingBackgroundWorkRunner Prewarm)> CreateWorkspaceAsync(
        WorkspaceCompatibilityTestScope files)
    {
        var path = await files.SaveProjectAsync("detail", replacement: true, preview: true);
        var vm = files.CreateViewModel();
        var prewarm = new RecordingBackgroundWorkRunner();
        files.ShellOf(vm).BackgroundWork.Runner = prewarm;
        await WorkspaceCompatibilityTestScope.LoadAsync(vm, path);
        await WorkspaceCompatibilityTestScope.MatchAndDetectAsync(vm);
        await WaitForPrewarmAsync(prewarm);
        return (vm, prewarm);
    }

    // A finished drain may start the next one, so wait until no new drain appears.
    private static async Task WaitForPrewarmAsync(RecordingBackgroundWorkRunner work)
    {
        int started;
        do
        {
            started = work.StartedCount(ShellViewModel.WorkspaceSourceChangeDrainWorkName);
            await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName)
                .WaitAsync(TestContext.Current.CancellationToken);
            await HeadlessUiPump.FlushQueueAsync();
        }
        while (work.StartedCount(ShellViewModel.WorkspaceSourceChangeDrainWorkName) != started);
    }

    private static async Task ObserveExplanationAsync(NotchDetailViewModel detail)
    {
        var published = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(detail.ExplanationMessage)) published.TrySetResult();
        }
        detail.PropertyChanged += OnChanged;
        try
        {
            if (detail.ExplanationMessage == "Working out rows...")
                await published.Task.WaitAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            detail.PropertyChanged -= OnChanged;
        }
    }
}
