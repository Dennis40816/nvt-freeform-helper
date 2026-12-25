// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Nvt.Core.Avalonia.Panels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class P1SelectionAppearanceTests
{
    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task CoreControlFamiliesUseApplicationSelectionPaletteAsync(string theme)
    {
        using var session = new ThemeSession(theme);
        var list = new ListBox { ItemsSource = new[] { "Synthetic layer", "Synthetic grid" }, SelectedIndex = 0 };
        var tab = new TabItem { Header = "Overview" };
        var tabs = new TabControl { Items = { tab, new TabItem { Header = "Details" } }, SelectedIndex = 0 };
        var check = new CheckBox { Content = "Include layer", IsChecked = true };
        var toggle = new ToggleSwitch { IsChecked = true };
        var window = new Window { Width = 400, Height = 400, Content = new StackPanel { Children = { tabs, list, check, toggle } } };
        window.Classes.Add("reducedMotion");
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal(ResourceColor(toggle, "NfcAccentBrush"), ColorOf(toggle.Background));
            Assert.Equal(ResourceColor(tab, "Nvt.Tab.SelectedFillBrush"), ColorOf(tab.Background));
            Assert.Equal(ResourceColor(list, "Nvt.List.SelectedBrush"), ColorOf(Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0)).Background));
            var indicator = check.GetVisualDescendants().OfType<Border>().Single(static border => border.Name == "ChoiceIndicator");
            Assert.Equal(ResourceColor(check, "NfcAccentBrush"), ColorOf(indicator.Background));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task SettingsNavigationFillsOnlyTheSelectedItemAsync(string theme)
    {
        using var session = new ThemeSession(theme);
        var draft = new FreeformHelperViewModel().CreateSettingsWindowViewModel();
        var window = new SettingsWindow { DataContext = draft };
        window.Classes.Add("reducedMotion");
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var general = window.FindControl<ToggleButton>("GeneralNavButton")!;
            var geometry = window.FindControl<ToggleButton>("Step1NavButton")!;
            SelectionAssert.FilledTab(general);
            SelectionAssert.Unfilled(geometry);

            geometry.IsChecked = true;
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal(SettingsWindowSection.Step1GeometryMatch, draft.SelectedSection);
            SelectionAssert.FilledTab(geometry);
            SelectionAssert.Unfilled(general);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task RightTabsAndQuickToolbarFillOnlyTheSelectionAsync(string theme)
    {
        using var session = new ThemeSession(theme);
        var viewModel = new FreeformHelperViewModel { ShowCad = true, ShowRegular = false };
        var view = new FreeformHelperView { DataContext = viewModel };
        var window = new Window { Width = 1440, Height = 900, Content = view };
        window.Classes.Add("reducedMotion");
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var tabHost = view.GetVisualDescendants().OfType<Border>()
                .Single(static border => border.Classes.Contains("rightPanelTabHost"));
            var tabs = tabHost.GetVisualDescendants().OfType<ToggleButton>().ToArray();
            Assert.Equal(2, tabs.Length);
            SelectionAssert.FilledTab(tabs[0]);
            SelectionAssert.Unfilled(tabs[1]);
            var toolbar = view.GetVisualDescendants().OfType<Border>()
                .Single(static border => border.Classes.Contains("canvasQuickToolbar"));
            Assert.Equal(1, toolbar.Opacity);
            var toggles = toolbar.GetVisualDescendants().OfType<ToggleButton>().ToArray();
            SelectionAssert.FilledToggle(toggles[0]);
            SelectionAssert.Unfilled(toggles[1]);

            tabs[1].IsChecked = true;
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(viewModel.IsRightPanelInspectorTab);
            SelectionAssert.FilledTab(tabs[1]);
            SelectionAssert.Unfilled(tabs[0]);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task HoverNeverStandsOutMoreThanSelectionAsync(string theme)
    {
        using var session = new ThemeSession(theme);
        await using var fixture = await MainWindowGlobalInputFixture.CreateAsync();
        var window = fixture.Window;
        window.Classes.Add("reducedMotion");
        await HeadlessUiPump.FlushQueueAsync();
        var shellTabs = window.GetVisualDescendants().OfType<ToggleButton>()
            .Where(static button => button.Classes.Contains("shellTab") && button.IsEffectivelyVisible).ToArray();
        var rightTabs = window.GetVisualDescendants().OfType<Border>()
            .Single(static border => border.Classes.Contains("rightPanelTabHost"))
            .GetVisualDescendants().OfType<ToggleButton>().ToArray();
        var toggles = window.GetVisualDescendants().OfType<Border>()
            .Single(static border => border.Classes.Contains("canvasQuickToolbar"))
            .GetVisualDescendants().OfType<ToggleButton>().ToArray();
        fixture.Helper.ShowCad = true;
        fixture.Helper.ShowRegular = false;
        await HeadlessUiPump.FlushQueueAsync();

        SelectionAssert.HoverStaysBelowSelection(shellTabs.First(static tab => tab.IsChecked == false),
            shellTabs.Single(static tab => tab.IsChecked == true));
        SelectionAssert.HoverStaysBelowSelection(rightTabs[1], rightTabs[0]);
        SelectionAssert.HoverStaysBelowSelection(toggles[1], toggles[0]);

        var settings = new SettingsWindow { DataContext = fixture.Helper.CreateSettingsWindowViewModel() };
        settings.Classes.Add("reducedMotion");
        try
        {
            settings.Show();
            await HeadlessUiPump.FlushQueueAsync();
            SelectionAssert.HoverStaysBelowSelection(settings.FindControl<ToggleButton>("Step1NavButton")!,
                settings.FindControl<ToggleButton>("GeneralNavButton")!);
        }
        finally
        {
            settings.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task ProductChipsShowSelectionAndKeyboardFocusAsync(string theme)
    {
        using var session = new ThemeSession(theme);
        var selected = new ToggleButton { Classes = { "productFilterChip" }, Content = "Selected", IsChecked = true };
        var hovered = new ToggleButton { Classes = { "productFilterChip" }, Content = "Hovered" };
        // A chip with a variant class: the variant sets its own frame and must not hide the focus frame.
        var focused = new Button { Classes = { "productChipAction", "duplicate" }, Content = "Focused" };
        var window = new Window { Content = new StackPanel { Children = { selected, hovered, focused } } };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            ((IPseudoClasses)hovered.Classes).Set(":pointerover", true);
            ((IPseudoClasses)focused.Classes).Set(":focus-visible", true);
            await HeadlessUiPump.FlushQueueAsync();

            static Color Solid(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
            Assert.True(window.TryFindResource("Nvt.Tab.SelectedFillBrush", window.ActualThemeVariant, out var fill));
            Assert.Equal(Solid(fill as IBrush), Solid(selected.Background));
            Assert.NotEqual(Solid(selected.Background), Solid(hovered.Background));
            Assert.True(window.TryFindResource("Nvt.Controls.FocusBrush", window.ActualThemeVariant, out var focusFrame));
            Assert.Equal(Solid(focusFrame as IBrush), Solid(focused.BorderBrush));
            Assert.True(ColorContrast.Ratio(Solid(focused.BorderBrush), Solid(focused.Background)) >= 3d);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task CheckingACanvasToggleDoesNotMoveTheToolbarAsync(string theme)
    {
        using var session = new ThemeSession(theme);
        var overlay = new CanvasOverlayControls();
        var window = new Window { Width = 1200, Height = 200, Content = overlay };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var toggles = overlay.GetVisualDescendants().OfType<Border>()
                .Single(static border => border.Classes.Contains("canvasQuickToolbar"))
                .GetVisualDescendants().OfType<ToggleButton>().ToArray();

            async Task<Avalonia.Rect[]> LayoutAsync(bool isChecked)
            {
                foreach (var toggle in toggles)
                {
                    toggle.IsChecked = isChecked;
                }

                await HeadlessUiPump.FlushQueueAsync();
                foreach (var toggle in toggles)
                {
                    var mark = Assert.Single(toggle.GetVisualDescendants().OfType<FontIcon>());
                    var label = Assert.Single(toggle.GetVisualDescendants().OfType<TextBlock>(), static text => text is not FontIcon);
                    Assert.Equal(toggle.Content, label.Text);
                    Assert.Equal(isChecked ? 1d : 0d, mark.Opacity);
                    Assert.True(mark.Bounds.Width > 0);
                }
                return toggles.Select(static toggle => toggle.Bounds).ToArray();
            }

            var rest = await LayoutAsync(false);
            var marked = await LayoutAsync(true);

            Assert.Equal(rest, marked);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task CanvasTogglesStayOnOneRowAtTheDefaultWindowWidthAsync()
    {
        await using var fixture = await MainWindowGlobalInputFixture.CreateAsync(width: 1280);
        await HeadlessUiPump.FlushQueueAsync();
        var toggles = fixture.Window.GetVisualDescendants().OfType<CanvasOverlayControls>()
            .Single(static overlay => overlay.IsEffectivelyVisible)
            .GetVisualDescendants().OfType<ToggleButton>()
            .Where(static toggle => toggle.IsEffectivelyVisible)
            .ToArray();

        Assert.Equal(5, toggles.Length);
        Assert.Single(toggles
            .Select(toggle => Avalonia.VisualExtensions.TranslatePoint(toggle, new Avalonia.Point(), fixture.Window)!.Value.Y)
            .Distinct());
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task ScrubAreaSharesFieldAtRestAndShowsHoverCueAsync(string theme)
    {
        using var session = new ThemeSession(theme);
        var scrubber = new NumberScrubber { Value = 5, Width = 200 };
        var window = new Window { Width = 320, Height = 180, Content = scrubber };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var area = scrubber.FindControl<Border>("ScrubArea")!;
            Assert.Equal(0, ColorOf(area.Background).A);
            Assert.Equal(default, area.BorderThickness);
            var origin = Avalonia.VisualExtensions.TranslatePoint(area, new Avalonia.Point(area.Bounds.Width / 2, area.Bounds.Height / 2), window)!.Value;

            window.MouseMove(origin);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(area.IsPointerOver);
            Assert.True(ColorOf(area.Background).A > 0);
            Assert.True(area.IsHitTestVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task ProductPanelHeaderKeepsItsAppearanceAndCollapseBindingAsync(string theme)
    {
        using var session = new ThemeSession(theme);
        var panel = new CollapsiblePanel { Title = "Display", Content = new TextBlock { Text = "Panel content" } };
        var window = new Window { Width = 400, Height = 200, Content = panel };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var header = panel.GetVisualDescendants().OfType<ToggleButton>().Single();
            var padding = header.Padding;
            Assert.DoesNotContain("actionGhost", header.Classes);
            Assert.Equal(0, ColorOf(header.Background).A);
            Assert.True(header.BorderThickness.Bottom > 0);
            Assert.True(panel.IsExpanded);

            header.IsChecked = false;
            await HeadlessUiPump.FlushQueueAsync();

            Assert.False(panel.IsExpanded);
            Assert.Equal(padding, header.Padding);
            Assert.Equal(0, ColorOf(header.Background).A);
        }
        finally
        {
            window.Close();
        }
    }

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static Color ResourceColor(Control control, string key)
    {
        Assert.True(global::Avalonia.Application.Current!.TryGetResource(key, control.ActualThemeVariant, out var resource));
        return ColorOf(resource as IBrush);
    }

    private sealed class ThemeSession : IDisposable
    {
        private readonly ThemeVariant? _previousTheme;

        public ThemeSession(string theme)
        {
            HeadlessAppBootstrap.EnsureInitialized();
            _previousTheme = global::Avalonia.Application.Current!.RequestedThemeVariant;
            global::Avalonia.Application.Current.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        public void Dispose() => global::Avalonia.Application.Current!.RequestedThemeVariant = _previousTheme;
    }
}
