using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Nvt.Core.Avalonia.Panels;
using Nvt.Core.Progress;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ProjectLoadingInputTests
{
    [AvaloniaFact]
    public async Task LoadPickerAwait_BlocksCommandsAndRestoresReadyAfterCancellation()
    {
        var release = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new FreeformHelperViewModel { PickLoadProjectPathAsync = () => release.Task.WaitAsync(TestContext.Current.CancellationToken) };
        var load = vm.LoadProjectCommand.ExecuteAsync(null);
        try
        {
            Assert.Equal(ProjectSessionMode.LoadingProject, vm.SessionMode);
            Assert.False(vm.IsProjectEditingEnabled);
            Assert.False(vm.SaveProjectCommand.CanExecute(null));
            Assert.False(vm.LoadProjectCommand.CanExecute(null));
            Assert.False(vm.OpenDxfCommand.CanExecute(null));
        }
        finally
        {
            release.TrySetResult(null);
            await load.WaitAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(ProjectSessionMode.Ready, vm.SessionMode);
        Assert.True(vm.IsProjectEditingEnabled);
        Assert.True(vm.SaveProjectCommand.CanExecute(null));
        Assert.True(vm.LoadProjectCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task FailedProjectLoad_RestoresReadyAndCommandAvailability()
    {
        var path = TestFiles.NewTempFilePath("loading-invalid-", ".json");
        try
        {
            await TestFiles.WriteTextAsync(path, "{", TestContext.Current.CancellationToken);
            var vm = new FreeformHelperViewModel();
            var result = await vm.LoadProjectFromPathAsync(path);
            Assert.False(result.IsLoaded);
            Assert.Equal("LOAD_FAILED", result.Code);
            Assert.Equal(ProjectSessionMode.Ready, vm.SessionMode);
            Assert.True(vm.IsProjectEditingEnabled);
            Assert.True(vm.SaveProjectCommand.CanExecute(null));
            Assert.True(vm.LoadProjectCommand.CanExecute(null));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task ProjectLoadFromPath_WhenThePathIsNotValid_ReturnsInvalidArguments()
    {
        var vm = new FreeformHelperViewModel();

        var result = await vm.LoadProjectFromPathAsync("project\0.json");

        Assert.False(result.IsLoaded);
        Assert.Equal("INVALID_ARGUMENTS", result.Code);
        Assert.Contains("Invalid project path", result.Message, StringComparison.Ordinal);
        Assert.Equal(ProjectSessionMode.Ready, vm.SessionMode);
    }

    private static async Task<CheckBox> OpenImportEditorAsync(FreeformHelperView view)
    {
        Assert.IsType<LeftPanelRail>(view.FindControl<LeftPanelRail>("LeftRail")).FindControl<Button>("ExpandButton")!
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Single(view.GetVisualDescendants().OfType<CollapsiblePanel>(), static panel => panel.Title == "Import & DXF check")
            .SetCurrentValue(CollapsiblePanel.IsExpandedProperty, true);
        await HeadlessUiPump.FlushQueueAsync();
        return view.GetVisualDescendants().OfType<CheckBox>().Single(static c => Equals(c.Content, "Only closed polylines"));
    }

    [AvaloniaFact]
    public async Task ProjectLoad_BlocksEditingAtFrameAwaitAndRestoresItAfterCompletion()
    {
        var path = TestFiles.NewTempFilePath("loading-input-", ".json");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new FreeformHelperViewModel();
        var commandStates = new List<bool>();
        vm.OpenDxfCommand.CanExecuteChanged += (_, _) => commandStates.Add(vm.OpenDxfCommand.CanExecute(null));
        FreeformHelperViewModelPrivateAccess.CadLoadOverlayScope(vm) = new LoadingScopeCoordinator(() =>
        {
            entered.TrySetResult();
            return release.Task.WaitAsync(TestContext.Current.CancellationToken);
        }, TimeSpan.Zero);
        var view = new FreeformHelperView { DataContext = vm };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        Task? load = null;
        var saveCount = 0;
        try
        {
            await new JsonProjectStore().SaveAsync(path, new ProjectFile(), CancellationToken.None);
            window.Show();
            var editor = await OpenImportEditorAsync(view);
            Assert.True(editor.Focus());
            FreeformHelperViewPrivateAccess.OpenSettingsWindowCore(view, null, "test");
            var settingsWindow = Assert.IsType<SettingsWindow>(FreeformHelperViewPrivateAccess.SettingsWindow(view));
            vm.PickLoadProjectPathAsync = () => Task.FromResult<string?>(path);
            vm.PickSaveProjectPathAsync = () =>
            {
                saveCount++;
                return Task.FromResult<string?>(null);
            };
            var unsavedBeforeLoad = vm.HasUnsavedChanges;
            load = vm.LoadProjectCommand.ExecuteAsync(null);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Equal(ProjectSessionMode.LoadingProject, vm.SessionMode);
            Assert.False(view.IsEnabled);
            Assert.False(editor.IsEffectivelyEnabled);
            Assert.False(settingsWindow.IsEnabled);
            Assert.Contains(false, commandStates);
            var draft = Assert.IsType<SettingsWindowViewModel>(settingsWindow.DataContext);
            Assert.False(draft.SaveCommand.CanExecute(null));
            var value = vm.ImportOnlyClosedPolylines;
            draft.ImportOnlyClosedPolylines = !value;
            vm.ApplySettingsWindowDraft(draft);
            SendInputWhileLoading(window, view, editor);
            AssertEveryCommandDisabled(vm);

            await vm.SaveProjectCommand.ExecuteAsync(null);
            await vm.LoadProjectCommand.ExecuteAsync(null);
            Assert.Equal(0, saveCount);
            Assert.Equal(value, vm.ImportOnlyClosedPolylines);
            Assert.False(vm.CanUndo);
            Assert.Equal(unsavedBeforeLoad, vm.HasUnsavedChanges);

            release.SetResult();
            await load;
            Assert.False(vm.HasUnsavedChanges);
            AssertEditingRestored(vm, view, window, editor, settingsWindow, draft, commandStates, value);
        }
        finally
        {
            release.TrySetResult();
            if (load is not null) await load;
            window.Close();
            File.Delete(path);
        }
    }

    [AvaloniaTheory]
    [InlineData("Expand")]
    [InlineData("Dxf")]
    [InlineData("Layers")]
    [InlineData("Edits")]
    public async Task ProjectLoad_BlocksRailNavigationAtFrameAwaitAndRestoresItAfterCompletionAsync(string item)
    {
        var path = TestFiles.NewTempFilePath("loading-rail-", ".json");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new FreeformHelperViewModel();
        FreeformHelperViewModelPrivateAccess.CadLoadOverlayScope(vm) = new LoadingScopeCoordinator(() =>
        {
            entered.TrySetResult();
            return release.Task.WaitAsync(TestContext.Current.CancellationToken);
        }, TimeSpan.Zero);
        var view = new FreeformHelperView { DataContext = vm };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        Task? load = null;
        try
        {
            await new JsonProjectStore().SaveAsync(path, new ProjectFile(), CancellationToken.None);
            window.Show();
            var editor = await OpenImportEditorAsync(view);
            var panel = Assert.IsType<Border>(view.FindControl<Border>("LeftPanel"));
            Assert.Single(panel.GetVisualDescendants().OfType<Button>(), static button => button.Classes.Contains("panelChromeToggle"))
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            HeadlessUiPump.Drain(window);
            var rail = Assert.IsType<LeftPanelRail>(view.FindControl<LeftPanelRail>("LeftRail"));
            var button = Assert.Single(rail.GetVisualDescendants().OfType<Button>(), button => Equals(button.Tag, item));
            var sections = panel.GetVisualDescendants().OfType<CollapsiblePanel>().ToArray();
            var expanded = sections.Select(static section => section.IsExpanded).ToArray();
            Assert.True(button.Focus());
            var unsavedBeforeLoad = vm.HasUnsavedChanges;
            load = vm.LoadProjectFromPathAsync(path);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.False(rail.IsEffectivelyEnabled);
            Assert.False(button.Focus());
            ClickRailWithPointer(window, button);
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            HeadlessUiPump.Drain(window);
            Assert.False(panel.IsVisible);
            Assert.True(rail.IsEffectivelyVisible);
            Assert.Equal(expanded, sections.Select(static section => section.IsExpanded));
            Assert.False(editor.IsFocused);
            Assert.DoesNotContain(panel.GetVisualDescendants().OfType<InputElement>(), static control => control.IsFocused);
            Assert.Equal(unsavedBeforeLoad, vm.HasUnsavedChanges);

            release.SetResult();
            await load;
            Assert.False(vm.HasUnsavedChanges);
            Assert.True(rail.IsEffectivelyEnabled);
            ClickRailWithPointer(window, button);
            HeadlessUiPump.Drain(window);
            Assert.True(panel.IsVisible);
        }
        finally
        {
            release.TrySetResult();
            if (load is not null) await load;
            window.Close();
            File.Delete(path);
        }
    }

    private static void ClickRailWithPointer(Window window, Button button)
    {
        var point = button.TranslatePoint(new Rect(button.Bounds.Size).Center, window);
        Assert.NotNull(point);
        window.MouseMove(point.Value);
        window.MouseDown(point.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
    }

    private static void SendInputWhileLoading(Window window, FreeformHelperView view, CheckBox editor)
    {
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        var point = editor.TranslatePoint(new Avalonia.Rect(editor.Bounds.Size).Center, window);
        Assert.NotNull(point);
        window.MouseDown(point.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
        window.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.S, "s");
        window.KeyRelease(Key.S, RawInputModifiers.Control, PhysicalKey.S, "s");
        var canvas = view.GetVisualDescendants().OfType<FreeformHelper.UI.Controls.PadCanvas>().Single();
        var selected = Assert.IsType<HashSet<int>>(PadCanvasPrivateAccess.SelectedCadIds(canvas));
        selected.Add(17);
        window.KeyPress(Key.A, RawInputModifiers.Control, PhysicalKey.A, "a");
        window.KeyRelease(Key.A, RawInputModifiers.Control, PhysicalKey.A, "a");
        Assert.Contains(17, selected);
    }

    private static void AssertEveryCommandDisabled(FreeformHelperViewModel vm)
    {
        foreach (var property in typeof(FreeformHelperViewModel).GetProperties()
                     .Where(p => typeof(IRelayCommand).IsAssignableFrom(p.PropertyType)))
        {
            var command = Assert.IsAssignableFrom<IRelayCommand>(property.GetValue(vm));
            Assert.False(command.CanExecute(null), property.Name);
        }
    }

    private static void AssertEditingRestored(
        FreeformHelperViewModel vm,
        FreeformHelperView view,
        Window window,
        CheckBox editor,
        SettingsWindow settingsWindow,
        SettingsWindowViewModel draft,
        List<bool> commandStates,
        bool value)
    {
        Assert.Equal(ProjectSessionMode.Ready, vm.SessionMode);
        Assert.True(view.IsEnabled);
        Assert.True(settingsWindow.IsEnabled);
        Assert.True(draft.SaveCommand.CanExecute(null));
        Assert.Contains(true, commandStates);
        settingsWindow.Close();
        window.Activate();
        Assert.True(editor.IsEffectivelyEnabled);
        Assert.True(vm.SaveProjectCommand.CanExecute(null));
        Assert.True(vm.LoadProjectCommand.CanExecute(null));
        Assert.True(editor.Focus());
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        Assert.NotEqual(value, vm.ImportOnlyClosedPolylines);
        Assert.True(vm.CanUndo);
        Assert.True(vm.HasUnsavedChanges);
    }
}
