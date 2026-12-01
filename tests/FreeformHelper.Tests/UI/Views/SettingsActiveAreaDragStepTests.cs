// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views.SettingsSections;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SettingsActiveAreaDragStepTests
{
    [AvaloniaFact]
    public async Task DraggingAnAaSizeStepsByAHundredthAndTypingKeepsFourDecimalsAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = new FreeformHelperViewModel { ActiveAreaWidth = 41.25m, ActiveAreaHeight = 23.5m };
        var view = new SettingsGeneralSectionView { DataContext = viewModel.CreateSettingsWindowViewModel() };
        var window = new Window { Width = 900, Height = 900, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var width = Scrubber(view, 41.25m);
            var height = Scrubber(view, 23.5m);

            // Six pixels are one step, so sixty pixels upward are ten steps of 0.01 mm.
            DragUpward(window, width, 60);
            DragUpward(window, height, 7);

            Assert.Equal(41.35m, width.Value);
            // Seven pixels are one whole step, not seven sixths of a step.
            Assert.Equal(23.51m, height.Value);

            // Two pixels are less than half a step, so the value does not move.
            DragUpward(window, width, 2);
            Assert.Equal(41.35m, width.Value);

            var input = width.FindControl<TextBox>("InputBox")!;
            Assert.True(input.Focus());
            input.Text = "41.2345";
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal(41.2345m, width.Value);
        }
        finally
        {
            window.Close();
        }
    }

    private static NumberScrubber Scrubber(SettingsGeneralSectionView view, decimal value) =>
        Assert.Single(view.GetVisualDescendants().OfType<NumberScrubber>(), candidate => candidate.Value == value);

    private static void DragUpward(Window window, NumberScrubber scrubber, double pixels)
    {
        var area = scrubber.FindControl<Border>("ScrubArea")!;
        var start = area.TranslatePoint(new Point(area.Bounds.Width / 2, area.Bounds.Height / 2), window)!.Value;
        var end = start.WithY(start.Y - pixels);
        using var pointer = new Pointer(1, PointerType.Mouse, isPrimary: true);
        area.RaiseEvent(new PointerPressedEventArgs(area, pointer, window, start, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None, clickCount: 1));
        area.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, area, pointer, window, end, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
        area.RaiseEvent(new PointerReleasedEventArgs(area, pointer, window, end, 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
            KeyModifiers.None, MouseButton.Left));
    }
}
