// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Locks the order in which the Step 3 and Step 5 clear commands publish their effects.</summary>
[Collection("HeadlessUiSerial")]
public sealed class NotchClearOrderCharacterizationTests
{
    [AvaloniaFact]
    public async Task ClearStep3NotifiesTheSimulationSourceBeforeItDropsThePreviewAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await PrepareExportAsync(project);
        Assert.NotEmpty(vm.NotchCanvasPreviewItems);
        var effects = new List<string>();
        vm.SimulationWorkspaceSourceChanged += (_, _) => effects.Add($"source:{vm.NotchCanvasPreviewItems.Count > 0}");
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(vm.NotchCanvasPreviewItems))
            {
                effects.Add($"preview:{vm.NotchCanvasPreviewItems.Count > 0}");
            }
        };

        vm.ClearStep3ResultCommand.Execute(null);

        Assert.Equal(["source:True", "preview:False"], effects.Take(2));
    }

    [AvaloniaFact]
    public async Task ClearStep5DropsTheTableAfterTheSummaryAndResetsProgressLastAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await PrepareExportAsync(project);
        Assert.NotNull(vm.NotchCacheForTests.LastGeneratedTable);
        vm.NotchValidationSummaryText = "seeded";
        vm.IsNotchExporting = true;
        vm.NotchExportProgress = 0.5;
        vm.NotchExportProgressText = "seeded";
        string[] watched =
        [
            nameof(vm.NotchExportSummary), nameof(vm.NotchValidationSummaryText), nameof(vm.NotchExportProgress),
            nameof(vm.NotchExportProgressText), nameof(vm.IsNotchExporting),
        ];
        var effects = new List<string>();
        vm.PropertyChanged += (_, args) =>
        {
            if (watched.Contains(args.PropertyName))
            {
                effects.Add($"{args.PropertyName}:{vm.NotchCacheForTests.LastGeneratedTable is not null}");
            }
        };

        vm.ClearStep5ResultCommand.Execute(null);

        Assert.Equal(
            [
                "NotchExportSummary:True", "NotchValidationSummaryText:False", "NotchExportProgress:False",
                "NotchExportProgressText:False", "IsNotchExporting:False",
            ],
            effects.Take(5));
        Assert.Equal("Notch export: not run.", vm.NotchExportSummary);
        Assert.Equal("Idle.", vm.NotchExportProgressText);
        Assert.Equal(0.0, vm.NotchExportProgress);
        Assert.False(vm.IsNotchExporting);
    }

    private static async Task<FreeformHelperViewModel> PrepareExportAsync(SyntheticWorkflowProjectScope project)
    {
        var vm = await project.LoadAsync();
        await vm.MatchCommand.ExecuteAsync(null);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        var cad = Assert.Single(vm.CadPads, static pad => pad.Layer == "signal-a");
        var regular = Assert.Single(vm.RegularPads, pad => pad.MatchedCadPadId == cad.Id);
        vm.ApplyCanvasSelection([], [regular.Index]);
        vm.SetFreeformXCommand.Execute(null);
        vm.EnableToFull = true;
        vm.ShowNotchCanvasPreview = true;
        vm.ApplyCanvasSelection([cad.Id], []);
        Assert.True((await vm.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview)).IsReady);
        vm.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(project.PathFor("notch.csv"));
        await vm.ExportNotchCommand.ExecuteAsync(null);
        return vm;
    }
}
