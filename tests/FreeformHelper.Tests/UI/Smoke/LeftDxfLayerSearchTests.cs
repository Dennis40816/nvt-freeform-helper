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
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LeftDxfLayerSearchTests
{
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
