// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SettingsDraftOutputParityTests
{
    [AvaloniaFact]
    public async Task DraftAndDirectCommittedSettingsProduceIdenticalNumbersAndV21V22ExportsAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var directFiles = new NotchDataEditExportTestScope();
        using var directScope = new SettingsDraftTestScope(await directFiles.CreateAsync());
        using var draftFiles = new NotchDataEditExportTestScope();
        using var draftScope = new SettingsDraftTestScope(await draftFiles.CreateAsync());
        var direct = directScope.Owner;
        var owner = draftScope.Owner;
        direct.CoordinatePixelWidth = 1234m;
        direct.CoordinatePixelHeight = 567m;
        direct.MappingWeightIou = 2.5m;
        direct.MappingCandidateNumber = 25m;
        direct.EnableToFullRuleTrace = true;
        direct.EnableV21 = true;
        direct.LinkNotchThresholds = false;
        direct.NotchThresholdQ7 = 0m;
        direct.NotchThresholdPercent = 0m;
        direct.NullValue = 42m;
        direct.TargetCoverageCapPercent = 150m;
        var draft = owner.CreateSettingsWindowViewModel();
        draft.CoordinatePixelWidth = 1234m;
        draft.CoordinatePixelHeight = 567m;
        draft.MappingWeightIou = 2.5m;
        draft.MappingCandidateNumber = 25m;
        draft.EnableToFullRuleTrace = true;
        draft.EnableV21 = true;
        draft.LinkNotchThresholds = false;
        draft.NotchThresholdQ7 = 0m;
        draft.NotchThresholdPercent = 0m;
        draft.NullValue = 42m;
        draft.TargetCoverageCapPercent = 150m;
        draft.SaveCommand.Execute(null);

        await NotchDataEditExportTestScope.RunStepsAsync(direct);
        await NotchDataEditExportTestScope.RunStepsAsync(owner);
        foreach (var pad in direct.CadPads)
            Assert.Equal(direct.GetMatchedRegularLinks(pad.Id), owner.GetMatchedRegularLinks(pad.Id));
        Assert.True(JsonElement.DeepEquals(
            JsonSerializer.SerializeToElement(RuntimeQueryResponseBuilder.BuildWorkflowPayload(direct.GetWorkflowStateSnapshot())),
            JsonSerializer.SerializeToElement(RuntimeQueryResponseBuilder.BuildWorkflowPayload(owner.GetWorkflowStateSnapshot()))));
        Assert.True(JsonElement.DeepEquals(
            JsonSerializer.SerializeToElement(RuntimeQueryResponseBuilder.BuildNotchPreviewPayload(direct)),
            JsonSerializer.SerializeToElement(RuntimeQueryResponseBuilder.BuildNotchPreviewPayload(owner))));
        var expected = await direct.CreateSimulationWorkspaceSessionAsync(silent: true);
        var actual = await owner.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Contains(expected.Table.Rows, static row => row.Version == NotchAlgorithmVersion.V21);
        Assert.Contains(expected.Table.Rows, static row => row.Version == NotchAlgorithmVersion.V22);
        Assert.Equal(expected.Table.Rows.Count, actual.Table.Rows.Count);
        foreach (var (before, after) in expected.Table.Rows.Zip(actual.Table.Rows))
        {
            Assert.Equal((before.Version, before.IcIndex, before.DiffIndex, before.RegularPadIndex, before.CadPadId),
                (after.Version, after.IcIndex, after.DiffIndex, after.RegularPadIndex, after.CadPadId));
            Assert.Equal(before.Values, after.Values);
        }
        Assert.Equal(await directFiles.ExportAsync(direct), await draftFiles.ExportAsync(owner));
        Assert.Equal(
            await ExportCAsync(direct, directFiles.ExportPath, FreeformHelperViewModel.NotchExportFileType.Cv21),
            await ExportCAsync(owner, draftFiles.ExportPath, FreeformHelperViewModel.NotchExportFileType.Cv21));
        Assert.Equal(
            await ExportCAsync(direct, directFiles.ExportPath, FreeformHelperViewModel.NotchExportFileType.Cv22),
            await ExportCAsync(owner, draftFiles.ExportPath, FreeformHelperViewModel.NotchExportFileType.Cv22));
    }

    [AvaloniaFact]
    public async Task ScoringApplyPreservesNumericalRowsAndBothFirmwareExportsWithoutRerunningDiagnosticsAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new NotchDataEditExportTestScope();
        using var scope = new SettingsDraftTestScope(await files.CreateAsync());
        var owner = scope.Owner;
        owner.EnableV21 = true;
        owner.LinkNotchThresholds = false;
        owner.NotchThresholdQ7 = 0m;
        owner.NotchThresholdPercent = 0m;
        var before = await owner.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(before);
        Assert.Contains(before.Table.Rows, static row => row.Version == NotchAlgorithmVersion.V21);
        Assert.Contains(before.Table.Rows, static row => row.Version == NotchAlgorithmVersion.V22);
        var v21 = await ExportCAsync(owner, files.ExportPath, FreeformHelperViewModel.NotchExportFileType.Cv21);
        var v22 = await ExportCAsync(owner, files.ExportPath, FreeformHelperViewModel.NotchExportFileType.Cv22);
        owner.EnableV21 = true;
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep4Result);
        var draft = owner.CreateSettingsWindowViewModel();
        draft.MappingWeightIou += 1m;

        draft.SaveCommand.Execute(null);

        Assert.False(owner.GetWorkflowStateSnapshot().HasStep4Result);
        var after = await owner.CreateSimulationWorkspaceSessionAsync(silent: true);
        Assert.NotNull(after);
        Assert.Equal(before.Table.Rows.Count, after.Table.Rows.Count);
        foreach (var (expected, actual) in before.Table.Rows.Zip(after.Table.Rows))
        {
            Assert.Equal((expected.Version, expected.IcIndex, expected.DiffIndex, expected.RegularPadIndex, expected.CadPadId),
                (actual.Version, actual.IcIndex, actual.DiffIndex, actual.RegularPadIndex, actual.CadPadId));
            Assert.Equal(expected.Values, actual.Values);
        }
        Assert.Equal(v21, await ExportCAsync(owner, files.ExportPath, FreeformHelperViewModel.NotchExportFileType.Cv21));
        Assert.Equal(v22, await ExportCAsync(owner, files.ExportPath, FreeformHelperViewModel.NotchExportFileType.Cv22));
    }

    private static async Task<string> ExportCAsync(
        FreeformHelperViewModel owner, string csvPath, FreeformHelperViewModel.NotchExportFileType type)
    {
        var path = Path.ChangeExtension(csvPath, ".c");
        File.Delete(path);
        owner.EnableV21 = true;
        owner.EnableV22 = true;
        owner.EnableV21 = type == FreeformHelperViewModel.NotchExportFileType.Cv21;
        owner.EnableV22 = type == FreeformHelperViewModel.NotchExportFileType.Cv22;
        owner.SelectedNotchExportFileTypeOption = owner.NotchExportFileTypeOptions.Single(option => option.Value == type);
        owner.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(path);
        await owner.ExportNotchCommand.ExecuteAsync(null);
        Assert.Equal(1.0, owner.NotchExportProgress);
        Assert.True(File.Exists(path), owner.StatusText);
        return await TestFiles.ReadContentAsync(path, TestContext.Current.CancellationToken);
    }

}
