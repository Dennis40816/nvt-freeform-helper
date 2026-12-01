// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class MappingReportRevisionTests
{
    [AvaloniaFact]
    public async Task OpenReportObservesSettingsApplyAfterTheOpenCallbackReturnsAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await owner.MatchCommand.ExecuteAsync(null);
        await owner.AutoDetectFreeformsCommand.ExecuteAsync(null);
        var cad = Assert.Single(owner.CadPads, static pad => pad.Layer == "signal-a");
        owner.ApplyCanvasSelection([cad.Id], []);
        owner.Step4Index.ShiftDelta = 20m;
        owner.OffsetSelectedCadOutputFwDiffIndicesCommand.Execute(null);
        IndexMappingReportViewModel? opened = null;
        owner.OpenIndexMappingReportAsync = report =>
        {
            opened = report;
            return Task.CompletedTask;
        };

        await owner.AnalyzeIndexMappingCommand.ExecuteAsync(null);

        var report = Assert.IsType<IndexMappingReportViewModel>(opened);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep4Result);
        Assert.Equal(owner.DxfRegularMappingSummary, report.Summary);
        Assert.NotEqual("stale", report.OverallStatusText);
        report.SelectDecisionCommand.Execute(report.DecisionRows.First(row => row.CadPadId == cad.Id));
        Assert.True(report.CanClearSelectedIssueOverride);
        var rows = report.DecisionRows.ToArray();
        var notifications = 0;
        report.PropertyChanged += (_, _) => notifications++;
        var draft = owner.CreateSettingsWindowViewModel();
        draft.MappingWeightIou += 1m;

        draft.SaveCommand.Execute(null);

        Assert.True(notifications > 0);
        Assert.False(owner.GetWorkflowStateSnapshot().HasStep4Result);
        Assert.Equal("Diagnostics: stale.", report.Summary);
        Assert.Equal(owner.DxfRegularMappingSummary, report.Summary);
        Assert.Equal("Status: stale", report.OverallStatusSummaryText);
        Assert.Equal(rows, report.DecisionRows);
        Assert.False(report.CanApplySelectedIssueOverride);
        Assert.False(report.CanApplySelectedDiffOverride);
        Assert.False(report.CanApplySelectedSegmentDiffOverrides);
        Assert.False(report.CanApplyCadOutputFwDiffOverrides);
        Assert.False(report.CanClearSelectedIssueOverride);
        report.ApplyCadOutputFwDiffOverridesCommand.Execute(null);
        Assert.Equal("Diagnostics: stale.", report.ActionStatus);
    }

    [AvaloniaFact]
    public async Task ReplacingTheOpenReportStopsNotifyingThePreviousReportAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        var reports = new List<IndexMappingReportViewModel>();
        owner.OpenIndexMappingReportAsync = report =>
        {
            reports.Add(report);
            return Task.CompletedTask;
        };
        await owner.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        var first = Assert.Single(reports);
        var firstNotifications = 0;
        first.PropertyChanged += (_, _) => firstNotifications++;

        await owner.AnalyzeIndexMappingCommand.ExecuteAsync(null);

        Assert.Equal(2, reports.Count);
        var current = reports[1];
        Assert.NotSame(first, current);
        var previousNotifications = firstNotifications;
        var currentNotifications = 0;
        current.PropertyChanged += (_, _) => currentNotifications++;
        var draft = owner.CreateSettingsWindowViewModel();
        draft.MappingWeightIou += 1m;
        draft.SaveCommand.Execute(null);

        Assert.True(currentNotifications > 0);
        Assert.Equal(previousNotifications, firstNotifications);
        Assert.Equal("Status: stale", current.OverallStatusSummaryText);
    }

    [Fact]
    public async Task RerunningTheSameInputsKeepsTheDisplayedPayloadCurrentAsync()
    {
        var execution = new WorkflowExecutionState(static () => typeof(MappingReportRevisionTests), static () => { }, static () => { });
        execution.Complete();
        var report = new MappingReportPresentation("Accepted diagnostics.");
        using var subscription = report.Attach(execution, static () => { });
        var inputRevision = execution.Current.InputRevision;

        var run = await execution.RunAsync(() => Task.FromResult(1));
        Assert.Equal("Diagnostics: running...", report.Summary);
        Assert.True(execution.TryComplete(run));

        Assert.Equal(inputRevision, execution.Current.InputRevision);
        Assert.True(report.IsCurrent);
        Assert.Equal("Accepted diagnostics.", report.Summary);
    }

    [Fact]
    public async Task NewCompletionCannotMakeAnOlderReportCurrentUntilItsPayloadIsReloadedAsync()
    {
        var execution = new WorkflowExecutionState(static () => typeof(MappingReportRevisionTests), static () => { }, static () => { });
        execution.Complete();
        var report = new MappingReportPresentation("Accepted diagnostics.");
        var notifications = 0;
        using (report.Attach(execution, () => notifications++))
        {
            Assert.True(report.IsCurrent);
            Assert.Equal("Accepted diagnostics.", report.Summary);
            execution.Invalidate();
            Assert.Equal("Diagnostics: stale.", report.Summary);
            var run = await execution.RunAsync(() => Task.FromResult(1));
            Assert.Equal("Diagnostics: running...", report.Summary);
            Assert.True(execution.TryComplete(run));
            Assert.False(report.IsCurrent);
            Assert.Equal("Diagnostics: stale.", report.Summary);

            report.Publish("New diagnostics.");

            Assert.True(report.IsCurrent);
            Assert.Equal("New diagnostics.", report.Summary);
        }

        var detachedNotifications = notifications;
        execution.Invalidate();
        Assert.Equal(detachedNotifications, notifications);
    }
}
