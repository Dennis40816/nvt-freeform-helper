using Avalonia;
using Avalonia.Input;

namespace FreeformHelper.UI.Controls;

public sealed partial class PadCanvas
{
    private static bool ExceedsDragThreshold(Point point, Point start) =>
        Math.Abs(point.X - start.X) > DragThreshold || Math.Abs(point.Y - start.Y) > DragThreshold;

    /// <summary>
    /// Handles <see cref="PointerEventArgs"/> events for mouse movement.
    /// Manages panning and initiation of box selection.
    /// </summary>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        var p = e.GetPosition(this); // Current pointer position.

        // --- Panning Logic ---
        if ((_gestures & (PadCanvasGestures.MiddlePan | PadCanvasGestures.SpacePan)) != PadCanvasGestures.None)
        {
            ClearHoverDebugHit(invalidateVisual: false);
            var delta = p - _lastPointer; // Calculate movement delta.
            _pan += new Vector(delta.X, delta.Y); // Apply delta to pan offset.
            InvalidateViewFrameSnapshot();
            _lastPointer = p; // Update last pointer position.

            var now = TimeProvider.System.GetUtcNow().UtcTicks;
            if (_lastPanRedrawTicks == 0 || now - _lastPanRedrawTicks >= _panRedrawIntervalTicks)
            {
                _lastPanRedrawTicks = now;
                RequestViewRefresh(); // Coalesce redraw + view notification to the next render frame.
            }

            e.Handled = true;
            return;
        }

        // --- Box Selection Logic ---
        if (_gestures.HasFlag(PadCanvasGestures.LeftPress))
        {
            ClearHoverDebugHit(invalidateVisual: false);
            if (!_gestures.HasFlag(PadCanvasGestures.BoxSelect)) // If not yet box selecting, check if drag threshold is met.
            {
                if (ExceedsDragThreshold(p, _pointerDown))
                {
                    _gestures |= PadCanvasGestures.BoxSelect; // Start box selection.
                    _boxStart = _pointerDown; // Box starts from the initial mouse down.
                }
            }

            if (_gestures.HasFlag(PadCanvasGestures.BoxSelect)) // If currently box selecting, update box end point and redraw.
            {
                _boxEnd = p;
                var now = TimeProvider.System.GetUtcNow().UtcTicks;
                if (_lastBoxSelectionRedrawTicks == 0 || now - _lastBoxSelectionRedrawTicks >= _boxSelectionRedrawIntervalTicks)
                {
                    _lastBoxSelectionRedrawTicks = now;
                    RequestVisualRefresh();
                }
                e.Handled = true;
                return;
            }
        }

        _lastPointer = p;
        UpdateHoverDebugHit(p, e.KeyModifiers);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        ClearHoverDebugHit();
    }

}
