using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>
/// Pins what a pointer release does on a <see cref="PadCanvas"/>: the end of a pan, the end of a box selection
/// and the selection change of a single click with its Shift, Ctrl and multi-selection variants.
/// </summary>
[Collection("HeadlessUiSerial")]
public sealed class PadCanvasPointerReleasedTests
{
    private static readonly Point2 _emptySpace = new(25, 5);
    private static readonly Point2 _firstRegular = new(5, 5);
    private static readonly Point2 _secondRegular = new(15, 5);
    private static readonly Point2 _cadOnly = new(35, 5);

    [AvaloniaFact]
    public void MiddleRelease_EndsThePanAndKeepsTheSelection()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(1);
        var window = WindowOf(canvas);

        window.MouseDown(ToWindow(canvas, _firstRegular), MouseButton.Middle);
        Assert.True(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.MiddlePan));
        window.MouseUp(ToWindow(canvas, _firstRegular), MouseButton.Middle);

        Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.MiddlePan));
        Assert.Equal(0, PadCanvasPrivateAccess.LastPanRedrawTicks(canvas));
        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 1);
    }

    [AvaloniaFact]
    public void BoxRelease_SelectsThePadsTheBoxTouchesAndEndsTheGesture()
    {
        var canvas = CreateCanvas();
        var changes = CollectSelectionChanges(canvas);

        Drag(canvas, new Point2(1, 1), new Point2(25, 9));

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0, 1);
        Assert.Empty(PadCanvasPrivateAccess.SelectedCadIds(canvas));
        Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.BoxSelect));
        Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));
        Assert.Equal(0, PadCanvasPrivateAccess.LastBoxSelectionRedrawTicks(canvas));
        Assert.NotEmpty(changes);
    }

    [AvaloniaFact]
    public void BoxRelease_WithoutControl_ReplacesTheSelection()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedCadIds(canvas).Add(20);

        Drag(canvas, new Point2(1, 1), new Point2(8, 9));

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0);
        Assert.Empty(PadCanvasPrivateAccess.SelectedCadIds(canvas));
    }

    [AvaloniaFact]
    public void BoxRelease_WithControl_AddsToTheSelection()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedCadIds(canvas).Add(20);

        Drag(canvas, new Point2(1, 1), new Point2(8, 9), RawInputModifiers.Control);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0);
        AssertSame(PadCanvasPrivateAccess.SelectedCadIds(canvas), 20);
    }

    [AvaloniaFact]
    public void BoxRelease_AcrossCadAndRegularPads_SelectsBothKinds()
    {
        var canvas = CreateCanvas();

        Drag(canvas, new Point2(1, 1), new Point2(38, 9));

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0, 1);
        AssertSame(PadCanvasPrivateAccess.SelectedCadIds(canvas), 20);
    }

    [AvaloniaFact]
    public void BoxRelease_WithAlt_SelectsRegularPadsOnly()
    {
        var canvas = CreateCanvas();

        Drag(canvas, new Point2(1, 1), new Point2(38, 9), RawInputModifiers.Alt);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0, 1);
        Assert.Empty(PadCanvasPrivateAccess.SelectedCadIds(canvas));
    }

    [AvaloniaFact]
    public void ClickRelease_OnAnUnselectedPad_SelectsItAndMakesItTheAnchor()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(1);
        var changes = CollectSelectionChanges(canvas);

        Click(canvas, _firstRegular);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0);
        Assert.Equal(new PadCanvas.HitResult(PadCanvas.HitKind.Regular, 0), PadCanvasPrivateAccess.LastSingleSelectedPad(canvas));
        Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));
        Assert.NotEmpty(changes);
    }

    [AvaloniaFact]
    public void ClickRelease_OnACadPad_SelectsIt()
    {
        var canvas = CreateCanvas();

        Click(canvas, _cadOnly);

        AssertSame(PadCanvasPrivateAccess.SelectedCadIds(canvas), 20);
        Assert.Empty(PadCanvasPrivateAccess.SelectedRegIdx(canvas));
        Assert.Equal(new PadCanvas.HitResult(PadCanvas.HitKind.Cad, 20), PadCanvasPrivateAccess.LastSingleSelectedPad(canvas));
    }

    [AvaloniaFact]
    public void ClickRelease_RegularPadWinsOverTheReferenceUntilTheSecondClick()
    {
        var canvas = CreateCanvas();
        var pad = new CadPad(21, "Reference", "L2", TestGeometryFactory.CreateRect(0, 0, 10, 10));
        canvas.ReferencePads = new Dictionary<int, CadPad> { [pad.Id] = pad };

        Click(canvas, _firstRegular);
        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0);
        Assert.Empty(PadCanvasPrivateAccess.SelectedCadIds(canvas));

        Click(canvas, _firstRegular, offsetX: 3);
        AssertSame(PadCanvasPrivateAccess.SelectedCadIds(canvas), pad.Id);

        Click(canvas, _firstRegular);
        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0);
    }

    [AvaloniaFact]
    public void ClickRelease_OnAReferencePadWithNoOtherPad_SelectsItAtOnce()
    {
        var canvas = CreateCanvas();
        var pad = new CadPad(21, "Reference", "L2", TestGeometryFactory.CreateRect(20, 0, 30, 10));
        canvas.ReferencePads = new Dictionary<int, CadPad> { [pad.Id] = pad };

        Click(canvas, _emptySpace);

        AssertSame(PadCanvasPrivateAccess.SelectedCadIds(canvas), pad.Id);
    }

    [AvaloniaFact]
    public void SecondClickAtTheSamePosition_SelectsTheCoveredReferenceWithoutOpeningSensorDetails()
    {
        var canvas = CreateCanvas();
        var pad = new CadPad(21, "Reference", "L2", TestGeometryFactory.CreateRect(30, 0, 40, 10));
        canvas.ReferencePads = new Dictionary<int, CadPad> { [pad.Id] = pad };
        var opened = false;
        var selected = new List<int>();
        canvas.CadPadContextRequested += (_, _) => opened = true;
        canvas.SelectionChanged += (_, e) => selected.AddRange(e.SelectedCadPadIds);

        Click(canvas, _cadOnly);
        // 3 px away: too far for a double click, close enough to count as the same position.
        Click(canvas, _cadOnly, offsetX: 3);
        Assert.Equal([20, pad.Id], selected);
        Assert.False(opened);
    }

    [AvaloniaFact]
    public void BoxAndShift_SelectReferencesOnlyWhenNoSensorOrRegularPadIsHit()
    {
        var canvas = CreateCanvas();
        var first = TestGeometryFactory.CreateCadPad(21, "cells", 0, 0, 10, 10);
        var second = TestGeometryFactory.CreateCadPad(22, "cells", 10, 0, 20, 10);
        canvas.ReferencePads = new Dictionary<int, CadPad> { [first.Id] = first, [second.Id] = second };
        var changes = new List<PadCanvasSelectionChangedEventArgs>();
        canvas.SelectionChanged += (_, e) => changes.Add(e);

        Drag(canvas, new Point2(1, 1), new Point2(19, 9));
        Assert.Empty(changes[^1].SelectedCadPadIds);
        Assert.Equal([0, 1], changes[^1].SelectedRegularPadIndices);
        canvas.ShowRegular = false;
        Drag(canvas, new Point2(19, 1), new Point2(1, 9), RawInputModifiers.Alt);
        Assert.Empty(changes[^1].SelectedCadPadIds);
        Drag(canvas, new Point2(1, 1), new Point2(19, 9));
        Assert.Equal([first.Id, second.Id], changes[^1].SelectedCadPadIds);

        canvas.ClearSelection();
        Click(canvas, _secondRegular);
        Click(canvas, _firstRegular, RawInputModifiers.Shift);
        Assert.Equal([first.Id, second.Id], changes[^1].SelectedCadPadIds);
    }

    [AvaloniaFact]
    public void SelectAll_FallsBackToVisibleReferencesOnlyWhenBothPadListsAreEmpty()
    {
        var canvas = CreateCanvas();
        var pad = TestGeometryFactory.CreateCadPad(21, "cells", 0, 0, 10, 10);
        canvas.ReferencePads = new Dictionary<int, CadPad> { [pad.Id] = pad };
        var changes = new List<PadCanvasSelectionChangedEventArgs>();
        canvas.SelectionChanged += (_, e) => changes.Add(e);

        canvas.SelectAllPads();
        Assert.Equal([20], changes[^1].SelectedCadPadIds);
        canvas.CadPads = [];
        canvas.SelectAllPads();
        Assert.Empty(changes[^1].SelectedCadPadIds);
        Assert.Equal([0, 1], changes[^1].SelectedRegularPadIndices);
        canvas.RegularPads = [];
        canvas.ShowCad = false;
        canvas.SelectAllPads();
        Assert.Empty(changes[^1].SelectedCadPadIds);
        canvas.ShowCad = true;
        canvas.SelectAllPads();
        Assert.Equal(pad.Id, Assert.Single(changes[^1].SelectedCadPadIds));
    }

    [AvaloniaFact]
    public void SecondClickAfterDelayedCollapse_SelectsTheCoveredReference()
    {
        var canvas = CreateCanvas();
        var reference = TestGeometryFactory.CreateCadPad(21, "cells", 30, 0, 40, 10);
        canvas.ReferencePads = new Dictionary<int, CadPad> { [reference.Id] = reference };
        canvas.SetSelection([20], [0]);
        var changes = new List<PadCanvasSelectionChangedEventArgs>();
        canvas.SelectionChanged += (_, e) => changes.Add(e);

        Click(canvas, _cadOnly);
        PadCanvasPrivateAccess.ApplyPendingSingleSelection(canvas);
        Assert.Equal(20, Assert.Single(Assert.Single(changes).SelectedCadPadIds));
        Assert.Empty(changes[0].SelectedRegularPadIndices);

        Click(canvas, _cadOnly, offsetX: 3);

        Assert.Equal(reference.Id, Assert.Single(changes[^1].SelectedCadPadIds));
    }

    [AvaloniaFact]
    public void HoverLabel_OverTheSelectedReference_DoesNotNameThePadOnTop()
    {
        var canvas = CreateCanvas();
        var reference = TestGeometryFactory.CreateCadPad(21, "cells", 30, 0, 40, 10);
        canvas.ReferencePads = new Dictionary<int, CadPad> { [reference.Id] = reference };
        PadCanvasPrivateAccess.HoverDebugPendingPointer(canvas) = canvas.WorldToScreen(_cadOnly);
        PadCanvasPrivateAccess.HoverDebugHit(canvas) = new PadCanvas.HitResult(PadCanvas.HitKind.Cad, 20);
        Assert.StartsWith("CAD 20 ", PadCanvasPrivateAccess.BuildHoverDebugSnapshot(canvas)?.Text, StringComparison.Ordinal);

        canvas.SetSelection([reference.Id], []);

        Assert.Null(PadCanvasPrivateAccess.BuildHoverDebugSnapshot(canvas));

        PadCanvasPrivateAccess.HoverDebugHit(canvas) = new PadCanvas.HitResult(PadCanvas.HitKind.Regular, 0);
        Assert.Null(PadCanvasPrivateAccess.BuildHoverDebugSnapshot(canvas));

        // With the CAD layer off the reference pad is not on screen, so it hides nothing.
        canvas.ShowCad = false;
        Assert.NotNull(PadCanvasPrivateAccess.BuildHoverDebugSnapshot(canvas));
    }

    [AvaloniaFact]
    public void DoubleClickOnACoveredPosition_StillOpensTheSensorDetails()
    {
        var canvas = CreateCanvas();
        var pad = new CadPad(21, "Reference", "L2", TestGeometryFactory.CreateRect(30, 0, 40, 10));
        canvas.ReferencePads = new Dictionary<int, CadPad> { [pad.Id] = pad };
        var opened = new List<int>();
        canvas.CadPadContextRequested += (_, e) => opened.Add(e.Pad.Id);

        Click(canvas, _cadOnly);
        Click(canvas, _cadOnly);

        Assert.Equal(20, Assert.Single(opened));
    }

    [AvaloniaFact]
    public void RepeatedAltClick_StillSelectsTheRegularPad()
    {
        var canvas = CreateCanvas();
        var pad = new CadPad(21, "Reference", "L2", TestGeometryFactory.CreateRect(0, 0, 10, 10));
        canvas.ReferencePads = new Dictionary<int, CadPad> { [pad.Id] = pad };
        PadCanvasSelectionChangedEventArgs? selection = null;
        canvas.SelectionChanged += (_, e) => selection = e;
        Click(canvas, _firstRegular, RawInputModifiers.Alt);
        Click(canvas, _firstRegular, RawInputModifiers.Alt);

        Assert.NotNull(selection);
        Assert.Equal(0, Assert.Single(selection.SelectedRegularPadIndices));
        Assert.Empty(selection.SelectedCadPadIds);
    }

    [AvaloniaFact]
    public void ClickRelease_OnEmptySpace_ClearsTheSelectionAndTheAnchor()
    {
        var canvas = CreateCanvas();
        Click(canvas, _firstRegular);

        Click(canvas, _emptySpace);

        Assert.Empty(PadCanvasPrivateAccess.SelectedRegIdx(canvas));
        Assert.Empty(PadCanvasPrivateAccess.SelectedCadIds(canvas));
        Assert.Null(PadCanvasPrivateAccess.LastSingleSelectedPad(canvas));
        Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));
    }

    [AvaloniaFact]
    public void ClickRelease_WithControl_TogglesThePadAndKeepsTheOthers()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(0);

        Click(canvas, _secondRegular, RawInputModifiers.Control);
        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0, 1);

        Click(canvas, _firstRegular, RawInputModifiers.Control);
        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 1);
    }

    [AvaloniaFact]
    public void ClickRelease_WithControlOnEmptySpace_KeepsTheSelection()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(0);

        Click(canvas, _emptySpace, RawInputModifiers.Control);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0);
    }

    [AvaloniaFact]
    public void ClickRelease_WithShiftAndAnchor_SelectsEveryPadBetweenAnchorAndClick()
    {
        var canvas = CreateCanvas();
        Click(canvas, _firstRegular);

        Click(canvas, _cadOnly, RawInputModifiers.Shift);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0, 1);
        AssertSame(PadCanvasPrivateAccess.SelectedCadIds(canvas), 20);
        Assert.Equal(new PadCanvas.HitResult(PadCanvas.HitKind.Regular, 0), PadCanvasPrivateAccess.LastSingleSelectedPad(canvas));
    }

    /// <summary>A reference that disappeared cannot anchor a Shift selection.</summary>
    [AvaloniaFact]
    public void ShiftClickAfterHidingTheReference_SelectsOnlyTheClickedSensor()
    {
        PadCanvas canvas = CreateCanvas();
        CadPad reference = TestGeometryFactory.CreateCadPad(21, "cells", 20, 0, 30, 10);
        CadPad target = Assert.Single(canvas.CadPads!);
        CadPad other = TestGeometryFactory.CreateCadPad(22, "L1", 10, 0, 20, 10);
        canvas.CadPads = [target, other];
        canvas.ReferencePads = new Dictionary<int, CadPad> { [reference.Id] = reference };
        var notifications = new List<PadCanvasSelectionChangedEventArgs>();
        canvas.SelectionChanged += (_, e) => notifications.Add(e);
        try
        {
            Click(canvas, _emptySpace);
            Assert.Equal(reference.Id, Assert.Single(Assert.Single(notifications).SelectedCadPadIds));

            canvas.ReferencePads = null;
            notifications.Clear();
            Click(canvas, _cadOnly, RawInputModifiers.Shift);

            PadCanvasSelectionChangedEventArgs selection = Assert.Single(notifications);
            Assert.Equal(target.Id, Assert.Single(selection.SelectedCadPadIds));
            Assert.Empty(selection.SelectedRegularPadIndices);
        }
        finally
        {
            WindowOf(canvas).Close();
        }
    }

    [AvaloniaFact]
    public void ClickRelease_WithShiftAndNoAnchor_SelectsOnlyThePadAndMakesItTheAnchor()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(1);

        Click(canvas, _firstRegular, RawInputModifiers.Shift);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0);
        Assert.Equal(new PadCanvas.HitResult(PadCanvas.HitKind.Regular, 0), PadCanvasPrivateAccess.LastSingleSelectedPad(canvas));
    }

    [AvaloniaFact]
    public void ClickRelease_WithControlAndShift_TogglesLikeControl()
    {
        var canvas = CreateCanvas();
        Click(canvas, _firstRegular);

        Click(canvas, _secondRegular, RawInputModifiers.Control | RawInputModifiers.Shift);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0, 1);
        Assert.Equal(new PadCanvas.HitResult(PadCanvas.HitKind.Regular, 1), PadCanvasPrivateAccess.LastSingleSelectedPad(canvas));
    }

    [AvaloniaFact]
    public void ClickRelease_OnOneOfSeveralSelectedPads_KeepsTheSelectionAndSchedulesASingleSelection()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(0);
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(1);

        Click(canvas, _firstRegular);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0, 1);
        Assert.Equal(new PadCanvas.HitResult(PadCanvas.HitKind.Regular, 0), PadCanvasPrivateAccess.PendingSingleHit(canvas));
        Assert.False(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.LeftPress));
    }

    [AvaloniaFact]
    public void ClickRelease_OnTheOnlySelectedPad_SelectsItAtOnce()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(0);

        Click(canvas, _firstRegular);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 0);
        Assert.Null(PadCanvasPrivateAccess.PendingSingleHit(canvas));
    }

    [AvaloniaFact]
    public void Release_WithoutAGesture_ChangesNothing()
    {
        var canvas = CreateCanvas();
        PadCanvasPrivateAccess.SelectedRegIdx(canvas).Add(1);
        var changes = CollectSelectionChanges(canvas);

        WindowOf(canvas).MouseUp(ToWindow(canvas, _firstRegular), MouseButton.Left);

        AssertSame(PadCanvasPrivateAccess.SelectedRegIdx(canvas), 1);
        Assert.Empty(changes);
    }

    private static void AssertSame<T>(IEnumerable<T> actual, params T[] expected)
        where T : notnull
    {
        Assert.Equal(expected.Order(), actual.Order());
    }

    private static Window WindowOf(PadCanvas canvas) => (Window)TopLevel.GetTopLevel(canvas)!;

    // The headless input is posted in window coordinates.
    private static Point ToWindow(PadCanvas canvas, Point2 world) =>
        canvas.TranslatePoint(canvas.WorldToScreen(world), WindowOf(canvas))!.Value;

    private static List<int> CollectSelectionChanges(PadCanvas canvas)
    {
        var changes = new List<int>();
        canvas.SelectionChanged += (_, e) => changes.Add(e.SelectedCadPadIds.Length + e.SelectedRegularPadIndices.Length);
        return changes;
    }

    private static void Click(
        PadCanvas canvas, Point2 world, RawInputModifiers modifiers = RawInputModifiers.None, double offsetX = 0)
    {
        var window = WindowOf(canvas);
        var screen = ToWindow(canvas, world) + new Point(offsetX, 0);
        window.MouseDown(screen, MouseButton.Left, modifiers);
        window.MouseUp(screen, MouseButton.Left, modifiers);
    }

    private static void Drag(PadCanvas canvas, Point2 from, Point2 to, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        var window = WindowOf(canvas);
        var start = ToWindow(canvas, from);
        var end = ToWindow(canvas, to);
        window.MouseDown(start, MouseButton.Left, modifiers);
        window.MouseMove(end, modifiers);
        Assert.True(PadCanvasPrivateAccess.Gestures(canvas).HasFlag(PadCanvasGestures.BoxSelect));
        window.MouseUp(end, MouseButton.Left, modifiers);
    }

    private static PadCanvas CreateCanvas()
    {
        var regularPads = new[]
        {
            new RegularPad(0, 0, 0, TestGeometryFactory.CreateRect(0, 0, 10, 10)),
            new RegularPad(0, 1, 1, TestGeometryFactory.CreateRect(10, 0, 20, 10)),
        };
        var cadPads = new[]
        {
            new CadPad(20, "Small", "L1", TestGeometryFactory.CreateRect(30, 0, 40, 10)),
        };
        var canvas = new PadCanvas { CadPads = cadPads, RegularPads = regularPads, Width = 200, Height = 120 };
        var window = new Window { Content = canvas, Width = 200, Height = 120 };
        window.Show();
        canvas.Measure(new Size(200, 120));
        canvas.Arrange(new Rect(0, 0, 200, 120));
        // The default view puts the pads above the canvas, where no window input reaches them. Zoom in and pan them down.
        PadCanvasPrivateAccess.Zoom(canvas) = 4;
        PadCanvasPrivateAccess.Pan(canvas) = new Vector(10, 100);
        PadCanvasPrivateAccess.InvalidateViewFrameSnapshot(canvas);
        return canvas;
    }
}
