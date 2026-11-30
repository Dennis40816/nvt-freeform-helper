// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class PadCanvasGestureCombinationTests
{
    [AvaloniaFact]
    public void LeftThenMiddleWithMiddleReleasedFirstPreservesLeftUntilItsRelease()
    {
        AssertOverlappingReleaseOrder(MouseButton.Middle, MouseButton.Left);
    }

    [AvaloniaFact]
    public void LeftThenMiddleWithLeftReleasedFirstPreservesLeftUntilMiddleRelease()
    {
        AssertOverlappingReleaseOrder(MouseButton.Left, MouseButton.Middle);
    }

    [AvaloniaFact]
    public void BoxSelectionStartsOnlyPastHorizontalThreshold()
    {
        AssertBoxStartsPastThreshold(new Point(45, 44));
    }

    [AvaloniaFact]
    public void BoxSelectionStartsOnlyPastVerticalThreshold()
    {
        AssertBoxStartsPastThreshold(new Point(44, 45));
    }

    private static void AssertOverlappingReleaseOrder(MouseButton firstRelease, MouseButton lastRelease)
    {
        var canvas = new PadCanvas { Focusable = true };
        var window = new Window { Width = 240, Height = 180, Content = canvas };
        try
        {
            window.Show();
            window.MouseDown(new Point(40, 40), MouseButton.Left);
            window.MouseDown(new Point(40, 40), MouseButton.Middle);
            Assert.True(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));
            Assert.True(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.MiddlePan));

            window.MouseMove(new Point(60, 60));
            Assert.Equal(new Vector(20, 20), canvas.GetViewFrameSnapshot().Pan);
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.BoxSelect));
            window.MouseUp(new Point(60, 60), firstRelease);
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.MiddlePan));
            Assert.True(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));

            window.MouseMove(new Point(80, 80));
            Assert.Equal(new Vector(20, 20), canvas.GetViewFrameSnapshot().Pan);
            Assert.True(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.BoxSelect));
            window.MouseUp(new Point(80, 80), lastRelease);
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.MiddlePan));
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.SpacePan));
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.BoxSelect));
        }
        finally
        {
            window.Close();
        }
    }

    private static void AssertBoxStartsPastThreshold(Point end)
    {
        var canvas = new PadCanvas { Focusable = true };
        var window = new Window { Width = 240, Height = 180, Content = canvas };
        try
        {
            window.Show();
            window.MouseDown(new Point(40, 40), MouseButton.Left);
            window.MouseMove(new Point(44, 44));
            Assert.True(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.BoxSelect));

            window.MouseMove(end);

            Assert.True(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.BoxSelect));
            window.MouseUp(end, MouseButton.Left);
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));
            Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.BoxSelect));
        }
        finally
        {
            window.Close();
        }
    }
}
