// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using System.ComponentModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class BackgroundOperationProjectReloadCharacterizationTests
{
    [AvaloniaFact]
    public async Task ProjectReload_WithMappingReportPending_RetainsRunnerAndBusyScopeUntilOldOperationCompletes()
    {
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await files.CreateLoadedAsync();
        vm.PickSaveProjectPathAsync = vm.PickLoadProjectPathAsync;
        vm.ConfirmEmbedDxfAsync = () => Task.FromResult(false);
        Assert.True(await vm.SaveProjectAsync());
        var runner = new RecordingBackgroundWorkRunner();
        vm.BackgroundWork.Runner = runner;
        await RefreshInspectorAsync(vm, runner, expectedStarts: 1);
        using var changes = new OperationNotifications(vm);
        using var report = new SavePathGate();
        vm.OpenIndexMappingReportAsync = _ => report.PickAsync("report", "");
        var operation = await report.StartAndWaitForEntryAsync(() => vm.AnalyzeIndexMappingCommand.ExecuteAsync(null));
        try
        {
            Assert.False(operation.IsCompleted);
            Assert.True(vm.IsAnalyzingIndexMapping);
            Assert.True(vm.IsModalLoadingSpinnerVisible);
            Assert.False(vm.IsCadLoadCanvasOverlayVisible);

            await vm.LoadProjectCommand.ExecuteAsync(null);

            Assert.DoesNotContain("failed", vm.StatusText, StringComparison.OrdinalIgnoreCase);
            Assert.Single(vm.CadPads);
            Assert.Equal(2, vm.RegularPads.Count);
            Assert.False(operation.IsCompleted);
            Assert.True(vm.IsAnalyzingIndexMapping);
            Assert.True(vm.IsModalLoadingSpinnerVisible);
            Assert.False(vm.IsCadLoadCanvasOverlayVisible);
            Assert.Same(runner, vm.BackgroundWork.Runner);
            // A real refresh after reload must still pass through the injected runner.
            await RefreshInspectorAsync(vm, runner, expectedStarts: 2);
            Assert.Equal(4, changes.Changes.Length);
        }
        finally
        {
            report.Release();
            await operation;
        }

        Assert.False(vm.IsAnalyzingIndexMapping);
        Assert.False(vm.IsModalLoadingSpinnerVisible);
        Assert.False(vm.IsCadLoadCanvasOverlayVisible);
        Assert.Equal(1.0, vm.IndexMappingProgress);
        var notifications = changes.Changes;
        Assert.All(notifications, change => Assert.Same(vm, change.Sender));
        Assert.Equal(new[]
        {
            (nameof(vm.IsModalLoadingSpinnerVisible), true),
            (nameof(vm.IsAnalyzingIndexMapping), true),
            (nameof(vm.IsCadLoadCanvasOverlayVisible), true),
            (nameof(vm.IsCadLoadCanvasOverlayVisible), false),
            (nameof(vm.IsAnalyzingIndexMapping), false),
            (nameof(vm.IsModalLoadingSpinnerVisible), false),
        }, notifications.Select(change => (change.Name, change.Value)));
    }

    private static async Task RefreshInspectorAsync(FreeformHelperViewModel vm, RecordingBackgroundWorkRunner runner, int expectedStarts)
    {
        vm.ApplyCanvasSelection([], [vm.RegularPads[0].Index]);
        await runner.LastStartedAsync(FreeformHelperViewModel.DeferredRegularInspectorRefreshWorkName)
            .WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(expectedStarts, runner.StartedCount(FreeformHelperViewModel.DeferredRegularInspectorRefreshWorkName));
        vm.ApplyCanvasSelection([], []);
    }

    private sealed class OperationNotifications : IDisposable
    {
        private readonly FreeformHelperViewModel _vm;
        private readonly ConcurrentQueue<(object? Sender, string Name, bool Value)> _changes = new();

        public OperationNotifications(FreeformHelperViewModel vm)
        {
            _vm = vm;
            _vm.PropertyChanged += OnChanged;
        }

        public (object? Sender, string Name, bool Value)[] Changes => _changes.ToArray();

        private void OnChanged(object? sender, PropertyChangedEventArgs change)
        {
            bool? value = change.PropertyName switch
            {
                nameof(_vm.IsAnalyzingIndexMapping) => _vm.IsAnalyzingIndexMapping,
                nameof(_vm.IsModalLoadingSpinnerVisible) => _vm.IsModalLoadingSpinnerVisible,
                nameof(_vm.IsCadLoadCanvasOverlayVisible) => _vm.IsCadLoadCanvasOverlayVisible,
                _ => null,
            };
            if (value is bool current && change.PropertyName is string name)
            {
                _changes.Enqueue((sender, name, current));
            }
        }

        public void Dispose() => _vm.PropertyChanged -= OnChanged;
    }
}
