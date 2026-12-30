// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed partial class SettingsDraftFieldMatrixTests
{
    [AvaloniaFact]
    public async Task NotchSettingSavedWithAGridValueClearsThePreviewBeforeTheRebuildAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        Assert.NotEmpty(owner.NotchCanvasPreviewItems);
        var draft = owner.CreateSettingsWindowViewModel();
        draft.EnableToRegular = !draft.EnableToRegular;
        draft.GridPaddingPercent = 12m;

        draft.SaveCommand.Execute(null);

        // No step 2 setting changed, so only the settings plan can clear the preview here.
        Assert.Empty(owner.NotchCanvasPreviewItems);
        await owner.WaitForGridRebuildIdleAsync();
    }

    [AvaloniaTheory]
    [InlineData(nameof(SettingsWindowViewModel.MappingWeightIou))]
    [InlineData(nameof(SettingsWindowViewModel.MappingWeightCentroidDistance))]
    [InlineData(nameof(SettingsWindowViewModel.MappingWeightAreaRatio))]
    [InlineData(nameof(SettingsWindowViewModel.MappingLowConfidenceThreshold))]
    [InlineData(nameof(SettingsWindowViewModel.MappingAmbiguousMargin))]
    [InlineData(nameof(SettingsWindowViewModel.MappingCandidateNumber))]
    public async Task MappingApplyOnlyInvalidatesDiagnosticsAndPreservesTheGeneratedTableAsync(string name)
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        var session = await owner.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(session);
        Assert.NotEmpty(session.Table.Rows);
        var table = Assert.IsType<NotchTable>(owner.NotchCacheForTests.LastGeneratedTable);
        owner.NotchExportSummary = "Existing export result.";
        var before = owner.GetWorkflowStateSnapshot();
        Assert.True(before.HasStep4Result);
        Assert.Equal(WorkflowResultStatus.Completed, before.Step5.Status);
        var draft = owner.CreateSettingsWindowViewModel();
        Edit(draft, owner, name);
        Assert.NotEqual(ReadLive(owner, name), Read(draft, name));

        draft.SaveCommand.Execute(null);

        var after = owner.GetWorkflowStateSnapshot();
        Assert.Equal(before.Step1, after.Step1);
        Assert.Equal(before.Step2, after.Step2);
        Assert.Equal(before.Step3, after.Step3);
        Assert.Equal(before.Step5, after.Step5);
        Assert.Equal(WorkflowResultStatus.Stale, after.Step4.Status);
        Assert.Equal("Diagnostics: stale.", owner.DxfRegularMappingSummary);
        Assert.Same(table, owner.NotchCacheForTests.LastGeneratedTable);
        Assert.Equal("Existing export result.", owner.NotchExportSummary);
        Assert.True(WorkflowStepGateService.Validate(WorkflowStepId.Step5Export, after).IsAllowed);
        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(RuntimeQueryResponseBuilder.BuildWorkflowPayload(after)));
        Assert.False(payload.RootElement.GetProperty("hasStep4Result").GetBoolean());
    }

    [AvaloniaTheory]
    [InlineData(nameof(SettingsWindowViewModel.EnableV21))]
    [InlineData(nameof(SettingsWindowViewModel.EnableV22))]
    [InlineData(nameof(SettingsWindowViewModel.NullValue))]
    [InlineData(nameof(SettingsWindowViewModel.NotchThresholdQ7))]
    [InlineData(nameof(SettingsWindowViewModel.NotchThresholdPercent))]
    [InlineData(nameof(SettingsWindowViewModel.LinkNotchThresholds))]
    [InlineData(nameof(SettingsWindowViewModel.SelectedNotchExportProfileOption))]
    [InlineData(nameof(SettingsWindowViewModel.SelectedNotchExportFileTypeOption))]
    [InlineData(nameof(SettingsWindowViewModel.EnableTargetCoverageGuard))]
    [InlineData(nameof(SettingsWindowViewModel.TargetCoverageCapPercent))]
    public async Task ExportApplyOnlyInvalidatesFinalProjectionAsync(string name)
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        var session = await owner.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(session);
        Assert.NotEmpty(session.Table.Rows);
        Assert.NotNull(owner.NotchCacheForTests.LastGeneratedTable);
        owner.NotchExportSummary = "Existing export result.";
        var before = owner.GetWorkflowStateSnapshot();
        Assert.Equal(WorkflowResultStatus.Completed, before.Step5.Status);
        var draft = owner.CreateSettingsWindowViewModel();
        Edit(draft, owner, name);
        Assert.NotEqual(ReadLive(owner, name), Read(draft, name));

        draft.SaveCommand.Execute(null);

        var after = owner.GetWorkflowStateSnapshot();
        Assert.Equal(before.Step1, after.Step1);
        Assert.Equal(before.Step2, after.Step2);
        Assert.Equal(before.Step3, after.Step3);
        Assert.Equal(before.Step4, after.Step4);
        Assert.Equal(WorkflowResultStatus.Stale, after.Step5.Status);
        Assert.Null(owner.NotchCacheForTests.LastGeneratedTable);
        Assert.Equal("Notch export: stale.", owner.NotchExportSummary);
        Assert.True(WorkflowStepGateService.Validate(WorkflowStepId.Step5Export, after).IsAllowed);
    }

    [AvaloniaTheory]
    [InlineData(nameof(SettingsWindowViewModel.FreeformAxisThreshold))]
    [InlineData(nameof(SettingsWindowViewModel.EnableAutoDetectXy))]
    [InlineData(nameof(SettingsWindowViewModel.EnableFreeformEdgeSpecialization))]
    public async Task DetectionApplyRejectsRetainedTagsInNotchReadsButKeepsDxfExportAllowedAsync(string name)
    {
        using var files = new NotchDataEditExportTestScope();
        using var scope = new SettingsDraftTestScope(await files.CreateAsync());
        var owner = scope.Owner;
        owner.ApplyCanvasSelection([owner.CadPads[0].Id], []);
        await owner.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview);
        await owner.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        await files.ExportAsync(owner);
        var before = owner.GetWorkflowStateSnapshot();
        Assert.True(before.HasStep2Result && before.HasStep3Result && before.HasStep4Result);
        Assert.Equal(WorkflowResultStatus.Completed, before.Step5.Status);
        var tags = owner.RegularPads.Select(static pad => pad.Freeform).ToArray();
        var draft = owner.CreateSettingsWindowViewModel();
        Edit(draft, owner, name);
        Assert.NotEqual(ReadLive(owner, name), Read(draft, name));

        draft.SaveCommand.Execute(null);

        var after = owner.GetWorkflowStateSnapshot();
        Assert.Equal(before.Step1, after.Step1);
        Assert.Equal(WorkflowResultStatus.Stale, after.Step2.Status);
        Assert.Equal(WorkflowResultStatus.Stale, after.Step3.Status);
        Assert.Equal(WorkflowResultStatus.Stale, after.Step4.Status);
        Assert.Equal(WorkflowResultStatus.Stale, after.Step5.Status);
        Assert.Equal(tags, owner.RegularPads.Select(static pad => pad.Freeform));
        var pickerCalls = files.SavePickerCalls;
        await owner.ExportNotchCommand.ExecuteAsync(null);
        Assert.Equal(pickerCalls, files.SavePickerCalls);
        Assert.Contains("before using stale tags", owner.NotchExportSummary, StringComparison.Ordinal);
        Assert.Null(await owner.CreateSimulationWorkspaceSessionAsync(silent: true));
        Assert.Null(owner.NotchCacheForTests.LastGeneratedTable);
        var dxfPath = Path.ChangeExtension(files.ExportPath, ".dxf");
        owner.PickSaveExportPathAsync = (_, _) => Task.FromResult<string?>(dxfPath);
        await owner.ExportDxfVisibleCommand.ExecuteAsync(null);
        Assert.True(File.Exists(dxfPath), owner.StatusText);
        Assert.Contains("LWPOLYLINE", await TestFiles.ReadContentAsync(dxfPath, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        await owner.AutoDetectFreeformsCommand.ExecuteAsync(null);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep2Result);
        Assert.True(WorkflowStepGateService.ValidateNotchTagSource(owner.GetWorkflowStateSnapshot().Step2).IsAllowed);
        await owner.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(owner.NotchCacheForTests.LastGeneratedTable);
        Assert.True(owner.GetWorkflowStateSnapshot().Step5.IsCurrent);
    }
}
