// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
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
        direct.EnableV21 = true;
        direct.LinkNotchThresholds = false;
        direct.NotchThresholdQ7 = 0m;
        direct.NotchThresholdPercent = 0m;
        direct.NullValue = 42m;
        direct.TargetCoverageCapPercent = 150m;
        var draft = owner.CreateSettingsWindowViewModel();
        draft.EnableV21 = true;
        draft.LinkNotchThresholds = false;
        draft.NotchThresholdQ7 = 0m;
        draft.NotchThresholdPercent = 0m;
        draft.NullValue = 42m;
        draft.TargetCoverageCapPercent = 150m;
        draft.SaveCommand.Execute(null);

        await NotchDataEditExportTestScope.RunStepsAsync(direct);
        await NotchDataEditExportTestScope.RunStepsAsync(owner);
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

    private static async Task<string> ExportCAsync(
        FreeformHelperViewModel owner, string csvPath, FreeformHelperViewModel.NotchExportFileType type)
    {
        var path = Path.ChangeExtension(csvPath, ".c");
        File.Delete(path);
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
