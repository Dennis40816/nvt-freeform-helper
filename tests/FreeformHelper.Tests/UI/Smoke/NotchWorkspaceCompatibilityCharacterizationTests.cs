// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchWorkspaceCompatibilityCharacterizationTests
{
    [AvaloniaFact]
    public async Task ReloadReconnectsMountedReadersToCurrentResults()
    {
        using var files = new WorkspaceCompatibilityTestScope();
        var a = await files.SaveProjectAsync("a", replacement: false, preview: true);
        var b = await files.SaveProjectAsync("b", replacement: true, preview: true);
        var vm = files.CreateViewModel();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = false };
        var query = new RuntimeQueryUseCase(shell);
        var view = new FreeformHelperView { DataContext = vm };
        var window = new Window { Content = view, Width = 1200, Height = 900 };
        try
        {
            window.Show();
            await WorkspaceCompatibilityTestScope.LoadAsync(vm, a);
            await WorkspaceCompatibilityTestScope.MatchAndDetectAsync(vm);
            var tableA = await ExportAsync(vm, files.PathFor("a.csv"));
            var regularA = vm.RegularPads[0];
            vm.NotchValidationRegularPadId = regularA.RegularPadId;
            vm.AnalyzeNotchValidationCommand.Execute(null);
            Assert.NotEmpty(vm.NotchValidationItems);
            vm.ApplyCanvasSelection([Assert.Single(vm.CadPads).Id], []);
            await WorkspaceCompatibilityTestScope.QueryAsync(query, "run-step", ("step", "3"));
            await HeadlessUiPump.FlushQueueAsync();
            var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("PadCanvas"));
            Assert.NotEmpty(canvas.NotchCanvasPreviewItems!);
            Assert.Single(tableA.Rows);

            await WorkspaceCompatibilityTestScope.LoadAsync(vm, b);
            Assert.Empty(canvas.NotchCanvasPreviewItems!);
            Assert.Empty(vm.NotchValidationItems);
            Assert.Equal("Notch export: not run.", vm.NotchExportSummary);
            await WorkspaceCompatibilityTestScope.MatchAndDetectAsync(vm);
            var cad = Assert.Single(vm.CadPads, static pad => pad.Layer == "B-right");
            vm.ApplyCanvasSelection([cad.Id], []);
            await WorkspaceCompatibilityTestScope.QueryAsync(query, "run-step", ("step", "3"));
            await HeadlessUiPump.FlushQueueAsync();
            var preview = Assert.Single(canvas.NotchCanvasPreviewItems!);
            Assert.Equal(cad.Id, preview.CadPadId);
            var notch = await WorkspaceCompatibilityTestScope.QueryAsync(query, "notch",
                ("cad-id", cad.Id.ToString(CultureInfo.InvariantCulture)));
            NotchDetailViewModel? opened = null;
            vm.OpenNotchDetailAsync = detail =>
            {
                opened = detail;
                return Task.CompletedTask;
            };
            await vm.ShowNotchDetailCommand.ExecuteAsync(null);
            var detail = Assert.IsType<NotchDetailViewModel>(opened);
            Assert.Equal(96, detail.CadPad.Area);
            Assert.Equal(cad.Bounds, detail.CadPad.Bounds);
            Assert.Equal(detail.ToFullRatioText,
                notch.GetProperty("ratios").GetProperty("display").GetProperty("toFullRatioText").GetString());
            Assert.Equal(preview.ToFullRatio, notch.GetProperty("ratios").GetProperty("toFullRatio").GetDouble());

            var accepted = await ExportAsync(vm, files.PathFor("b.csv"));
            Assert.Equal(2, accepted.Rows.Count);
            Assert.Equal(vm.CadPads.Select(static pad => pad.Id).Order(), accepted.Rows.Select(static row => row.CadPadId!.Value).Order());
            var acceptedRow = Assert.Single(accepted.Rows, row => row.CadPadId == cad.Id);
            var regular = Assert.Single(vm.RegularPads, pad => pad.RegularPadId == acceptedRow.RegularPadIndex);
            vm.NotchValidationRegularPadId = regular.RegularPadId;
            vm.AnalyzeNotchValidationCommand.Execute(null);
            Assert.True(vm.TryGetNotchValidationReportForRegularPad(regular.RegularPadId,
                out var report, out _, out _, out var failure), failure);
            Assert.NotEmpty(report.DirectRows);
            Assert.All(report.DirectRows, row => Assert.Contains(row.Row, accepted.Rows));
            var validation = await WorkspaceCompatibilityTestScope.QueryAsync(query, "notch-validation",
                ("regular-id", regular.RegularPadId.ToString(CultureInfo.InvariantCulture)));
            Assert.Equal(vm.NotchValidationDirectCount, validation.GetProperty("summary").GetProperty("directRowCount").GetInt32());
            var directRows = validation.GetProperty("rows").GetProperty("direct").EnumerateArray().ToArray();
            Assert.NotEmpty(directRows);
            Assert.All(directRows, row => Assert.Equal(cad.Id, row.GetProperty("cadPadId").GetInt32()));
            Assert.Contains(view.GetVisualDescendants().OfType<SelectableTextBlock>(), text => text.Text == vm.NotchExportSummary);
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task<NotchTable> ExportAsync(FreeformHelperViewModel vm, string path)
    {
        NotchTable? accepted = null;
        vm.SelectedNotchExportFileTypeOption = Assert.Single(vm.NotchExportFileTypeOptions,
            static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Csv);
        vm.OpenNotchExportSelectionAsync = selection =>
        {
            accepted = selection.BuildSelectedTable();
            return Task.FromResult<NotchTable?>(accepted);
        };
        vm.PickSaveNotchPathAsync = (_, _) => Task.FromResult<string?>(path);
        await vm.ExportNotchCommand.ExecuteAsync(null);
        Assert.True(File.Exists(path), vm.StatusText);
        var table = Assert.IsType<NotchTable>(accepted);
        var csvRows = NotchDataEditExportTestScope.Rows(TestFiles.ReadContent(path));
        Assert.Equal(table.Rows.Count, csvRows.Length);
        Assert.Equal(table.Rows.OrderBy(static row => row.DiffIndex)
                .Select(static row => (row.IcIndex, row.DiffIndex, row.RegularPadIndex, row.CadPadId)),
            csvRows.Select(static row => (
                int.Parse(row[3], CultureInfo.InvariantCulture), int.Parse(row[5], CultureInfo.InvariantCulture),
                int.Parse(row[6], CultureInfo.InvariantCulture), (int?)int.Parse(row[7], CultureInfo.InvariantCulture))));
        return table;
    }
}
