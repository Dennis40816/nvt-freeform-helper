// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views.RightWorkflowSections;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class InspectorLineTemplateTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BothListsPreserveDirectionToneWeightAndWrapping(bool dark)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var lines = SampleLines();
        var model = new FreeformHelperViewModel { IsRightPanelSettingsTab = false };
        model.PadInspectorUi.Snapshot = PadInspectorDisplayBehaviorTests.CreateCadSnapshot(274);
        model.PadInspectorUi.IsDebugDetailsExpanded = true;
        model.IsPadInspectorRawTraceExpanded = true;
        model.PadInspectorCompensationLines.Clear();
        foreach (var line in lines)
        {
            model.PadInspectorCompensationLines.Add(line);
        }

        model.PadInspectorRuleTraceSections.Clear();
        model.PadInspectorRuleTraceSections.Add(new("Direction and tone", lines));
        model.PadInspectorRuleTraceSections.Add(new("Debug raw", [lines[0]]));
        var view = new RightWorkflowInspectorView { DataContext = model };
        var window = new Window
        {
            Width = 360,
            Height = 1400,
            Content = view,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(window);
        window.Show();
        HeadlessUiPump.Drain(window);

        var lists = view.GetVisualDescendants().OfType<ItemsControl>()
            .Where(static list => list.IsEffectivelyVisible && list.ItemsSource is IEnumerable<PadInspectorDisplayLine>)
            .ToArray();
        Assert.Equal(3, lists.Length);
        AssertList(lists[0], lines, "InsetBottom4");
        AssertList(lists[1], lines, "InsetBottom4");
        AssertList(lists[2], [lines[0]], "InsetTop4");
        SaveScreenshot(window, dark);
    }

    private static PadInspectorDisplayLine[] SampleLines() =>
    [
        new("X direction", "Short normal value", FreeformDirection: PadInspectorFreeformDirection.XWay),
        new("Y direction", string.Join(' ', Enumerable.Repeat("Long wrapping compensation and rule trace value.", 5)),
            Tone: PadInspectorLineTone.Key, FreeformDirection: PadInspectorFreeformDirection.YWay),
        new("XY direction", "Warning value", Tone: PadInspectorLineTone.Warning,
            FreeformDirection: PadInspectorFreeformDirection.XYWay),
        new("", "No label or direction"),
        new("Emphasis", "Emphasized normal tone", IsEmphasized: true),
    ];

    private static void AssertList(ItemsControl list, PadInspectorDisplayLine[] lines, string marginKey)
    {
        var rows = list.GetVisualDescendants().OfType<Grid>()
            .Where(static grid => grid.DataContext is PadInspectorDisplayLine).ToArray();
        Assert.Equal(lines.Length, rows.Length);
        var margin = Assert.IsType<Thickness>(list.FindResource(marginKey));
        double bottom = 0;
        for (int index = 0; index < lines.Length; index++)
        {
            var row = rows[index];
            Assert.Same(lines[index], row.DataContext);
            Assert.Equal(margin, row.Margin);
            Assert.Equal(Token(list, "Space6"), row.ColumnSpacing);
            Assert.Equal(list.Bounds.Width, row.Bounds.Width, 6);
            var origin = row.TranslatePoint(default, list)!.Value;
            Assert.Equal(bottom + margin.Top, origin.Y, 6);
            bottom = origin.Y + row.Bounds.Height + margin.Bottom;
            AssertRow(row, lines[index]);
        }

        Assert.Equal(bottom, list.Bounds.Height, 6);
        var values = rows.Select(static row => row.GetVisualDescendants().OfType<SelectableTextBlock>()
            .Single(static text => text.Classes.Contains("padInspectorLineValue"))).ToArray();
        Assert.True(values[0].Bounds.Height > 0);
        if (values.Length > 1)
        {
            Assert.True(values[1].Bounds.Height > values[0].Bounds.Height * 2);
        }
    }

    private static void AssertRow(Grid row, PadInspectorDisplayLine line)
    {
        var marker = Assert.IsType<StackPanel>(row.Children[0]);
        var content = Assert.IsType<StackPanel>(row.Children[1]);
        Assert.Equal(Orientation.Horizontal, marker.Orientation);
        Assert.Equal(line.HasFreeformDirectionMarker, marker.IsVisible);
        Assert.Equal(Token(row, "Space2"), marker.Spacing);
        Assert.Equal(Token(row, "Space2"), content.Spacing);
        AssertSlash(Assert.IsType<SelectableTextBlock>(marker.Children[0]), "/", "X", line.ShowFreeformXSlash);
        AssertSlash(Assert.IsType<SelectableTextBlock>(marker.Children[1]), "\\", "Y", line.ShowFreeformYSlash);
        var label = Assert.IsType<SelectableTextBlock>(content.Children[0]);
        var value = Assert.IsType<SelectableTextBlock>(content.Children[1]);
        Assert.Equal(line.Label, label.Text);
        Assert.Equal(line.Value, value.Text);
        Assert.Equal(line.HasLabel, label.IsVisible);
        Assert.Equal(FontWeight.SemiBold, label.FontWeight);
        Assert.Equal(line.IsEmphasized || line.Tone != PadInspectorLineTone.Normal
            ? FontWeight.SemiBold : FontWeight.Normal, value.FontWeight);
        AssertTone(label, "Label", line.Tone);
        AssertTone(value, "Value", line.Tone);
        Assert.Equal(TextWrapping.Wrap, value.TextWrapping);
        Assert.Equal(1, Grid.GetColumn(content));
        Assert.Equal(marker.Bounds.Width + row.ColumnSpacing, content.Bounds.X, 6);
        Assert.Equal(row.Bounds.Width - content.Bounds.X, content.Bounds.Width, 6);
        Assert.Equal(content.Bounds.Width, value.Bounds.Width, 6);
        Assert.Equal(line.HasLabel ? label.Bounds.Bottom + content.Spacing : 0, value.Bounds.Y, 6);
        Assert.Equal(Math.Max(marker.Bounds.Height, content.Bounds.Height), row.Bounds.Height, 6);
    }

    private static void AssertSlash(SelectableTextBlock slash, string text, string direction, bool visible)
    {
        Assert.Equal(text, slash.Text);
        Assert.Equal(visible, slash.IsVisible);
        Assert.Equal(["padInspectorFreeformSlash" + direction], slash.Classes);
        Assert.Equal(FontWeight.SemiBold, slash.FontWeight);
        Assert.Equal(Resource(slash, "BrushNotch" + direction), slash.Foreground);
        if (slash.IsEffectivelyVisible)
        {
            Assert.True(slash.Bounds.Width > 0);
            Assert.True(slash.Bounds.Height > 0);
        }
    }

    private static void AssertTone(SelectableTextBlock text, string role, PadInspectorLineTone tone)
    {
        string baseClass = "padInspectorLine" + role;
        string[] classes = tone == PadInspectorLineTone.Normal ? [baseClass] : [baseClass, baseClass + tone];
        Assert.Equal(classes, text.Classes);
        string brush = tone switch
        {
            PadInspectorLineTone.Key => "NfcAccentBrush",
            PadInspectorLineTone.Warning => "NfcWarningTextBrush",
            _ => role == "Label" ? "NfcTextSecondaryBrush" : "NfcTextMutedBrush",
        };
        Assert.Equal(Resource(text, brush), text.Foreground);
    }

    private static object? Resource(Control control, string key) =>
        control.TryFindResource(key, control.ActualThemeVariant, out var resource) ? resource : null;

    private static double Token(Control control, string key) => Assert.IsType<double>(control.FindResource(key));

    private static void SaveScreenshot(Window window, bool dark)
    {
        if (ScreenshotOutputDirectory.Resolve("NFH_AB9_SHOTS") is not { } output)
        {
            return;
        }

        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Directory.CreateDirectory(output);
        frame.Save(Path.Combine(output, dark ? "inspector-dark.png" : "inspector-light.png"), new PngBitmapEncoderOptions());
    }
}
