// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ProjectWorkspaceFacadeCharacterizationTests
{
    [AvaloniaFact]
    public async Task QueryLoadThenUiEditShortcutSaveAndQueryExportUseOneSession()
    {
        using var files = new WorkspaceCompatibilityTestScope();
        var a = await files.SaveProjectAsync("a", replacement: false);
        var b = await files.SaveProjectAsync("b", replacement: true);
        var originalA = TestFiles.ReadContent(a);
        var vm = files.CreateViewModel();
        using var shell = new ShellViewModel(vm) { IsDevPageAvailable = false };
        var query = new RuntimeQueryUseCase(shell);
        var window = new MainWindow { Width = 1200, Height = 900, WindowState = WindowState.Normal };
        window.SetShellViewModel(shell);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var view = Assert.Single(window.GetVisualDescendants().OfType<FreeformHelperView>());
            await WorkspaceCompatibilityTestScope.QueryAsync(query, "load-project", ("path", a));
            await WorkspaceCompatibilityTestScope.QueryAsync(query, "load-project", ("path", b));
            Assert.Same(vm, view.DataContext);
            var cad = Assert.Single(vm.CadPads, static pad => pad.Layer == "B-right");
            vm.ApplyCanvasSelection([cad.Id], []);
            vm.DxfEditNewLayerName = "B-saved";
            vm.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);
            await vm.WaitForGridRebuildIdleAsync();
            vm.SetCadOutputFwDiffIndexOverride(cad.Id, 1);
            vm.MatchThreshold = 0.37m;
            files.AppStore.Save(new AppGeneralSettingsDocument());
            var beforeSettings = TestFiles.ReadContent(files.PathFor("app.json"));
            vm.GlobalFontSizePercent = 128m;
            // After a project load an app settings write waits for Save, even when one is asked for now.
            vm.PersistAppGeneralSettingsNow();
            Assert.Equal(beforeSettings, TestFiles.ReadContent(files.PathFor("app.json")));
            var savedPath = files.PathFor("saved-b.json");
            await SaveByShortcutAsync(window, vm, savedPath);
            var saved = JsonProjectStore.Load(savedPath);
            Assert.Equal(0.37, saved.Settings.Matching.MatchThreshold);
            Assert.Equal("B-saved", saved.DxfCadLayerOverrides[cad.Id]);
            Assert.Equal(1, saved.CadOutputFwDiffIndexOverrides[cad.Id]);
            Assert.Equal(128, Assert.IsType<AppGeneralSettingsDocument>(files.AppStore.TryLoad()).View.GlobalFontSizePercent);

            await WorkspaceCompatibilityTestScope.MatchAndDetectAsync(vm);
            await AssertQueriesDescribeTheSavedSessionAsync(vm, query, cad.Id);
            await AssertQueryExportKeepsTheExportChoicesAsync(vm, query, files.PathFor("b.csv"));
            Assert.Equal(originalA, TestFiles.ReadContent(a));
        }
        finally
        {
            vm.HasUnsavedChanges = false;
            window.Close();
        }
    }

    private static async Task SaveByShortcutAsync(MainWindow window, FreeformHelperViewModel vm, string savedPath)
    {
        var saveCalls = 0;
        var completedSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PickSaveProjectPathAsync = () =>
        {
            saveCalls++;
            return Task.FromResult<string?>(savedPath);
        };
        vm.ConfirmEmbedDxfAsync = () => Task.FromResult(false);
        vm.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(vm.HasUnsavedChanges) && !vm.HasUnsavedChanges)
            {
                completedSave.TrySetResult();
            }
        };

        var key = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.S, KeyModifiers = KeyModifiers.Control };
        window.RaiseEvent(key);
        Assert.True(key.Handled);
        await completedSave.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await HeadlessUiPump.FlushQueueAsync();
        Assert.Equal(1, saveCalls);
        Assert.False(vm.HasUnsavedChanges);
        // Read the toast first: it closes by itself after a few seconds.
        var toast = Assert.Single(window.GetVisualDescendants().OfType<NotificationCard>());
        Assert.Equal(NotificationType.Success, toast.NotificationType);
        Assert.Contains(toast.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == vm.StatusText);
    }

    private static async Task AssertQueriesDescribeTheSavedSessionAsync(
        FreeformHelperViewModel vm, RuntimeQueryUseCase query, int cadId)
    {
        var id = cadId.ToString(CultureInfo.InvariantCulture);
        var status = await WorkspaceCompatibilityTestScope.QueryAsync(query, "status");
        Assert.Equal(2, status.GetProperty("cadCount").GetInt32());
        Assert.Equal(4, status.GetProperty("regularCount").GetInt32());
        var pad = await WorkspaceCompatibilityTestScope.QueryAsync(query, "pad", ("cad-id", id));
        Assert.Equal(300, pad.GetProperty("cadPad").GetProperty("area").GetDouble());
        Assert.Equal(1, pad.GetProperty("cadPad").GetProperty("diffIndex").GetInt32());
        var notch = await WorkspaceCompatibilityTestScope.QueryAsync(query, "notch", ("cad-id", id));
        Assert.Equal(vm.BuildCadPadInspectorSnapshot(cadId)!.Cad!.Notch!.Stage3Area,
            notch.GetProperty("ratios").GetProperty("stage3Area").GetDouble());
    }

    private static async Task AssertQueryExportKeepsTheExportChoicesAsync(
        FreeformHelperViewModel vm, RuntimeQueryUseCase query, string output)
    {
        vm.PickSaveNotchPathAsync = static (_, _) => Task.FromResult<string?>(null);
        vm.OpenNotchExportSelectionAsync = static _ => Task.FromResult<NotchTable?>(null);
        var picker = vm.PickSaveNotchPathAsync;
        var selection = vm.OpenNotchExportSelectionAsync;
        // Not the format the query asks for, so keeping it shows that the query restored it.
        var option = Assert.Single(vm.NotchExportFileTypeOptions,
            static candidate => candidate.Value == FreeformHelperViewModel.NotchExportFileType.Cv22);
        vm.SelectedNotchExportFileTypeOption = option;
        await WorkspaceCompatibilityTestScope.QueryAsync(query, "export-notch", ("format", "csv"), ("path", output));
        Assert.Equal(2, NotchDataEditExportTestScope.Rows(TestFiles.ReadContent(output)).Length);
        Assert.Same(picker, vm.PickSaveNotchPathAsync);
        Assert.Same(selection, vm.OpenNotchExportSelectionAsync);
        Assert.Equal(option, vm.SelectedNotchExportFileTypeOption);
    }
}
