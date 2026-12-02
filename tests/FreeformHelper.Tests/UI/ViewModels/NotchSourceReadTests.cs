// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchSourceReadTests
{
    [AvaloniaFact]
    public async Task MatchingCanDiscardPublishedTagsWithoutMakingOptionalDetectionAnExportPrerequisiteAsync()
    {
        using var files = new NotchDataEditExportTestScope();
        using var scope = new SettingsDraftTestScope(await files.CreateAsync());
        var owner = scope.Owner;
        Assert.True(owner.GetWorkflowStateSnapshot().Step2.HasPublishedResult);
        Assert.Contains(owner.RegularPads, static pad => pad.Freeform != FreeformType.None);

        await owner.MatchCommand.ExecuteAsync(null);

        var state = owner.GetWorkflowStateSnapshot();
        Assert.True(state.HasStep1Result);
        Assert.All(owner.RegularPads, static pad => Assert.Equal(FreeformType.None, pad.Freeform));
        Assert.False(state.Step2.HasPublishedResult);
        Assert.True(WorkflowStepGateService.ValidateNotchTagSource(state.Step2).IsAllowed);
        await owner.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(owner.NotchCacheForTests.LastGeneratedTable);
        Assert.True(owner.GetWorkflowStateSnapshot().Step5.IsCurrent);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavePickerOnlyBlocksChangesToSourcesTheNotchExportConsumesAsync(bool mappingOnly)
    {
        using var files = new NotchDataEditExportTestScope();
        using var scope = new SettingsDraftTestScope(await files.CreateAsync());
        var owner = scope.Owner;
        var expected = await files.ExportAsync(owner);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep2Result);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep4Result);
        File.Delete(files.ExportPath);
        owner.PickSaveNotchPathAsync = (_, _) =>
        {
            var draft = owner.CreateSettingsWindowViewModel();
            if (mappingOnly) draft.MappingWeightIou += 1m;
            else draft.FreeformAxisThreshold = 0.42m;
            draft.SaveCommand.Execute(null);
            return Task.FromResult<string?>(files.ExportPath);
        };

        await owner.ExportNotchCommand.ExecuteAsync(null);

        Assert.False(owner.GetWorkflowStateSnapshot().HasStep4Result);
        Assert.Equal(mappingOnly, File.Exists(files.ExportPath));
        if (mappingOnly)
        {
            Assert.Equal(expected, await TestFiles.ReadContentAsync(files.ExportPath, TestContext.Current.CancellationToken));
            Assert.Equal(1.0, owner.NotchExportProgress);
        }
        else
        {
            Assert.Contains("before using stale tags", owner.NotchExportSummary, StringComparison.Ordinal);
        }
    }
}
