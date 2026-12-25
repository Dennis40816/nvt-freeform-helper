// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FreeformHelper.UI.Controls;
using Nvt.Core.Avalonia.Icons;
using Xunit;

namespace FreeformHelper.Tests.TestInfrastructure;

internal static class SelectionAssert
{
    private const double MinimumTextRatio = 4.5d;
    private const double MinimumFillRatio = 1.5d;

    /// <summary>
    /// One item is checked and it looks different from every other item.
    /// Which difference is used (fill or border) is owned by the appearance guards.
    /// </summary>
    public static void CheckedIsVisiblyDistinct(IReadOnlyList<ToggleButton> items)
    {
        // Read the final colours, not a colour half way through the Core brush transition.
        foreach (var item in items)
        {
            item.Transitions = null;
        }

        var selected = Assert.Single(items, static item => item.IsChecked == true);
        Assert.All(items.Where(item => item != selected), item => Assert.NotEqual(Look(selected), Look(item)));
    }

    /// <summary>A tab or navigation item has no check mark, so the fill alone shows the selection.</summary>
    public static void FilledTab(ToggleButton item)
    {
        var (fill, surface) = ReadableFill(item);
        // The app only ships Dark (App.axaml), and only Dark has the neutral palette, so Light has no fill floor.
        var ratio = ColorContrast.Ratio(fill, surface);
        Assert.True(item.ActualThemeVariant != ThemeVariant.Dark || ratio >= MinimumFillRatio,
            $"{item.Content}: selected fill {fill} on {surface} is {ratio:F2}:1.");
    }

    /// <summary>A canvas toggle shows a check mark on its fill.</summary>
    public static void FilledToggle(ToggleButton item)
    {
        ReadableFill(item);
        var mark = CheckMark(item);
        Assert.True(mark.IsEffectivelyVisible && mark.Opacity > 0);
    }

    public static void Unfilled(ToggleButton item)
    {
        Assert.False(item.IsChecked);
        Assert.Equal(0, SolidColor(item.Background).A);
        Assert.Equal(0, SolidColor(item.BorderBrush).A);
        Assert.DoesNotContain(item.GetVisualDescendants().OfType<FontIcon>(),
            static icon => icon.Glyph == NvtIcons.Check && icon.IsEffectivelyVisible && icon.Opacity > 0);
    }

    /// <summary>A hovered item that is not selected never stands out more than the selected item does.</summary>
    public static void HoverStaysBelowSelection(ToggleButton hovered, ToggleButton selected)
    {
        Assert.False(hovered.IsChecked);
        var limit = Prominence(selected);
        var pseudoClasses = (IPseudoClasses)hovered.Classes;
        pseudoClasses.Set(":pointerover", true);
        try
        {
            hovered.Transitions = null;
            RoleBorder(hovered).Transitions = null;
            var shown = Prominence(hovered);
            Assert.True(shown <= limit, $"{hovered.Content}: hover is {shown:F2}:1, selection is {limit:F2}:1.");
        }
        finally
        {
            pseudoClasses.Set(":pointerover", false);
        }
    }

    // The strongest contrast that the fill or the frame has against the surface behind the item.
    private static double Prominence(ToggleButton item)
    {
        var body = RoleBorder(item);
        var surface = SurfaceBehind(item);
        var fill = ColorContrast.CompositeOver(SolidColor(body.Background), 1d, surface);
        var frame = body.BorderThickness == default
            ? fill
            : ColorContrast.CompositeOver(SolidColor(body.BorderBrush), 1d, fill);
        return Math.Max(ColorContrast.Ratio(fill, surface), ColorContrast.Ratio(frame, surface));
    }

    private static (Color Fill, Color Surface) ReadableFill(ToggleButton item)
    {
        Assert.True(item.IsChecked);
        var body = RoleBorder(item);
        var painted = SolidColor(body.Background);
        Assert.True(painted.A > 0);
        var surface = SurfaceBehind(item);
        var fill = ColorContrast.CompositeOver(painted, 1d, surface);
        var texts = item.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.IsEffectivelyVisible).ToArray();
        Assert.NotEmpty(texts);
        Assert.All(texts, text =>
        {
            var color = ColorContrast.CompositeOver(SolidColor(text.Foreground), 1d, fill);
            var ratio = ColorContrast.Ratio(color, fill);
            Assert.True(ratio >= MinimumTextRatio, $"{text.Text}: {color} on {fill} is {ratio:F2}:1.");
        });
        return (fill, surface);
    }

    private static FontIcon CheckMark(ToggleButton item) => Assert.Single(
        item.GetVisualDescendants().OfType<FontIcon>(), static icon => icon.Glyph == NvtIcons.Check);

    private static Border RoleBorder(ToggleButton item) => Assert.Single(
        item.GetVisualDescendants().OfType<Border>(), static border => border.Name == "RoleBorder");

    private static Color SurfaceBehind(Visual visual) => visual.GetVisualAncestors()
        .Select(static ancestor => ancestor switch
        {
            Border border => border.Background,
            Panel panel => panel.Background,
            TemplatedControl control => control.Background,
            _ => null,
        })
        .OfType<ISolidColorBrush>()
        .First(static brush => brush.Color.A == 255).Color;

    private static Color SolidColor(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static (uint Fill, uint Border) Look(ToggleButton item) => (Painted(item.Background), Painted(item.BorderBrush));

    private static uint Painted(IBrush? brush) =>
        brush is ISolidColorBrush { Color.A: > 0 } solid ? solid.Color.ToUInt32() : 0;
}
