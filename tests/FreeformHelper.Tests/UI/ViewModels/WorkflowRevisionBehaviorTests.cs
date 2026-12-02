// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class WorkflowRevisionBehaviorTests
{
    [AvaloniaFact]
    public async Task EmptyDetectionCompletesAndSettingsMakeSelfAndDownstreamStaleAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await owner.AutoDetectFreeformsCommand.ExecuteAsync(null);
        var completed = owner.GetWorkflowStateSnapshot();
        Assert.True(completed.HasStep2Result);
        Assert.Equal(WorkflowResultStatus.Completed, completed.Step2.Status);
        Assert.Contains("tagged=0", owner.FreeformAutoDetectSummary, StringComparison.Ordinal);
        owner.ApplyCanvasSelection([owner.CadPads[0].Id], []);
        await owner.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview);
        await owner.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep3Result);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep4Result);
        var draft = owner.CreateSettingsWindowViewModel();
        draft.FreeformAxisThreshold = 0.42m;

        draft.SaveCommand.Execute(null);

        var stale = owner.GetWorkflowStateSnapshot();
        Assert.Equal(WorkflowResultStatus.Stale, stale.Step2.Status);
        Assert.Equal(WorkflowResultStatus.Stale, stale.Step3.Status);
        Assert.Equal(WorkflowResultStatus.Stale, stale.Step4.Status);
        Assert.False(stale.HasStep2Result || stale.HasStep3Result || stale.HasStep4Result);
        Assert.True(stale.HasStep1Result);
        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(RuntimeQueryResponseBuilder.BuildWorkflowPayload(stale)));
        Assert.Equal(stale.HasStep1Result, payload.RootElement.GetProperty("hasStep1Result").GetBoolean());
        Assert.Equal(stale.HasStep2Result, payload.RootElement.GetProperty("hasStep2Result").GetBoolean());
        Assert.Equal(stale.HasStep3Result, payload.RootElement.GetProperty("hasStep3Result").GetBoolean());
        Assert.Equal(stale.HasStep4Result, payload.RootElement.GetProperty("hasStep4Result").GetBoolean());
    }

    [AvaloniaFact]
    public async Task ProjectReplayPublishesEmptySuccessFromTheSameExecutionPathAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        owner.AutoReplayStep2AfterProjectLoad = true;
        owner.PickSaveProjectPathAsync = () => Task.FromResult<string?>(files.PathFor("project.json"));
        Assert.True(await owner.SaveProjectAsync(), owner.StatusText);

        Assert.True((await owner.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await owner.WaitForGridRebuildIdleAsync();

        var replayed = owner.GetWorkflowStateSnapshot();
        Assert.Equal(WorkflowResultStatus.Completed, replayed.Step1.Status);
        Assert.Equal(WorkflowResultStatus.Completed, replayed.Step2.Status);
        Assert.True(replayed.HasStep1Result && replayed.HasStep2Result);
        Assert.Contains("tagged=0", owner.FreeformAutoDetectSummary, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task EmptyPreviewIsCompletedAndGridChangesStaleTheMatchImmediatelyAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        owner.EnableToFull = false;
        owner.ApplyCanvasSelection([owner.CadPads[0].Id], []);
        var result = await owner.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview);
        Assert.Empty(owner.NotchCanvasPreviewItems);
        Assert.True(result.IsReady);
        Assert.Equal(WorkflowResultStatus.Completed, result.Snapshot.Step3.Status);

        owner.GridPaddingPercent = 10m;

        var stale = owner.GetWorkflowStateSnapshot();
        Assert.Equal(WorkflowResultStatus.Stale, stale.Step1.Status);
        Assert.False(stale.HasStep1Result);
        Assert.False(WorkflowStepGateService.Validate(WorkflowStepId.Step5Export, stale).IsAllowed);
        await owner.WaitForGridRebuildIdleAsync();
    }
    [AvaloniaFact]
    public async Task EmptyMatchCompletesWithoutEnablingAnExportThatWasPreviouslyBlockedAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        owner.PanelBiasX = 1000m;
        await owner.WaitForGridRebuildIdleAsync();

        await owner.MatchCommand.ExecuteAsync(null);

        var state = owner.GetWorkflowStateSnapshot();
        Assert.Empty(owner.MatchLinksForCanvas);
        Assert.True(state.HasStep1Result);
        Assert.Equal(WorkflowResultStatus.Completed, state.Step1.Status);
        Assert.Equal("Build CAD↔Regular overlap links with Match overlaps.", owner.WorkspaceMatchSummary);
        Assert.False(WorkflowStepGateService.Validate(WorkflowStepId.Step5Export, state).IsAllowed);
    }

    [AvaloniaFact]
    public async Task RuntimeQueryRunStepAndStatusAgreeWithTheScreenForEmptyAndStaleResultsAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var seed = new SettingsDraftTestScope(await files.LoadAsync());
        using var shell = new ShellViewModel { IsDevPageAvailable = true };
        var owner = shell.FreeformHelper;
        Assert.True((await owner.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await owner.WaitForGridRebuildIdleAsync();
        var query = new RuntimeQueryUseCase(shell);

        var run = await query.ExecuteAsync(new RuntimeQueryRequest(RuntimeQueryProtocol.Version, "run-step",
            new Dictionary<string, string> { ["step"] = "2" }));
        Assert.True(run.Ok);
        Assert.Contains("tagged=0", owner.FreeformAutoDetectSummary, StringComparison.Ordinal);
        owner.FreeformAxisThreshold = 0.42m;
        var status = await query.ExecuteAsync(new RuntimeQueryRequest(RuntimeQueryProtocol.Version, "status", null));

        Assert.True(status.Ok);
        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(status.Data));
        Assert.False(payload.RootElement.GetProperty("workflow").GetProperty("hasStep2Result").GetBoolean());
        Assert.False(owner.GetWorkflowStateSnapshot().HasStep2Result);
        Assert.Equal("Freeform stats: stale.", owner.FreeformAutoDetectSummary);
    }

}
