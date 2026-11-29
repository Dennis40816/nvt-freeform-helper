// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed partial class IndexMappingRepairEffectTests
{
    [AvaloniaFact]
    public async Task ApplyDiffOverrideUpdatesTheOpenReportAndChangesOnlySelectedPadInfoAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var refresh = RecordRefreshes(report);
        var selected = SelectRepair(report);
        var cadId = selected.CadPadId!.Value;
        var before = CapturePadInfo(vm);
        var originalDecision = CaptureDecision(selected);
        var suggested = selected.ApplyDiffIndex!.Value;
        Assert.NotEqual(before[cadId].DiffIndex, suggested);

        report.ApplyDiffOverrideCommand.Execute(null);
        await refresh.LastStartedAsync(IndexMappingReportViewModel.RefreshWorkName);

        Assert.Equal(suggested, CapturePadInfo(vm)[cadId].DiffIndex);
        Assert.Equal(suggested, CapturePadInfo(vm)[cadId].Override);
        AssertOtherPadsUnchanged(vm, before, [cadId]);
        var updated = CaptureDecision(GetRepair(report, cadId));
        Assert.Equal($"diff {suggested}", updated.Current);
        Assert.NotEqual(originalDecision, updated);
        Assert.Equal(vm.DxfRegularMappingSummary, report.Summary);
        var reanalyzed = await RepairWorkspace.AnalyzeAsync(vm);
        Assert.Equal(CaptureDecision(GetRepair(reanalyzed, cadId)), updated);
        Assert.Equal(reanalyzed.Summary, report.Summary);
        Assert.Equal(reanalyzed.OpenIssueCount, report.OpenIssueCount);
        Assert.Equal(reanalyzed.TotalDecisionCount, report.TotalDecisionCount);
    }

    [AvaloniaFact]
    public async Task RefreshAfterRepairKeepsFilterSearchStepSelectionAndActionStatusAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var refresh = RecordRefreshes(report);
        SelectRepair(report);
        var selected = report.DecisionRows[2];
        report.SelectDecisionCommand.Execute(selected);
        var cadId = selected.CadPadId!.Value;
        report.SelectVerificationStepCommand.Execute(IndexMappingVerificationStep.Step6);
        var revision = report.TableRevision;

        report.ApplyDiffOverrideCommand.Execute(null);
        await refresh.LastStartedAsync(IndexMappingReportViewModel.RefreshWorkName);

        Assert.Equal(revision + 1, report.TableRevision);
        Assert.Equal(IndexMappingDecisionFilterMode.ChangedByMask, report.SelectedFilterMode);
        Assert.Equal(IndexMappingVerificationStep.Step6, report.ActiveVerificationStep);
        Assert.Equal("Diff repair override applied.", report.ActionStatus);
        Assert.NotSame(selected, report.SelectedDecision);
        Assert.Equal(cadId, report.SelectedDecision!.CadPadId);
        Assert.True(report.SelectedDecision.IsInspectorSelected);

        report.SearchKeyword = report.SelectedDecision.Title;
        report.ClearOverrideCommand.Execute(null);
        await refresh.LastStartedAsync(IndexMappingReportViewModel.RefreshWorkName);

        Assert.Equal(selected.Title, report.SearchKeyword);
        Assert.Equal(cadId, Assert.Single(report.DecisionRows).CadPadId);
    }

    [AvaloniaFact]
    public async Task SegmentRepairRefreshesTheOpenReportOnceAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var refresh = RecordRefreshes(report);
        SelectRepair(report);

        report.ApplySegmentDiffOverridesCommand.Execute(null);
        await refresh.LastStartedAsync(IndexMappingReportViewModel.RefreshWorkName);

        Assert.Equal(1, refresh.StartedCount(IndexMappingReportViewModel.RefreshWorkName));
        Assert.Equal("Segment diff repair applied for 2/2 rows.", report.ActionStatus);
    }

    [AvaloniaFact]
    public async Task ClearWithNothingSavedReportsItAndDoesNotRefreshAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var initial = await RepairWorkspace.AnalyzeAsync(vm);
        var cadId = SelectRepair(initial).CadPadId!.Value;
        vm.ClearCadOutputFwDiffIndexOverride(cadId);
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var refresh = RecordRefreshes(report);
        report.SelectDecisionCommand.Execute(report.DecisionRows.First(row => row.CadPadId == cadId));

        report.ClearOverrideCommand.Execute(null);

        Assert.Equal("No override to clear.", report.ActionStatus);
        Assert.Equal($"Override clear: CAD {cadId} has no saved override.", vm.StatusText);
        Assert.Equal(0, refresh.StartedCount(IndexMappingReportViewModel.RefreshWorkName));
    }

    private static RecordingBackgroundWorkRunner RecordRefreshes(IndexMappingReportViewModel report)
    {
        var runner = new RecordingBackgroundWorkRunner();
        report.BackgroundWork.Runner = runner;
        return runner;
    }

    [AvaloniaFact]
    public async Task ApplySegmentDiffOverridesChangesEverySegmentMemberAndNoOtherPadAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var selected = SelectRepair(report);
        var members = report.DecisionRows.Where(row =>
                row.FilterMode == IndexMappingDecisionFilterMode.ChangedByMask &&
                row.IcIndex == selected.IcIndex && row.RowIndex == selected.RowIndex &&
                row.SegmentIndex == selected.SegmentIndex)
            .ToArray();
        Assert.Equal(2, members.Length);
        Assert.All(members, row => Assert.Equal(2, row.SegmentMemberCount));
        var before = CapturePadInfo(vm);
        var expected = members.ToDictionary(row => row.CadPadId!.Value, row => row.ApplyDiffIndex!.Value);
        Assert.All(expected, pair => Assert.NotEqual(before[pair.Key].DiffIndex, pair.Value));

        report.ApplySegmentDiffOverridesCommand.Execute(null);

        var after = CapturePadInfo(vm);
        Assert.All(expected, pair => Assert.Equal(pair.Value, after[pair.Key].DiffIndex));
        AssertOtherPadsUnchanged(vm, before, expected.Keys);
        var refreshed = await RepairWorkspace.AnalyzeAsync(vm);
        Assert.All(expected, pair => Assert.Equal($"diff {pair.Value}", GetRepair(refreshed, pair.Key).CurrentDisplay));
    }

    [AvaloniaFact]
    public async Task ApplyOutputFwDiffOverridesChangesVisibleRepairAndNoHiddenPadAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var selected = SelectRepair(report);
        var cadId = selected.CadPadId!.Value;
        report.SearchKeyword = selected.Title;
        Assert.Same(selected, Assert.Single(report.DecisionRows));
        var before = CapturePadInfo(vm);

        report.ApplyCadOutputFwDiffOverridesCommand.Execute(null);

        Assert.Equal(selected.ApplyDiffIndex, CapturePadInfo(vm)[cadId].DiffIndex);
        Assert.NotEqual(before[cadId], CapturePadInfo(vm)[cadId]);
        AssertOtherPadsUnchanged(vm, before, [cadId]);
    }

    [AvaloniaFact]
    public async Task ClearAfterDiffRepairRemovesTheRepairAndUpdatesTheOpenReportAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var refresh = RecordRefreshes(report);
        var selected = SelectRepair(report);
        var cadId = selected.CadPadId!.Value;
        var suggested = selected.ApplyDiffIndex!.Value;
        var before = CapturePadInfo(vm);
        report.ApplyDiffOverrideCommand.Execute(null);
        await refresh.LastStartedAsync(IndexMappingReportViewModel.RefreshWorkName);
        Assert.Equal(cadId, report.SelectedDecision!.CadPadId);

        report.ClearOverrideCommand.Execute(null);
        await refresh.LastStartedAsync(IndexMappingReportViewModel.RefreshWorkName);

        Assert.Equal("Override cleared.", report.ActionStatus);
        Assert.Equal($"Override cleared: CAD {cadId}.", vm.StatusText);
        Assert.Null(vm.GetCadOutputFwDiffIndexOverride(cadId));
        Assert.Null(CapturePadInfo(vm)[cadId].Override);
        AssertOtherPadsUnchanged(vm, before, [cadId]);
        var updated = CaptureDecision(GetRepair(report, cadId));
        var reanalyzed = await RepairWorkspace.AnalyzeAsync(vm);
        Assert.Equal(CaptureDecision(GetRepair(reanalyzed, cadId)), updated);

        vm.UndoCommand.Execute(null);

        Assert.Equal(suggested, vm.GetCadOutputFwDiffIndexOverride(cadId));
    }

    [AvaloniaFact]
    public async Task UndoDiffRepairRestoresPreApplyPadInfoAndReanalyzedDecisionAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var selected = SelectRepair(report);
        var cadId = selected.CadPadId!.Value;
        var before = CapturePadInfo(vm);
        var decisionBefore = CaptureDecision(selected);
        report.ApplyDiffOverrideCommand.Execute(null);
        Assert.NotEqual(before[cadId], CapturePadInfo(vm)[cadId]);
        Assert.True(vm.UndoCommand.CanExecute(null));

        vm.UndoCommand.Execute(null);

        AssertPadInfoEquals(before, CapturePadInfo(vm));
        var refreshed = await RepairWorkspace.AnalyzeAsync(vm);
        Assert.Equal(decisionBefore, CaptureDecision(GetRepair(refreshed, cadId)));
    }

    [AvaloniaFact]
    public async Task LocateIssueReplacesCanvasSelectionWithItsCadAndRegularPadAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var selected = SelectRepair(report);
        var otherCadId = vm.CadPads.First(pad => pad.Id != selected.CadPadId).Id;
        vm.ApplyCanvasSelection([otherCadId], []);

        report.LocateSelectedIssueCommand.Execute(null);

        Assert.Equal(selected.CadPadId, Assert.Single(vm.SelectedCadPadIds));
        Assert.Equal(selected.LocateRegularPadIndex, Assert.Single(vm.SelectedRegularPadIndices));
        Assert.Equal("Diagnostic row focused on canvas.", report.ActionStatus);
    }

    [AvaloniaFact]
    public async Task SelectVerificationStepKeepsExistingCanvasSelectionAsync()
    {
        using var workspace = new RepairWorkspace();
        var vm = await workspace.OpenAsync();
        var report = await RepairWorkspace.AnalyzeAsync(vm);
        var selected = SelectRepair(report);
        var otherCadId = vm.CadPads.First(pad => pad.Id != selected.CadPadId).Id;
        var otherRegularId = vm.RegularPads.First(pad => pad.RegularPadId != selected.LocateRegularPadIndex).RegularPadId;
        vm.ApplyCanvasSelection([otherCadId], [otherRegularId]);

        report.SelectVerificationStepCommand.Execute(IndexMappingVerificationStep.Step6);

        Assert.Equal(IndexMappingVerificationStep.Step6, report.ActiveVerificationStep);
        Assert.Same(selected, report.SelectedDecision);
        Assert.Equal(otherCadId, Assert.Single(vm.SelectedCadPadIds));
        Assert.Equal(otherRegularId, Assert.Single(vm.SelectedRegularPadIndices));
    }
}
