// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Nvt.Core.Avalonia.Icons;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LeftDxfLayerSearchTests
{
    private static readonly string[] _layerMenuHeaders = ["Use as reference layer", "Rename", "Show only this layer"];

    private static void RightClick(Window window, Point point)
    {
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Right);
        window.MouseUp(point, MouseButton.Right);
    }

    [AvaloniaFact]
    public async Task TypingFiltersAndHighlightsWithoutChangingLayerSelectionAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var selection = vm.LayerToggles.Select(static layer => (layer.Name, layer.IsSelected)).ToArray();

            SearchBox(view).Focus();
            window.KeyTextInput("ALP");
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(Row(view, "alpha").IsEffectivelyVisible);
            Assert.False(Row(view, "beta").IsVisible);
            var highlight = Assert.Single(Row(view, "alpha").GetVisualDescendants().OfType<HighlightedTextBlock>());
            var range = Assert.Single(highlight.Ranges);
            Assert.Equal((0, 3), (range.Start, range.Length));
            Assert.False(Hint(view).IsVisible);
            Assert.Equal(selection, vm.LayerToggles.Select(static layer => (layer.Name, layer.IsSelected)).ToArray());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task NoMatchShowsTheHintAndTheClearButtonRestoresEveryLayerAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(Hint(view).IsVisible);

            SearchBox(view).Text = "missing-layer";
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(Hint(view).IsVisible);
            Assert.False(Row(view, "alpha").IsVisible);
            Assert.False(Row(view, "beta").IsVisible);

            var clear = Search(view).FindControl<Button>("ClearSearchButton")!;
            clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal(string.Empty, SearchBox(view).Text);
            Assert.False(Hint(view).IsVisible);
            Assert.True(Row(view, "alpha").IsVisible);
            Assert.True(Row(view, "beta").IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task EscapeInTheSearchBoxClearsTheQueryAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            SearchBox(view).Focus();
            window.KeyTextInput("beta");
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(Row(view, "alpha").IsVisible);

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal(string.Empty, SearchBox(view).Text);
            Assert.True(Row(view, "alpha").IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task LayerMenu_AssignsTheSettingsSourceAndCanShowOnlyThatLayer()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var eye = Row(view, "beta");
            eye.Focus();
            var button = Assert.Single(view.GetVisualDescendants().OfType<Button>(),
                item => item.DataContext == eye.DataContext && item.Flyout is MenuFlyout);
            var menu = Assert.IsType<MenuFlyout>(button.Flyout);
            menu.ShowAt(button);
            await HeadlessUiPump.FlushQueueAsync();
            var assign = Assert.IsType<MenuItem>(menu.Items[0]);
            assign.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await vm.WaitForGridRebuildIdleAsync();

            Assert.True(vm.IsDxfLayerRegularSource);
            Assert.Equal("beta", vm.SelectedRegularSourceLayerOption.Name);
            menu.Hide();
            eye.Focus();
            menu.ShowAt(button);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(assign.IsChecked);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == "Reference" && text.DataContext == eye.DataContext);
            assign.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await vm.WaitForGridRebuildIdleAsync();
            Assert.True(assign.IsChecked);

            var solo = Assert.Single(menu.Items.OfType<MenuItem>(), item => Equals(item.Header, "Show only this layer"));
            solo.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await vm.WaitForGridRebuildIdleAsync();
            Assert.Equal("beta", Assert.Single(vm.LayerToggles, static row => row.IsSelected).Name);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("alpha")]
    [InlineData("beta")]
    public async Task RightClickLayerNameOpensItsActionsWithoutChangingVisibilityOrSelectionAsync(string name)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        vm.ApplyCanvasSelection([vm.CadPads[0].Id], [0]);
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var visibility = vm.LayerToggles.Select(static layer => (layer.Name, layer.IsSelected)).ToArray();
            var cadSelection = vm.SelectedCadPadIds.ToArray();
            var regularSelection = vm.SelectedRegularPadIndices.ToArray();
            Assert.NotEmpty(cadSelection);
            Assert.NotEmpty(regularSelection);
            var eye = Row(view, name);
            var row = eye.FindAncestorOfType<Border>()!;
            var actions = Assert.Single(row.GetVisualDescendants().OfType<Button>(), button => button.Flyout is MenuFlyout);
            var menu = Assert.IsType<MenuFlyout>(actions.Flyout);
            Assert.Same(menu, row.ContextFlyout);
            var label = Assert.Single(eye.GetVisualDescendants().OfType<HighlightedTextBlock>());
            var point = label.TranslatePoint(new Rect(label.Bounds.Size).Center, window)!.Value;
            RightClick(window, point);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(menu.IsOpen);
            Assert.Equal(PlacementMode.Pointer, menu.Popup!.Placement);
            var items = menu.Items.OfType<MenuItem>().ToArray();
            Assert.Equal(_layerMenuHeaders,
                items.Select(static item => item.Header));
            Assert.All(items, item => Assert.Same(eye.DataContext, item.DataContext));
            Assert.Equal(Assert.IsType<LayerToggle>(eye.DataContext).IsReference, items[0].IsChecked);
            Assert.Equal(visibility, vm.LayerToggles.Select(static layer => (layer.Name, layer.IsSelected)).ToArray());
            Assert.Equal(cadSelection, vm.SelectedCadPadIds.ToArray());
            Assert.Equal(regularSelection, vm.SelectedRegularPadIndices.ToArray());

            var popupRoot = Assert.IsAssignableFrom<TopLevel>(TopLevel.GetTopLevel(items[0]));
            var assignPoint = items[0].TranslatePoint(new Rect(items[0].Bounds.Size).Center, popupRoot)!.Value;
            popupRoot.MouseMove(assignPoint);
            popupRoot.MouseDown(assignPoint, MouseButton.Left);
            popupRoot.MouseUp(assignPoint, MouseButton.Left);
            await vm.WaitForGridRebuildIdleAsync();
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(vm.IsDxfLayerRegularSource);
            Assert.Equal(name, vm.SelectedRegularSourceLayerOption.Name);
            Assert.True(Assert.IsType<LayerToggle>(eye.DataContext).IsReference);
            Assert.False(menu.IsOpen);

            eye.Focus();
            await HeadlessUiPump.FlushQueueAsync();
            var actionsPoint = actions.TranslatePoint(new Rect(actions.Bounds.Size).Center, window)!.Value;
            window.MouseMove(actionsPoint);
            window.MouseDown(actionsPoint, MouseButton.Left);
            window.MouseUp(actionsPoint, MouseButton.Left);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(menu.IsOpen);
            Assert.Equal(PlacementMode.RightEdgeAlignedBottom, menu.Popup!.Placement);
            Assert.True(items[0].IsChecked);
            menu.Hide();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Reference")]
    [InlineData("Empty")]
    [InlineData("Actions")]
    [InlineData("Keyboard")]
    public async Task LayerRowContextMenuOpensAcrossTheRowAndFromTheKeyboardAsync(string target)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        vm.UseAsReferenceLayer(vm.LayerToggles.Last());
        await vm.WaitForGridRebuildIdleAsync();
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var eye = Row(view, vm.LayerToggles.Last().Name);
            var row = eye.FindAncestorOfType<Border>()!;
            window.MouseMove(eye.TranslatePoint(new Rect(eye.Bounds.Size).Center, window)!.Value);
            await HeadlessUiPump.FlushQueueAsync();
            var actions = Assert.Single(row.GetVisualDescendants().OfType<Button>(), button => button.Flyout is MenuFlyout);
            var menu = Assert.IsType<MenuFlyout>(actions.Flyout);
            if (target == "Keyboard")
            {
                Assert.True(eye.Focus());
                window.KeyPress(Key.Apps, RawInputModifiers.None, PhysicalKey.ContextMenu, null);
                window.KeyRelease(Key.Apps, RawInputModifiers.None, PhysicalKey.ContextMenu, null);
            }
            else
            {
                var badge = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Reference");
                var control = target == "Actions" ? (Control)actions : badge.FindAncestorOfType<Border>()!;
                var local = target == "Empty" ? new Point(control.Bounds.Width / 2, -1) : new Rect(control.Bounds.Size).Center;
                var point = control.TranslatePoint(local, window)!.Value;
                Assert.True(new Rect(row.Bounds.Size).Contains(control.TranslatePoint(local, row)!.Value));
                RightClick(window, point);
            }
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(menu.IsOpen);
            Assert.All(menu.Items.OfType<MenuItem>(), item => Assert.Same(eye.DataContext, item.DataContext));
            Assert.True(Assert.IsType<MenuItem>(menu.Items[0]).IsChecked);
            // The pointer moves into the menu: the row keeps its actions button.
            window.MouseMove(new Point(window.Width - 1, window.Height - 1));
            ((IPseudoClasses)row.Classes).Set(":focus-within", false);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(actions.IsVisible);
            AssertGestureReadable(window, menu);
            menu.Hide();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RenameFromMenuAndKeyboardValidatesCancelsAndCommitsInPlaceAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var eye = Row(view, "beta");
            eye.Focus();
            var actions = Assert.Single(view.GetVisualDescendants().OfType<Button>(),
                item => item.DataContext == eye.DataContext && item.Flyout is MenuFlyout);
            var menu = Assert.IsType<MenuFlyout>(actions.Flyout);
            menu.ShowAt(actions);
            await HeadlessUiPump.FlushQueueAsync();
            var rename = Assert.Single(menu.Items.OfType<MenuItem>(), item => Equals(item.Header, "Rename"));
            Assert.Equal(Key.F2, rename.InputGesture?.Key);
            rename.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu.Hide();
            await HeadlessUiPump.FlushQueueAsync();

            var editor = Assert.Single(view.GetVisualDescendants().OfType<TextBox>(),
                box => box.IsFocused && box.DataContext == eye.DataContext);
            var confirm = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                button => AutomationProperties.GetName(button) == "Confirm rename");
            window.KeyTextInput(" ALPHA ");
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(confirm.IsEnabled);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == "Name already used");
            editor.Text = " ";
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(confirm.IsEnabled);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(eye.IsEffectivelyVisible);
            Assert.False(vm.CanUndo);

            eye.Focus();
            window.KeyPress(Key.F2, RawInputModifiers.None, PhysicalKey.F2, null);
            window.KeyRelease(Key.F2, RawInputModifiers.None, PhysicalKey.F2, null);
            await HeadlessUiPump.FlushQueueAsync();
            window.KeyTextInput("sensor");
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(confirm.IsEnabled);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await vm.WaitForGridRebuildIdleAsync();
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal("DXF name: beta", HeadlessViews.TipText(Row(view, "sensor")));
            vm.Undo();
            await vm.WaitForGridRebuildIdleAsync();
            Assert.Contains(vm.CadPads, pad => pad.Layer == "beta");
            Assert.False(vm.CanUndo);
        }
        finally
        {
            window.Close();
        }
    }

    // Role button styles win over a padding that a row template sets through DynamicResource.
    [AvaloniaFact]
    public async Task RowPaddingLeavesRoomForTheMenuGlyphAndKeepsTheEyeInPlaceWhenRenamingAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var eye = Row(view, "beta");
            eye.Focus(NavigationMethod.Tab);
            await HeadlessUiPump.FlushQueueAsync();
            var menu = Assert.Single(view.GetVisualDescendants().OfType<Button>(),
                item => item.DataContext == eye.DataContext && item.Flyout is MenuFlyout);
            var content = menu.GetVisualDescendants().OfType<ContentPresenter>().First();
            Assert.True(content.Bounds.Width > 0);

            var glyph = Assert.Single(eye.GetVisualDescendants().OfType<FontIcon>());
            var eyeLeft = glyph.TranslatePoint(default, view)!.Value.X;
            window.KeyPress(Key.F2, RawInputModifiers.None, PhysicalKey.F2, null);
            window.KeyRelease(Key.F2, RawInputModifiers.None, PhysicalKey.F2, null);
            await HeadlessUiPump.FlushQueueAsync();
            var renaming = Assert.Single(view.GetVisualDescendants().OfType<FontIcon>(),
                icon => icon.DataContext == eye.DataContext && icon.IsEffectivelyVisible && icon.Glyph == glyph.Glyph);
            Assert.Equal(eyeLeft, renaming.TranslatePoint(default, view)!.Value.X, 1.0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task OpenLayerMenuKeepsTheWholeFirstLineFilledAndItsGestureReadableAsync(string theme)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var layer = vm.LayerToggles.Last();
        vm.UseAsReferenceLayer(layer);
        await vm.WaitForGridRebuildIdleAsync();
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window
        {
            Width = 600,
            Height = 1000,
            Content = view,
            RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var eye = Row(view, layer.Name);
            var row = eye.FindAncestorOfType<Border>()!;
            var actions = Assert.Single(row.GetVisualDescendants().OfType<Button>(), button => button.Flyout is MenuFlyout);
            var menu = Assert.IsType<MenuFlyout>(actions.Flyout);
            window.MouseMove(eye.TranslatePoint(new Point(8, 8), window)!.Value);
            await HeadlessUiPump.FlushQueueAsync();
            var hover = Assert.IsAssignableFrom<ISolidColorBrush>(row.Background);
            Assert.True(window.TryFindResource(
                layer.IsSelected ? "NfcSelectionSurfaceBrush" : "Nvt.Interaction.HoverBrush", window.ActualThemeVariant, out var rowFill));
            Assert.Equal(rowFill, hover);
            Assert.True(row.CornerRadius.TopLeft > 0);
            var eyeSurface = Assert.Single(eye.GetVisualDescendants().OfType<Border>(), border => border.Name == "RoleBorder");
            Assert.Equal(0, Assert.IsAssignableFrom<ISolidColorBrush>(eyeSurface.Background).Color.A);
            window.MouseMove(actions.TranslatePoint(new Point(actions.Bounds.Width / 2, actions.Bounds.Height / 2), window)!.Value);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(Assert.IsAssignableFrom<ISolidColorBrush>(actions.Background).Color.A > 0);

            menu.ShowAt(actions);
            window.MouseMove(new Point(window.Width - 1, window.Height - 1));
            ((IPseudoClasses)row.Classes).Set(":focus-within", false);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Contains(":flyout-open", actions.Classes);
            Assert.True(actions.IsEffectivelyVisible);
            Assert.Equal(hover, row.Background);
            // A translucent Core fill, so the square stays visible on top of the row fill.
            Assert.InRange(Assert.IsAssignableFrom<ISolidColorBrush>(actions.Background).Color.A, 1, byte.MaxValue - 1);
            Assert.Equal(new Thickness(), actions.BorderThickness);
            Assert.True(actions.CornerRadius.TopLeft > 0);
            Assert.Equal(actions.Bounds.Height, actions.Bounds.Width);
            Assert.NotEqual(hover, actions.Background);
            var badge = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Reference");
            foreach (var control in new Control[] { badge, actions })
            {
                var origin = control.TranslatePoint(default, row)!.Value;
                Assert.True(new Rect(row.Bounds.Size).Contains(new Rect(origin, control.Bounds.Size)));
            }

            var glyph = Assert.IsType<FontIcon>(actions.Content);
            Assert.Equal(NvtIcons.MoreHoriz, glyph.Glyph);
            using var pixels = FramePixels.Render(glyph);
            var inkRows = Enumerable.Range(0, pixels.Height).Where(y =>
                Enumerable.Range(0, pixels.Width).Any(x => pixels.GetPixel(x, y).Alpha > 127)).ToArray();
            Assert.NotEmpty(inkRows);
            var center = glyph.TranslatePoint(new Point(0, (inkRows[0] + inkRows[^1] + 1) / 2d), row)!.Value.Y;
            Assert.InRange(Math.Abs(center - (row.Bounds.Height / 2)), 0, 0.5);
            AssertGestureReadable(window, menu);
            menu.Hide();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ReferenceWarningStartsAtTheLayerNameBelowTheFilledFirstLineAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var layer = vm.LayerToggles.Last();
        vm.UseAsReferenceLayer(layer);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.False(string.IsNullOrEmpty(layer.ReferenceWarning));
        var view = new LeftDxfPanel { DataContext = vm };
        var window = new Window { Width = 600, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var eye = Row(view, layer.Name);
            var name = Assert.Single(Assert.Single(eye.GetVisualDescendants().OfType<HighlightedTextBlock>())
                .GetVisualDescendants().OfType<TextBlock>());
            var warning = Assert.Single(view.GetVisualDescendants().OfType<FontIcon>(),
                icon => icon.DataContext == layer && icon.Glyph == NvtIcons.Warning && icon.IsEffectivelyVisible);
            Assert.InRange(Math.Abs(name.TranslatePoint(default, view)!.Value.X - warning.TranslatePoint(default, view)!.Value.X), 0, 1);
            var row = eye.FindAncestorOfType<Border>()!;
            Assert.True(warning.TranslatePoint(default, row)!.Value.Y >= row.Bounds.Height);
            Assert.True(window.TryFindResource("NfcWarningTextBrush", window.ActualThemeVariant, out var amber));
            Assert.Equal(amber, warning.Foreground);
            // Nothing is drawn where the eye sits on the line above.
            var warningLine = warning.FindAncestorOfType<Grid>()!.FindAncestorOfType<Grid>()!;
            var iconLeft = (int)warning.TranslatePoint(default, warningLine)!.Value.X;
            using var pixels = FramePixels.Render(warningLine);
            Assert.DoesNotContain(Enumerable.Range(0, iconLeft - 1), x =>
                Enumerable.Range(0, pixels.Height).Any(y => pixels.GetPixel(x, y).Alpha > 0));
        }
        finally
        {
            window.Close();
        }
    }

    // The F2 hint keeps 4.5:1 against the highlighted menu row.
    private static void AssertGestureReadable(Window window, MenuFlyout menu)
    {
        var rename = Assert.Single(menu.Items.OfType<MenuItem>(), item => item.InputGesture?.Key == Key.F2);
        var gesture = Assert.Single(rename.GetVisualDescendants().OfType<TextBlock>(), text => text.Name == "PART_InputGestureText");
        Assert.True(gesture.IsEffectivelyVisible);
        gesture.Transitions = null;
        var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(gesture.Foreground);
        Assert.True(window.TryFindResource("NfcTextSecondaryBrush", window.ActualThemeVariant, out var secondary));
        Assert.Equal(secondary, foreground);
        var presenter = rename.FindAncestorOfType<MenuFlyoutPresenter>()!;
        var surface = Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color;
        var fill = Assert.IsAssignableFrom<ISolidColorBrush>(rename.Background);
        var background = ColorContrast.CompositeOver(fill.Color, fill.Opacity, surface);
        Assert.True(ColorContrast.Ratio(ColorContrast.CompositeOver(foreground.Color, foreground.Opacity, background), background) >= 4.5);
    }

    private static LayerSearchBox Search(LeftDxfPanel view) =>
        Assert.Single(view.GetVisualDescendants().OfType<LayerSearchBox>());

    private static TextBox SearchBox(LeftDxfPanel view) => Search(view).FindControl<TextBox>("SearchBox")!;

    private static ToggleButton Row(LeftDxfPanel view, string layer) =>
        Assert.Single(view.GetVisualDescendants().OfType<ToggleButton>(),
            button => button.Classes.Contains("layerToggle") &&
                button.DataContext is LayerToggle toggle && toggle.Name == layer);

    private static SelectableTextBlock Hint(LeftDxfPanel view) =>
        view.FindControl<SelectableTextBlock>("NoLayerMatchHint")!;
}
