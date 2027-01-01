// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>
/// Pins the canvas shortcut keys and the placement of the inline value editor of the simulation workspace view.
/// </summary>
[Collection("HeadlessUiSerial")]
public sealed class SimulationWorkspaceViewInteractionTests
{
    private const double Gap = 20.0;
    private const double Tolerance = 0.5;
    private static readonly int[] _diffIndices = [10, 11];

    [AvaloniaFact]
    public async Task PlaybackUpdatesTheOpenTipWithoutMovingThePointerAsync()
    {
        var vm = CreateWorkspace(static col => col);
        var path = SimulationWorkspaceTestData.WriteTwoFrameCsv();
        vm.PickOpenDiffCsvPathsAsync = () => Task.FromResult<IReadOnlyList<string>>([path]);
        await vm.ImportCsvCommand.ExecuteAsync(null);
        vm.IsPlaybackLoopEnabled = false;
        var view = new SimulationWorkspaceView { DataContext = vm };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("SimulationPadCanvas"));
            var center = canvas.WorldToScreen(vm.RegularPads[0].Centroid);
            window.MouseMove(Assert.IsType<Point>(canvas.TranslatePoint(center, window)));
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(ToolTip.GetIsOpen(canvas));
            Assert.Contains("Before 100", HeadlessViews.TipText(canvas), StringComparison.Ordinal);

            vm.TogglePlaybackCommand.Execute(null);
            await HeadlessUiPump.WaitUntilAsync(() => !vm.IsPlaybackRunning, "Playback did not stop at the last frame.");

            Assert.Equal(1, vm.SelectedFrameSliderIndex);
            Assert.True(ToolTip.GetIsOpen(canvas));
            Assert.Contains("Before 200", HeadlessViews.TipText(canvas), StringComparison.Ordinal);
            var tip = Assert.IsAssignableFrom<Control>(ToolTip.GetTip(canvas));
            Assert.True(tip.IsAttachedToVisualTree());
            Assert.Equal(vm.BuildHoverTipText(vm.RegularPads[0].RegularPadId), HeadlessViews.TipText(canvas));

