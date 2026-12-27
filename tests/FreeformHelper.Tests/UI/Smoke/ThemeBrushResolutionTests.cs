// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Views;
using Nvt.Core.Avalonia.Icons;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ThemeBrushResolutionTests
{
    private static readonly string[] _viewportStates = ["", ":pointerover", ":pressed", ":checked", ":disabled", ":focus-visible"];
    private static readonly string[] _textButtonRoles = ["actionPrimary", "actionNeutral", "actionDanger", "actionGhost", "chipAction"];
    private static readonly string[] _textButtonStates = ["", ":pointerover", ":pressed", ":focus-visible"];

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task NotchPreviewUsesCoreSurfaceAcrossAttachmentAsync(string theme)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var app = global::Avalonia.Application.Current!;
        var previousTheme = app.RequestedThemeVariant;
        var canvas = new NotchPreviewCanvas();
        var window = new Window { Width = 240, Height = 120 };
        try
        {
            app.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
            Assert.True(app.TryGetResource("NfcSurfaceBrush", app.RequestedThemeVariant, out var resource));
            var expected = Assert.IsAssignableFrom<ISolidColorBrush>(resource);
            canvas.Measure(new global::Avalonia.Size(240, 120));
            canvas.Arrange(new global::Avalonia.Rect(0, 0, 240, 120));
            AssertBackground(canvas, expected.Color);

            window.Content = canvas;
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            AssertBackground(canvas, expected.Color);

            window.Content = null;
            await HeadlessUiPump.FlushQueueAsync();
            AssertBackground(canvas, expected.Color);
        }
        finally
        {
            window.Close();
            app.RequestedThemeVariant = previousTheme;
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task CoordinateOverlayUsesCoreMutedBrushAcrossAttachmentAsync(string theme)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var app = global::Avalonia.Application.Current!;
        var previousTheme = app.RequestedThemeVariant;
        var owner = new Border();
        var window = new Window { Width = 240, Height = 120 };
        try
        {
            app.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
            Assert.True(app.TryGetResource("NfcTextMutedBrush", app.RequestedThemeVariant, out var resource));
            var expected = Assert.IsAssignableFrom<ISolidColorBrush>(resource);

            var style = CoordinatePlannerOverlayStyle.Resolve(owner);
            Assert.Same(expected, style.MutedBrush);

            window.Content = owner;
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Same(expected, CoordinatePlannerOverlayStyle.Resolve(owner).MutedBrush);

            window.Content = null;
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Same(expected, CoordinatePlannerOverlayStyle.Resolve(owner).MutedBrush);
        }
        finally
        {
            window.Close();
            app.RequestedThemeVariant = previousTheme;
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task TextToggleMarkDistinguishesCheckedFromUncheckedAsync(string theme)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var app = global::Avalonia.Application.Current!;
        var previousTheme = app.RequestedThemeVariant;
        var on = new ToggleButton { Content = "On", IsChecked = true, Classes = { "actionGhost", "flat", "marked" } };
        var off = new ToggleButton { Content = "Off", Classes = { "actionGhost", "flat", "marked" } };

        var window = new Window { Width = 240, Height = 120, Content = new StackPanel { Children = { on, off } } };
        window.Classes.Add("reducedMotion");
        try
        {
            app.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();

            var canvas = CanvasColor(window);
            var onFill = Assert.IsAssignableFrom<ISolidColorBrush>(on.Background).Color;
            var offFill = Assert.IsAssignableFrom<ISolidColorBrush>(off.Background).Color;
            var mark = Assert.IsAssignableFrom<ISolidColorBrush>(on.BorderBrush).Color;
            var onText = Assert.IsAssignableFrom<ISolidColorBrush>(on.Foreground).Color;
            // The neutral palette exists in Dark only. There a checked toggle also takes the selected fill.
            var filled = theme == "Dark";
            Assert.Equal(filled ? byte.MaxValue : byte.MinValue, onFill.A);
            Assert.Equal(0, offFill.A);
            Assert.Equal(0, Assert.IsAssignableFrom<ISolidColorBrush>(off.BorderBrush).Color.A);
            Assert.True(on.BorderThickness.Left > 0);
            Assert.True(ColorContrast.Ratio(mark, canvas) >= 3.0, $"{theme}: checked mark contrast is below 3:1.");
            Assert.True(ColorContrast.Ratio(onText, filled ? onFill : canvas) >= 4.5, $"{theme}: checked label contrast is below 4.5:1.");
        }
        finally
        {
            window.Close();
            app.RequestedThemeVariant = previousTheme;
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task ViewportOverlayGlyphContrastIncludesControlOpacityAsync(string theme)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var overlay = new CanvasOverlayControls();
        var toggle = new ToggleButton
        {
            Content = new FontIcon { Glyph = NvtIcons.FitScreen, Classes = { "symbols" } },
            Classes = { "actionIconButton", "actionGhost" },
        };
        var plain = new Button
        {
            Content = new FontIcon { Glyph = NvtIcons.FitScreen, Classes = { "symbols" } },
            Classes = { "actionIconButton", "actionGhost" },
        };
        var window = new Window
        {
            RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new StackPanel { Children = { overlay, plain, toggle } },
        };
        window.Classes.Add("reducedMotion");
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var backdrop = CanvasColor(window);
            window.Background = new SolidColorBrush(backdrop);
            // The fit button is the unnamed floating button; the two named ones show or hide side panels.
            // Without a view model it stays disabled, so the plain button covers the other states.
            var fit = Assert.Single(overlay.GetVisualDescendants().OfType<Button>(),
                static button => button.Classes.Contains("actionIconButton") && button.Content is FontIcon { Glyph: NvtIcons.FitScreen } && button.Name is null);
            foreach (var button in new Button[] { fit, plain, toggle })
            {
                foreach (var state in _viewportStates)
                {
                    if (state == ":checked" && button is not ToggleButton) continue;
                    button.IsEnabled = state != ":disabled";
                    if (button is ToggleButton stateToggle) stateToggle.IsChecked = state == ":checked";
                    var pseudoClasses = (IPseudoClasses)button.Classes;
                    pseudoClasses.Set(":pointerover", state == ":pointerover");
                    pseudoClasses.Set(":pressed", state == ":pressed");
                    pseudoClasses.Set(":focus-visible", state == ":focus-visible");
                    await HeadlessUiPump.FlushQueueAsync();
                    var glyph = Assert.IsType<FontIcon>(button.Content);
                    var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(glyph.Foreground).Color;
                    var fill = Assert.IsAssignableFrom<ISolidColorBrush>(button.Background).Color;
                    // Avalonia applies the control opacity to every shape, not to the button as one layer.
                    var shownFill = ColorContrast.CompositeOver(fill, button.Opacity, backdrop);
                    var ratio = ColorContrast.Ratio(ColorContrast.CompositeOver(foreground, glyph.Opacity * button.Opacity, shownFill), shownFill);
                    Assert.True(ratio >= 3d, $"{theme} {button.GetType().Name} {state}: glyph contrast {ratio:F2} is below 3:1.");
                }
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task CanvasToolbarAtRestKeepsTheCheckedMarkVisibleAsync(string theme)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var overlay = new CanvasOverlayControls();
        var window = new Window
        {
            Width = 900,
            Height = 200,
            RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = overlay,
        };
        window.Classes.Add("reducedMotion");
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var toolbar = Assert.Single(overlay.GetVisualDescendants().OfType<Border>(),
                static border => border.Classes.Contains("canvasQuickToolbar"));
            var toggle = overlay.GetVisualDescendants().OfType<ToggleButton>().First();
            toggle.IsChecked = true;
            await HeadlessUiPump.FlushQueueAsync();

            window.Background = new SolidColorBrush(CanvasColor(window));
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal(1, toolbar.Opacity);
            Assert.True(toggle.BorderThickness.Left > 0);
            SelectionAssert.FilledToggle(toggle);
        }
        finally
        {
            window.Close();
        }
    }

    // One app style keeps the frame, so a new role button cannot be left flat at rest.
    [AvaloniaFact]
    public async Task RoleButtonsKeepTheirFrameAtRestAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        string[] roles = ["actionPrimary", "actionNeutral", "actionDanger", "chipAction", "actionIconButton"];
        var framed = roles.SelectMany(static role => new Button[]
        {
            new() { Content = role, Classes = { role } },
            new ToggleButton { Content = role, Classes = { role } },
        }).ToArray();
        var ghost = new Button { Content = "ghost", Classes = { "actionNeutral", "actionGhost" } };
        var panel = new StackPanel();
        panel.Children.AddRange(framed);
        panel.Children.Add(ghost);
        var window = new Window { Width = 320, Height = 640, Content = panel };
        window.Classes.Add("reducedMotion");
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            static byte FrameAlpha(Button button) => Assert.IsAssignableFrom<ISolidColorBrush>(button.BorderBrush).Color.A;
            Assert.All(framed, static button => Assert.True(FrameAlpha(button) > 0, $"{button.GetType().Name} {button.Content}"));
            Assert.Equal(0, FrameAlpha(ghost));
        }
        finally
        {
            window.Close();
        }
    }

    // NFH replaces the Core accent, so the role buttons with text are measured here with the NFH colours.
    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task RoleButtonTextKeepsContrastWithTheProductAccentAsync(string theme)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var buttons = _textButtonRoles.Select(static role => new Button { Content = role, Classes = { role } }).ToArray();
        var panel = new StackPanel();
        panel.Children.AddRange(buttons);
        var window = new Window
        {
            Width = 320,
            Height = 320,
            RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = panel,
        };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var surface = Assert.IsAssignableFrom<ISolidColorBrush>(
                window.FindResource(window.ActualThemeVariant, "NfcSurfaceBrush"));
            window.Background = surface;
            var offenders = new List<string>();
            foreach (var button in buttons)
            {
                button.Transitions = null;
                foreach (var state in _textButtonStates)
                {
                    var pseudoClasses = (IPseudoClasses)button.Classes;
                    pseudoClasses.Set(":pointerover", state == ":pointerover");
                    pseudoClasses.Set(":pressed", state == ":pressed");
                    pseudoClasses.Set(":focus-visible", state == ":focus-visible");
                    await HeadlessUiPump.FlushQueueAsync();
                    var fill = button.Background is ISolidColorBrush brush
                        ? ColorContrast.CompositeOver(brush.Color, brush.Opacity, surface.Color)
                        : surface.Color;
                    var text = ColorContrast.CompositeOver(Assert.IsAssignableFrom<ISolidColorBrush>(button.Foreground).Color, 1d, fill);
                    var ratio = ColorContrast.Ratio(text, fill);
                    if (ratio < 4.5d) offenders.Add($"{button.Content}{state}={ratio:F2}");
                }
            }

            Assert.True(offenders.Count == 0, $"{theme} text below 4.5:1: {string.Join(", ", offenders)}");
        }
        finally
        {
            window.Close();
        }
    }

    // The popover covers canvas text such as the column numbers, which must not show through it.
    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task PadInfoPopoverHidesTheCanvasBehindItAsync(string theme)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var app = global::Avalonia.Application.Current!;
        var previousTheme = app.RequestedThemeVariant;
        var popover = new PadInfoPopover();
        var window = new Window { Width = 480, Height = 240, Content = popover };
        try
        {
            // The panel brush follows the application theme, not the window theme.
            app.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var panel = Assert.Single(popover.GetVisualDescendants().OfType<Border>(),
                static border => border.Classes.Contains("padInfoPanel"));
            var fill = Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background);
            Assert.Equal(byte.MaxValue, fill.Color.A);
            Assert.Equal(1d, fill.Opacity);
            Assert.Equal(1d, panel.Opacity);
        }
        finally
        {
            window.Close();
            app.RequestedThemeVariant = previousTheme;
        }
    }

    // BrushCanvasBackground follows the application theme, so read the colour of the window theme.
    private static Color CanvasColor(Window window) =>
        Assert.IsType<Color>(window.FindResource(window.ActualThemeVariant, "ColorCanvasBackground"));

    private static void AssertBackground(NotchPreviewCanvas canvas, Color expected)
    {
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            canvas.Render(context);
        }

        var background = Assert.IsType<GeometryDrawing>(Assert.Single(drawing.Children));
        Assert.Equal(expected, Assert.IsAssignableFrom<ISolidColorBrush>(background.Brush).Color);
    }
}
