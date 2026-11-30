// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class PadCanvasPendingSelectionCharacterizationTests
{
    [AvaloniaFact]
    public void ProgrammaticReplacementInvalidatesPendingClickAndPublishesSortedDistinctPayload()
    {
        using var scene = new SelectionScene();
        scene.ScheduleClick();

        scene.Canvas.SetSelection([91, 17, 91], [40, 10, 40]);
        scene.ExpireClick();

        var change = Assert.Single(scene.Changes);
        Assert.Equal([17, 91], change.SelectedCadPadIds);
        Assert.Equal([10, 40], change.SelectedRegularPadIndices);
    }

    [AvaloniaFact]
    public void ProgrammaticClearInvalidatesPendingClickWithOnlyOneEmptyNotification()
    {
        using var scene = new SelectionScene();
        scene.ScheduleClick();

        scene.Canvas.ClearSelection();
        scene.ExpireClick();

        var change = Assert.Single(scene.Changes);
        Assert.Empty(change.SelectedCadPadIds);
        Assert.Empty(change.SelectedRegularPadIndices);
    }

    [AvaloniaFact]
    public void DoubleClickCancelsPendingCollapseAndActivatesBeforeRequestingContext()
    {
        using var scene = new SelectionScene();
        scene.ScheduleClick();
        var contexts = new List<string>();
        scene.Canvas.RegularPadActivated += (_, e) => contexts.Add($"activate:{e.Pad.Index}");
        scene.Canvas.RegularPadContextRequested += (_, e) => contexts.Add($"context:{e.Pad.Index}");

        scene.DoubleClickFirst();
        scene.ExpireClick();

        Assert.Empty(scene.Changes);
        Assert.Equal(["activate:40", "context:40"], contexts);
        scene.Click(new Point2(25, 5), RawInputModifiers.Control);
        AssertPayload(Assert.Single(scene.Changes), [10, 40]);
    }

    [AvaloniaFact]
    public void UnexpectedCaptureLossKeepsPendingClickAndPublishesOneCollapse()
    {
        using var scene = new SelectionScene();
        scene.ScheduleClick();
        using var pointer = new Pointer(2, PointerType.Mouse, isPrimary: true);
        pointer.Capture(scene.Canvas);

        pointer.Capture(null);
        scene.ExpireClick();

        scene.AssertCollapsed();
    }

    [AvaloniaFact]
    public void DetachingKeepsPendingClickAndPublishesOneCollapse()
    {
        using var scene = new SelectionScene();
        scene.ScheduleClick();

        scene.Window.Content = null;
        scene.ExpireClick();

        scene.AssertCollapsed();
    }

    [AvaloniaFact]
    public void ReplacingPadSourceKeepsPendingIdentityEvenWhenItIsNoLongerPresent()
    {
        using var scene = new SelectionScene();
        scene.ScheduleClick();

        scene.Canvas.RegularPads = [TestGeometryFactory.CreateRegularPad(0, 0, 99, 0, 0, 10, 10)];
        scene.ExpireClick();

        scene.AssertCollapsed();
        Assert.DoesNotContain(scene.Canvas.RegularPads, static pad => pad.Index == 40);
    }

    [AvaloniaFact]
    public void DelayedCollapseKeepsLastSingleAnchorForSubsequentExtendSelections()
    {
        using var scene = new SelectionScene();
        scene.Canvas.ClearSelection();
        scene.Click(new Point2(25, 5));
        scene.Canvas.SetSelection([], [40, 10, 70]);
        scene.Changes.Clear();
        scene.Click(new Point2(5, 5));

        scene.ExpireClick();
        scene.Click(new Point2(15, 5), RawInputModifiers.Shift);
        scene.Click(new Point2(5, 5), RawInputModifiers.Shift);

        Assert.Collection(scene.Changes,
            change => AssertPayload(change, [40]),
            change => AssertPayload(change, [10, 70]),
            change => AssertPayload(change, [10, 40, 70]));
    }

    private static void AssertPayload(PadCanvasSelectionChangedEventArgs change, int[] expected)
    {
        Assert.Empty(change.SelectedCadPadIds);
        Assert.Equal(expected, change.SelectedRegularPadIndices);
    }

    private sealed class SelectionScene : IDisposable
    {
        public SelectionScene()
        {
            Canvas = new PadCanvas
            {
                Width = 300,
                Height = 180,
                ShowCad = false,
                ShowRegular = true,
                RegularPads =
                [
                    TestGeometryFactory.CreateRegularPad(0, 0, 40, 0, 0, 10, 10),
                    TestGeometryFactory.CreateRegularPad(0, 1, 10, 10, 0, 20, 10),
                    TestGeometryFactory.CreateRegularPad(0, 2, 70, 20, 0, 30, 10),
                ],
            };
            Window = new Window { Content = Canvas, Width = 300, Height = 180 };
            Window.Show();
            Canvas.Measure(new Size(300, 180));
            Canvas.Arrange(new Rect(0, 0, 300, 180));
            PadCanvasPrivateAccess.Zoom(Canvas) = 4;
            PadCanvasPrivateAccess.Pan(Canvas) = new Vector(10, 160);
            PadCanvasPrivateAccess.InvalidateViewFrameSnapshot(Canvas);
            Canvas.SetSelection([], [70, 40, 10, 40]);
            Canvas.SelectionChanged += (_, e) => Changes.Add(e);
        }

        public PadCanvas Canvas { get; }
        public Window Window { get; }
        public List<PadCanvasSelectionChangedEventArgs> Changes { get; } = [];

        public void ScheduleClick()
        {
            Click(new Point2(5, 5));
            Assert.Empty(Changes);
        }

        public void Click(Point2 world, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            var point = Canvas.TranslatePoint(Canvas.WorldToScreen(world), Window)!.Value;
            // Explicit presses avoid the headless mouse's wall-clock double-click classification.
            using var pointer = new Pointer(1, PointerType.Mouse, isPrimary: true);
            var keys = modifiers == RawInputModifiers.Shift ? KeyModifiers.Shift :
                modifiers == RawInputModifiers.Control ? KeyModifiers.Control : KeyModifiers.None;
            Canvas.RaiseEvent(new PointerPressedEventArgs(Canvas, pointer, Window, point, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
                keys, clickCount: 1));
            Canvas.RaiseEvent(new PointerReleasedEventArgs(Canvas, pointer, Window, point, 0,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
                keys, MouseButton.Left));
        }

        public void DoubleClickFirst()
        {
            var point = Canvas.TranslatePoint(Canvas.WorldToScreen(new Point2(5, 5)), Window)!.Value;
            using var pointer = new Pointer(1, PointerType.Mouse, isPrimary: true);
            Canvas.RaiseEvent(new PointerPressedEventArgs(Canvas, pointer, Window, point, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
                KeyModifiers.None, clickCount: 2));
        }

        public void ExpireClick() => PadCanvasPrivateAccess.ApplyPendingSingleSelection(Canvas);

        public void AssertCollapsed() => AssertPayload(Assert.Single(Changes), [40]);

        public void Dispose()
        {
            PadCanvasPrivateAccess.CancelPendingSingleSelection(Canvas);
            Window.Close();
        }
    }
}