            ToolTip.SetIsOpen(canvas, false);
            vm.PreviousFrameCommand.Execute(null);
            Assert.False(ToolTip.GetIsOpen(canvas));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SelectionCountStartsUnsetAndTracksDistinctCanvasMembershipAsync()
    {
        var vm = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = vm };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var text = Assert.IsType<TextBlock>(view.FindControl<TextBlock>("SimulationSelectionCount"));
            var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("SimulationPadCanvas"));
            Assert.Null(text.Text);

            canvas.SetSelection([], [1, 0, 1]);

            Assert.Equal("Selected pads: 2; inspecting the first regular pad.", text.Text);
            Assert.Equal(0, vm.SelectedRegularPadId);
            canvas.ClearSelection();
            Assert.Equal(string.Empty, text.Text);
            Assert.False(vm.HasSelectedRegular);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SourceChangeKeepsCountFromLastCanvasNotificationAsync()
    {
        var vm = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = vm };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("SimulationPadCanvas"));
            var text = Assert.IsType<TextBlock>(view.FindControl<TextBlock>("SimulationSelectionCount"));
            canvas.SetSelection([], [1, 0]);
            var changes = 0;
            canvas.SelectionChanged += (_, _) => changes++;

            vm.SelectedInputSourceOption = vm.SourceOptions.Single(static option => option.Value == SimulationInputSourceMode.Copper);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(vm.IsCopperSource);
            Assert.Equal("Selected pads: 2; inspecting the first regular pad.", text.Text);
            Assert.Equal(0, vm.SelectedRegularPadId);
            Assert.Equal(0, changes);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task AreaChangeClearsExcludedInspectorButKeepsLastCanvasCountAsync()
    {
        var vm = CreateWorkspace(static col => col);
        var view = new SimulationWorkspaceView { DataContext = vm };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("SimulationPadCanvas"));
            var text = Assert.IsType<TextBlock>(view.FindControl<TextBlock>("SimulationSelectionCount"));
            canvas.SetSelection([], [1, 0]);
            var changes = 0;
            canvas.SelectionChanged += (_, _) => changes++;

            vm.SelectedAreaOption = vm.AreaOptions.Single(static option => option.IcIndex == 1);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.False(vm.HasSelectedRegular);
            Assert.Equal(-1, vm.SelectedRegularPadId);
            Assert.Equal("Selected pads: 2; inspecting the first regular pad.", text.Text);
            Assert.Equal(0, changes);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SelectionCountBelongsToTheViewAndNotToTheWorkspaceAsync()
    {
        var vm = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = vm };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("SimulationPadCanvas"));
            var text = Assert.IsType<TextBlock>(view.FindControl<TextBlock>("SimulationSelectionCount"));
            canvas.SetSelection([], [1, 0]);

            view.DataContext = CreateWorkspace();
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal("Selected pads: 2; inspecting the first regular pad.", text.Text);

            var rebuilt = new SimulationWorkspaceView { DataContext = vm };
            window.Content = rebuilt;
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Null(Assert.IsType<TextBlock>(rebuilt.FindControl<TextBlock>("SimulationSelectionCount")).Text);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(Key.B, NotchApplySimulationCanvasViewMode.Before)]
    [InlineData(Key.A, NotchApplySimulationCanvasViewMode.After)]
    [InlineData(Key.D, NotchApplySimulationCanvasViewMode.Delta)]
    [InlineData(Key.C, NotchApplySimulationCanvasViewMode.ChangedOnly)]
    public async Task CanvasLetterKeysSelectTheMatchingViewModeAsync(Key key, NotchApplySimulationCanvasViewMode expected)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = viewModel };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            // Start from a mode other than the expected one so that the key press has to change it.
            viewModel.SetCanvasViewMode(expected == NotchApplySimulationCanvasViewMode.Before
                ? NotchApplySimulationCanvasViewMode.After
                : NotchApplySimulationCanvasViewMode.Before);

            var handled = PressKey(view, key);

            Assert.True(handled);
            Assert.Equal(expected, viewModel.SelectedCanvasViewMode);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task CanvasVKeyTogglesBetweenBeforeAndAfterAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = viewModel };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            viewModel.SetCanvasViewMode(NotchApplySimulationCanvasViewMode.Before);

            Assert.True(PressKey(view, Key.V));
            Assert.Equal(NotchApplySimulationCanvasViewMode.After, viewModel.SelectedCanvasViewMode);
            Assert.True(PressKey(view, Key.V));
            Assert.Equal(NotchApplySimulationCanvasViewMode.Before, viewModel.SelectedCanvasViewMode);

            viewModel.SetCanvasViewMode(NotchApplySimulationCanvasViewMode.Delta);
            Assert.True(PressKey(view, Key.V));
            Assert.Equal(NotchApplySimulationCanvasViewMode.Before, viewModel.SelectedCanvasViewMode);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task OtherKeysLeaveTheViewModeAndTheEventUnhandledAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = viewModel };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            viewModel.SetCanvasViewMode(NotchApplySimulationCanvasViewMode.Delta);

            Assert.False(PressKey(view, Key.X));
            Assert.Equal(NotchApplySimulationCanvasViewMode.Delta, viewModel.SelectedCanvasViewMode);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task InlineEditActionAndCardStayInsideTheCanvasWithAGapAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = viewModel };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            viewModel.SelectRegularPad(0);
            await HeadlessUiPump.FlushQueueAsync();

            var editAction = Assert.IsType<Button>(view.FindControl<Button>("SimulationInlineEditAction"));
            Assert.True(editAction.IsVisible);
            AssertInsideCanvasWithGap(view, editAction);

            editAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiPump.FlushQueueAsync();

            var card = Assert.IsType<Border>(view.FindControl<Border>("SimulationInlineEditorCard"));
            Assert.True(card.IsVisible);
            Assert.False(editAction.IsVisible);
            AssertInsideCanvasWithGap(view, card);

            var close = Assert.Single(card.GetVisualDescendants().OfType<Button>(),
                static button => ToolTip.GetTip(button) is TextBlock { Text: "Close manual editor" });
            close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiPump.FlushQueueAsync();

            Assert.False(card.IsVisible);
            Assert.True(editAction.IsVisible);
            AssertInsideCanvasWithGap(view, editAction);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ReattachedEditorUpdatesCurrentWorkspaceAndReturnsFocusToCanvasAsync()
    {
        var original = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = original };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            original.SelectRegularPad(0);
            await HeadlessUiPump.FlushQueueAsync();
            var editAction = Assert.IsType<Button>(view.FindControl<Button>("SimulationInlineEditAction"));
            editAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiPump.FlushQueueAsync();
            var originalValue = original.SelectedManualValue;

            window.Content = null;
            await HeadlessUiPump.FlushQueueAsync();
            var current = CreateWorkspace();
            view.DataContext = current;
            window.Content = view;
            await HeadlessUiPump.FlushQueueAsync();
            var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("SimulationPadCanvas"));
            canvas.SetSelection([], [1]);
            await HeadlessUiPump.FlushQueueAsync();
            var card = Assert.IsType<Border>(view.FindControl<Border>("SimulationInlineEditorCard"));
            Assert.False(card.IsVisible);
            Assert.True(editAction.IsEffectivelyVisible);

            editAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(card.IsEffectivelyVisible);
            AssertInsideCanvasWithGap(view, card);
            var input = Assert.IsType<NumberScrubber>(view.FindControl<NumberScrubber>("SimulationInlineEditorValueInput"));
            input.Value = 42m;
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal(42d, current.SelectedManualValue);
            Assert.Equal(originalValue, original.SelectedManualValue);

            var close = Assert.Single(card.GetVisualDescendants().OfType<Button>(),
                static button => ToolTip.GetTip(button) is TextBlock { Text: "Close manual editor" });
            close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(card.IsVisible);
            Assert.True(editAction.IsEffectivelyVisible);
            Assert.True(canvas.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(-1, SimulationInputSourceMode.Manual)]
    [InlineData(999, SimulationInputSourceMode.Manual)]
    [InlineData(0, SimulationInputSourceMode.Csv)]
    [InlineData(0, SimulationInputSourceMode.Copper)]
    public async Task InlineEditorHidesWhenSelectionOrSourceCannotBeEditedAsync(int regularPadId, SimulationInputSourceMode sourceMode)
    {
        var viewModel = CreateWorkspace();
        var view = new SimulationWorkspaceView { DataContext = viewModel };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            viewModel.SelectRegularPad(0);
            await HeadlessUiPump.FlushQueueAsync();
            var overlay = Assert.IsType<Canvas>(view.FindControl<Canvas>("SimulationInlineEditorOverlay"));
            var card = Assert.IsType<Border>(view.FindControl<Border>("SimulationInlineEditorCard"));
            var editAction = Assert.IsType<Button>(view.FindControl<Button>("SimulationInlineEditAction"));
            editAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(card.IsEffectivelyVisible);

            viewModel.SelectedRegularPadId = regularPadId;
            viewModel.SelectedInputSourceOption = viewModel.SourceOptions.Single(option => option.Value == sourceMode);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.False(overlay.IsEffectivelyVisible);
            Assert.False(card.IsEffectivelyVisible);
            Assert.False(editAction.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
        }
    }

    private static bool PressKey(SimulationWorkspaceView view, Key key)
    {
        var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("SimulationPadCanvas"));
        var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key };
        canvas.RaiseEvent(args);
        return args.Handled;
    }

    private static void AssertInsideCanvasWithGap(SimulationWorkspaceView view, Control editor)
    {
        var overlay = Assert.IsType<Canvas>(view.FindControl<Canvas>("SimulationInlineEditorOverlay"));
        var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("SimulationPadCanvas"));
        var origin = canvas.TranslatePoint(new Point(0, 0), overlay);
        Assert.NotNull(origin);
        var canvasRect = new Rect(origin.Value, canvas.Bounds.Size);
        var left = Canvas.GetLeft(editor);
        var top = Canvas.GetTop(editor);
        var size = editor.DesiredSize;

        Assert.True(left >= canvasRect.Left + Gap - Tolerance, $"left {left} is closer than the gap to {canvasRect.Left}.");
        Assert.True(top >= canvasRect.Top + Gap - Tolerance, $"top {top} is closer than the gap to {canvasRect.Top}.");
        Assert.True(left + size.Width <= canvasRect.Right - Gap + Tolerance,
            $"right edge {left + size.Width} is closer than the gap to {canvasRect.Right}.");
        Assert.True(top + size.Height <= canvasRect.Bottom - Gap + Tolerance,
            $"bottom edge {top + size.Height} is closer than the gap to {canvasRect.Bottom}.");
    }

    private static Window CreateWindow(Control content) => new() { Content = content, Width = 1400, Height = 1000 };

    private static SimulationWorkspaceViewModel CreateWorkspace(Func<int, int>? icIndexSelector = null)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid(_diffIndices, icIndexSelector: icIndexSelector);
        return SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateCopperSession(
            grid, SimulationWorkspaceTestData.CreateSampleTable(), sourceRevision: 0));
    }
}
