// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Pins when an export review draft becomes project state.</summary>
[Collection("HeadlessUiSerial")]
public sealed class NotchExportDraftCharacterizationTests
{
    private static readonly string[] _appliedChanges =
    [
        nameof(FreeformHelperViewModel.SelectedNotchExportFileTypeOption),
        nameof(FreeformHelperViewModel.EnableV22),
        "Exit",
    ];
    private static readonly NotchApplySimulationDiffCell[] _unsafeCells =
    [
        new(RegularPadId: 1, RegularRow: 0, RegularCol: 0, IcIndex: 0, DiffIndex: 0,
            BeforeValue: 400d, AfterValue: 500d),
    ];

    /// <summary>Confirmation applies type then version even when the selected rows cannot be exported.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfirmationAppliesSettingsBeforeEmptySelectionOrSafetyBlockAsync(bool emptySelection)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await files.CreateExportReadyAsync();
        vm.EnableV21 = true;
        var changes = new List<string>();
        var exitSummary = emptySelection
            ? "C v2.2 export canceled at stage 3: no rows selected."
            : "C v2.2 export blocked at stage 3: Export blocked by EMS safety.";
        vm.PropertyChanged += (sender, args) =>
        {
            Assert.Same(vm, sender);
            if (args.PropertyName is nameof(vm.SelectedNotchExportFileTypeOption) or nameof(vm.EnableV22))
                changes.Add(args.PropertyName);
            if (args.PropertyName == nameof(vm.NotchExportSummary) && vm.NotchExportSummary == exitSummary)
            {
                AssertAppliedDraft(vm);
                changes.Add("Exit");
            }
        };
        var savePickerCalls = 0;
        vm.PickSaveNotchPathAsync = (_, _) =>
        {
            savePickerCalls++;
            return Task.FromResult<string?>(files.ExportPath);
        };
        vm.GetCurrentSimulationSafetyAudit = () => SimulationSafetyAuditService.Analyze(_unsafeCells);
        vm.OpenNotchExportSelectionAsync = selection =>
        {
            SelectCsvV21Draft(selection);
            Assert.True(selection.IsExportBlockedBySimulationSafety);
            if (emptySelection)
            {
                selection.SelectedRowDisplayModeOption = Assert.Single(selection.RowDisplayModeOptions,
                    option => option.Value == NotchExportRowDisplayMode.AllRows);
                selection.AreAllVisibleRowsSelected = false;
            }

            var selected = selection.BuildSelectedTable();
            Assert.Equal(emptySelection, selected.Rows.Count == 0);
            return Task.FromResult<NotchTable?>(selected);
        };

        await vm.ExportNotchCommand.ExecuteAsync(null);

        Assert.Equal(_appliedChanges, changes);
        AssertAppliedDraft(vm);
        Assert.Equal(exitSummary, vm.NotchExportSummary);
        Assert.Equal(0, savePickerCalls);
        Assert.False(vm.IsNotchExporting);
        Assert.False(File.Exists(files.ExportPath));
    }

    /// <summary>A pending draft is isolated; cancel discards it and a cancelled save retains confirmation.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DraftIsAppliedOnlyAfterConfirmationAndSurvivesSaveCancellationAsync(bool confirm)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new OperationProgressLifecycleTestScope();
        var vm = await files.CreateExportReadyAsync();
        vm.EnableV21 = true;
        var entered = new TaskCompletionSource<NotchExportSelectionViewModel>(TaskCreationOptions.RunContinuationsAsynchronously);
        var close = new TaskCompletionSource<NotchTable?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var savePickerCalls = 0;
        vm.PickSaveNotchPathAsync = (_, extension) =>
        {
            savePickerCalls++;
            AssertAppliedDraft(vm);
            Assert.Equal("csv", extension);
            return Task.FromResult<string?>(null);
        };
        vm.OpenNotchExportSelectionAsync = selection =>
        {
            entered.SetResult(selection);
            return close.Task.WaitAsync(TestContext.Current.CancellationToken);
        };
        var export = vm.ExportNotchCommand.ExecuteAsync(null);
        try
        {
            await Task.WhenAny(entered.Task, export).WaitAsync(TestContext.Current.CancellationToken);
            Assert.True(entered.Task.IsCompletedSuccessfully, vm.StatusText);
            var selection = await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            SelectCsvV21Draft(selection);
            Assert.Equal(FreeformHelperViewModel.NotchExportFileType.Cv22, vm.SelectedNotchExportFileTypeOption.Value);
            Assert.True(vm.EnableV21);
            Assert.True(vm.EnableV22);
            Assert.False(export.IsCompleted);

            close.SetResult(confirm ? selection.BuildSelectedTable() : null);
            await export.WaitAsync(TestContext.Current.CancellationToken);

            Assert.Equal(confirm ? 1 : 0, savePickerCalls);
            Assert.Equal(confirm ? FreeformHelperViewModel.NotchExportFileType.Csv : FreeformHelperViewModel.NotchExportFileType.Cv22,
                vm.SelectedNotchExportFileTypeOption.Value);
            Assert.True(vm.EnableV21);
            Assert.Equal(!confirm, vm.EnableV22);
            Assert.Equal(confirm
                ? "CSV review export canceled at stage 4 (save path not selected)."
                : "C v2.2 export canceled at stage 3 (row selection).", vm.NotchExportSummary);
            Assert.False(vm.IsNotchExporting);
            Assert.False(File.Exists(files.ExportPath));
        }
        finally
        {
            close.TrySetResult(null);
            await export.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    private static void SelectCsvV21Draft(NotchExportSelectionViewModel selection)
    {
        selection.SelectedExportTypeOption = Assert.Single(selection.ExportTypeOptions,
            option => option.Value == FreeformHelperViewModel.NotchExportFileType.Csv);
        selection.SelectedVersionOption = Assert.Single(selection.VersionOptions,
            option => option.Value == NotchAlgorithmVersion.V21);
    }

    private static void AssertAppliedDraft(FreeformHelperViewModel vm)
    {
        Assert.Equal(FreeformHelperViewModel.NotchExportFileType.Csv, vm.SelectedNotchExportFileTypeOption.Value);
        Assert.True(vm.EnableV21);
        Assert.False(vm.EnableV22);
    }
}
