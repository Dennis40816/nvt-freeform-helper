// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LeftDxfLayerListHeightTests
{
    [AvaloniaTheory]
    [InlineData(6, false)]
    [InlineData(30, true)]
    public async Task LayerListScrollsAboveTheMaximumAndKeepsTheBoundsSelectorInViewAsync(int layers, bool scrolls)
    {
        await using var fixture = await MainWindowGlobalInputFixture.CreateAsync(width: 1920, height: 1080);
        fixture.Helper.LayerToggles = new ObservableCollection<LayerToggle>(Enumerable.Range(1, layers)
            .Select(static index => new LayerToggle(string.Create(CultureInfo.InvariantCulture, $"Layer {index:00}"))));
        HeadlessUiPump.Drain(fixture.Window);
        // NFH_LAYER_LIST_SHOTS keeps a PNG of the window for review.
        SaveFrameWhenRequested(fixture.Window, string.Create(CultureInfo.InvariantCulture, $"layers-{layers}.png"));

        var view = Assert.Single(fixture.Window.GetVisualDescendants().OfType<FreeformHelperView>());
        var sections = view.FindControl<LeftDxfPanel>("LeftSections")!;
        var list = sections.FindControl<ScrollViewer>("LayerListScroll")!;
        var maximum = (double)sections.FindResource("LayerListMaxHeight")!;
        Assert.InRange(list.Bounds.Height, 1, maximum);
        Assert.Equal(scrolls, list.Extent.Height > list.Viewport.Height);

        var search = sections.FindControl<Control>("LayerSearch")!;
        var hint = sections.FindControl<Control>("NoLayerMatchHint")!;
        Assert.DoesNotContain(list, search.GetVisualAncestors());
        Assert.DoesNotContain(list, hint.GetVisualAncestors());

        var boundsSelector = Assert.Single(sections.GetVisualDescendants().OfType<ComboBox>(),
            static box => box.Classes.Contains("boundLayerSelector"));
        var panel = view.FindControl<ScrollViewer>("LeftSettingsScroll")!;
        Assert.True(InWindow(panel).Contains(InWindow(boundsSelector)),
            string.Create(CultureInfo.InvariantCulture, $"{InWindow(boundsSelector)} outside {InWindow(panel)}"));
    }

    private static Rect InWindow(Control control) =>
        new(control.TranslatePoint(default, TopLevel.GetTopLevel(control)!)!.Value, control.Bounds.Size);

    private static void SaveFrameWhenRequested(Window window, string fileName)
    {
        string? output = ScreenshotOutputDirectory.Resolve("NFH_LAYER_LIST_SHOTS");
        if (output is null)
        {
            return;
        }

        Directory.CreateDirectory(output);
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(Path.Combine(output, fileName), new PngBitmapEncoderOptions());
    }
}
